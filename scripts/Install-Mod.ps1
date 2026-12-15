# Builds the mod and installs it into the game's Mods folder. Close the game first.
#   .\scripts\Install-Mod.ps1
#   .\scripts\Install-Mod.ps1 -LastEpochPath "D:\SteamLibrary\steamapps\common\Last Epoch"
#   .\scripts\Install-Mod.ps1 -NoBuild        (installs what is already in Build\Keyboard)
# Saves and settings in Mods\LastEpoch_Hud are left alone: only the mod's own assets and locales are copied over.
param(
    [string]$LastEpochPath,
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$buildDir = Join-Path $root 'Build\Keyboard\net6.0'
$backupsToKeep = 3
. (Join-Path $PSScriptRoot 'Find-LastEpoch.ps1')
$game = Find-LastEpoch $LastEpochPath

Assert-GameClosed
if (-not (Test-Path (Join-Path $game 'MelonLoader\Il2CppAssemblies\Il2CppLE.dll'))) {
    throw "MelonLoader is not set up in '$game'. Install MelonLoader 0.7.3, start the game once, close it, then run this again."
}

if (-not $NoBuild) {
    dotnet build (Join-Path $root 'LastEpoch_Hud\LastEpoch_Hud.csproj') -c Keyboard --nologo -v q "-p:LastEpochPath=$game" | Out-Host
    if ($LASTEXITCODE) { throw 'The build failed; nothing was installed.' }
}
$dll = Join-Path $buildDir 'LastEpoch_Hud.dll'
if (-not (Test-Path $dll)) { throw "There is no build at '$dll'. Run without -NoBuild." }

Assert-GameClosed
$mods = Join-Path $game 'Mods'
New-Item -ItemType Directory -Force (Join-Path $mods 'LastEpoch_Hud') | Out-Null
$installed = Join-Path $mods 'LastEpoch_Hud.dll'
if ((Test-Path $installed) -and (Get-FileHash $installed).Hash -ne (Get-FileHash $dll).Hash) {
    $backup = "$installed.install-$(Get-Date -Format yyyyMMdd-HHmmss).bak"
    Copy-Item $installed $backup
    "Previous version saved as $(Split-Path $backup -Leaf)"
    # Only this script's own backups are pruned; each is over 100 MB.
    Get-ChildItem $mods -Filter 'LastEpoch_Hud.dll.install-*.bak' | Sort-Object Name -Descending |
        Select-Object -Skip $backupsToKeep | Remove-Item
}

Copy-Item $dll $installed -Force
Copy-Item (Join-Path $buildDir 'LastEpoch_Hud\*') (Join-Path $mods 'LastEpoch_Hud') -Recurse -Force
if ((Get-FileHash $installed).Hash -ne (Get-FileHash $dll).Hash) { throw 'The installed DLL does not match the build.' }
"Installed into $mods"
