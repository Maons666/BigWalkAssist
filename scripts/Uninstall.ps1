[CmdletBinding()]
param([string]$GamePath, [switch]$KeepLoader, [switch]$WhatIf)
. "$PSScriptRoot\Common.ps1"
$game = Get-BigWalkPath $GamePath
Assert-BigWalkDirectory $game
Assert-BigWalkClosed
$stateFile = Join-Path $game '.bigwalk-assist-install.json'
if (-not (Test-Path -LiteralPath $stateFile)) { throw 'No install manifest found; nothing was removed.' }
$state = Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json
if ($state.GamePath -ne $game -or $state.PluginId -ne 'local.bigwalk.assist') { throw 'Unexpected install manifest.' }
$pluginFolder = Join-Path $game 'BepInEx\plugins'
$otherPlugins = @(Get-ChildItem -LiteralPath $pluginFolder -Filter '*.dll' -Recurse -ErrorAction SilentlyContinue | Where-Object { $_.Name -ne 'BigWalk.Assist.dll' })
if ($otherPlugins.Count -gt 0) { $KeepLoader = $true; Write-Host 'Other plugins are present. Keeping the shared loader.' }
$remaining = @()
foreach ($item in @($state.Files)) {
    $target = Get-ContainedPath $game $item.Relative
    if ($KeepLoader -and $item.Kind -eq 'loader') { $remaining += $item; continue }
    if (-not (Test-Path -LiteralPath $target)) { continue }
    if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $item.Sha256) {
        Write-Warning "Keeping modified file: $target"
        $remaining += $item
        continue
    }
    if ($WhatIf) { Write-Host "Would remove: $target" } else { Remove-Item -LiteralPath $target -Force }
}
if (-not $WhatIf) {
    if ($remaining.Count -gt 0) {
        $state.Files = $remaining
        $state | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $stateFile -Encoding UTF8
    } else { Remove-Item -LiteralPath $stateFile -Force }
}
Write-Host 'Settings, generated caches, logs and game saves are preserved.'
