# Shared by Install-Mod.ps1 and Update-Mod.ps1.

# The game folder: the one given, then LAST_EPOCH_PATH, then every Steam library on this PC.
function Find-LastEpoch([string]$Given) {
    $candidates = @($Given, $env:LAST_EPOCH_PATH)
    $steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
    if ($steam) {
        $libraries = @($steam)
        $list = Join-Path $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path $list) {
            $libraries += Select-String -Path $list -Pattern '"path"\s+"([^"]+)"' |
                ForEach-Object { $_.Matches[0].Groups[1].Value.Replace('\\', '\') }
        }
        $candidates += $libraries | ForEach-Object { Join-Path $_ 'steamapps\common\Last Epoch' }
    }
    foreach ($candidate in $candidates) {
        # A trailing "\" would break the quoted build argument in Windows PowerShell.
        if ($candidate -and (Test-Path (Join-Path $candidate 'Last Epoch.exe'))) { return $candidate.TrimEnd('\') }
    }
    throw 'Last Epoch was not found. Pass -LastEpochPath "X:\...\steamapps\common\Last Epoch".'
}

function Assert-GameClosed {
    if (Get-Process 'Last Epoch' -ErrorAction SilentlyContinue) { throw 'Close Last Epoch first.' }
}
