[CmdletBinding()]
param([string]$GamePath, [switch]$WhatIf, [ValidateSet('Full','Laser')][string]$Edition = 'Full')
. "$PSScriptRoot\Common.ps1"
$projectRoot = Split-Path $PSScriptRoot -Parent
$game = Get-BigWalkPath $GamePath
Assert-BigWalkDirectory $game
Assert-BigWalkClosed
$packagePlugin = Join-Path $projectRoot 'BepInEx\plugins\BigWalk.Assist\BigWalk.Assist.dll'
$buildPlugin = Join-Path $projectRoot "src\BigWalk.Assist\bin\$Edition\Release\net6.0\BigWalk.Assist.dll"
$plugin = if (Test-Path -LiteralPath $packagePlugin) { $packagePlugin } else { $buildPlugin }
if (-not (Test-Path -LiteralPath $plugin)) { throw 'Build the plugin or extract a complete release package first.' }
$loaderRoot = Join-Path $projectRoot '.tools\bepinex'
if (-not (Test-Path -LiteralPath $loaderRoot)) { $loaderRoot = Join-Path $projectRoot 'loader' }
$stateFile = Join-Path $game '.bigwalk-assist-install.json'
$records = @()
if (Test-Path -LiteralPath $stateFile) {
    $state = Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json
    if ($state.GamePath -ne $game -or $state.PluginId -ne 'local.bigwalk.assist') { throw 'Unexpected install manifest.' }
    $records = @($state.Files)
}
$plan = @()
$core = Join-Path $game 'BepInEx\core\BepInEx.Core.dll'
if (Test-Path -LiteralPath $core) {
    $version = (Get-Item -LiteralPath $core).VersionInfo.ProductVersion
    if ($version -notlike '6.0.0-be.785+*') {
        throw "Existing BepInEx $version differs from the tested be.785 loader. Nothing was changed."
    }
} else {
    if (-not (Test-Path -LiteralPath (Join-Path $loaderRoot 'winhttp.dll'))) { throw 'The BepInEx loader is missing from this package.' }
    foreach ($file in Get-ChildItem -LiteralPath $loaderRoot -File -Recurse) {
        $relative = $file.FullName.Substring($loaderRoot.Length).TrimStart('\')
        $plan += [pscustomobject]@{ Source = $file.FullName; Relative = $relative; Kind = 'loader' }
    }
}
$plan += [pscustomobject]@{ Source = $plugin; Relative = 'BepInEx\plugins\BigWalk.Assist\BigWalk.Assist.dll'; Kind = 'plugin' }
# Validate every destination before the first write. Foreign files are never overwritten.
foreach ($item in $plan) {
    $destination = Get-ContainedPath $game $item.Relative
    $incomingHash = (Get-FileHash -LiteralPath $item.Source -Algorithm SHA256).Hash
    if (Test-Path -LiteralPath $destination) {
        $existingHash = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
        $owned = $records | Where-Object { $_.Relative -eq $item.Relative } | Select-Object -First 1
        if ($existingHash -ne $incomingHash -and (-not $owned -or $existingHash -ne $owned.Sha256)) { throw "Refusing to overwrite a foreign or modified file: $destination" }
    }
}
Write-Host "Target: $game"
Write-Host "Planned files: $($plan.Count)"
if ($WhatIf) { $plan | Select-Object Relative,Kind; return }
foreach ($item in $plan) {
    $destination = Get-ContainedPath $game $item.Relative
    $owned = $records | Where-Object { $_.Relative -eq $item.Relative } | Select-Object -First 1
    if ((Test-Path -LiteralPath $destination) -and -not $owned) { continue }
    New-Item -ItemType Directory -Path (Split-Path $destination -Parent) -Force | Out-Null
    Copy-Item -LiteralPath $item.Source -Destination $destination -Force
    $records = @($records | Where-Object { $_.Relative -ne $item.Relative })
    $records += [pscustomobject]@{ Relative = $item.Relative; Kind = $item.Kind; Sha256 = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash }
    # Keep a recoverable manifest after each completed copy, including interrupted installations.
    [pscustomobject]@{ PluginId = 'local.bigwalk.assist'; GamePath = $game; Files = @($records) } |
        ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $stateFile -Encoding UTF8
}
Write-Host 'Installed Big Walk Assist. Start the game; L toggles the pocket laser. Use the matching desktop EXE for settings.'
Write-Host 'The first launch generates IL2CPP interfaces and may take a few minutes.'
