# Run after Last Epoch updates: rebuilds the mod against the new game, tests it, and installs it.
#   1. Let Steam update the game.
#   2. Start the game once and close it, so MelonLoader regenerates its assemblies.
#   3. .\scripts\Update-Mod.ps1
# Nothing is installed if the build or the tests fail: that means the update changed something the mod uses, and the
# code needs fixing.
#   -FixCoreModule   re-save UnityEngine.CoreModule.dll even if the log shows no error
#   -SkipTests       install even without the tests (the build must still succeed)
param(
    [string]$LastEpochPath,
    [switch]$FixCoreModule,
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'Find-LastEpoch.ps1')
$game = Find-LastEpoch $LastEpochPath
$melon = Join-Path $game 'MelonLoader'
$assemblies = Join-Path $melon 'Il2CppAssemblies'

Assert-GameClosed

# The assemblies the mod builds against must be newer than the game code they describe.
$generated = Join-Path $assemblies 'Il2CppLE.dll'
$gameCode = Join-Path $game 'GameAssembly.dll'
if (-not (Test-Path $generated) -or (Get-Item $generated).LastWriteTime -lt (Get-Item $gameCode).LastWriteTime) {
    throw 'MelonLoader has not caught up with this game version. Start the game, wait for the main menu (or the error), close it, then run this again.'
}

# Some game versions make MelonLoader write a CoreModule it cannot load itself ("Duplicate type with name '<>O'").
# Saving it again with Mono.Cecil rewrites its tables. https://github.com/LavaGang/MelonLoader/issues/1148
$coreModule = Join-Path $assemblies 'UnityEngine.CoreModule.dll'
$log = Join-Path $melon 'Latest.log'
$broken = (Test-Path $log) -and (Get-Item $coreModule).LastWriteTime -lt (Get-Item $log).LastWriteTime -and
    (Select-String -Path $log -SimpleMatch "Duplicate type with name '<>O'" -Quiet)
if ($broken -or $FixCoreModule) {
    Add-Type -Path (Join-Path $melon 'net6\Mono.Cecil.dll')
    $resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
    $resolver.AddSearchDirectory($assemblies)
    $resolver.AddSearchDirectory((Join-Path $melon 'net6'))
    $parameters = New-Object Mono.Cecil.ReaderParameters
    $parameters.InMemory = $true
    $parameters.AssemblyResolver = $resolver
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($coreModule, $parameters)
    Copy-Item $coreModule "$coreModule.bak" -Force
    try { $assembly.Write($coreModule) }
    catch {
        Copy-Item "$coreModule.bak" $coreModule -Force
        throw
    }
    finally { $assembly.Dispose() }
    'Repaired UnityEngine.CoreModule.dll (original kept as UnityEngine.CoreModule.dll.bak).'
}

dotnet build (Join-Path $root 'LastEpoch_Hud\LastEpoch_Hud.csproj') -c Keyboard --nologo -v q "-p:LastEpochPath=$game" | Out-Host
if ($LASTEXITCODE) { throw 'The mod no longer builds against this game version; nothing was installed.' }

if (-not $SkipTests) {
    # The patch-target tests find game methods that were renamed or removed, which a build alone does not.
    $env:LAST_EPOCH_PATH = $game
    dotnet test (Join-Path $root 'LastEpoch_Hud.Tests\LastEpoch_Hud.Tests.csproj') --nologo | Out-Host
    if ($LASTEXITCODE) { throw 'Tests failed against this game version; nothing was installed.' }
}

& (Join-Path $PSScriptRoot 'Install-Mod.ps1') -LastEpochPath $game -NoBuild
'Start the game and check MelonLoader\Latest.log for errors.'
