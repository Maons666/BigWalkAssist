. "$PSScriptRoot\..\scripts\Common.ps1"
$root = Split-Path $PSScriptRoot -Parent
$fixture = Join-Path $root ('.local\install-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path (Join-Path $fixture 'Big Walk_Data\il2cpp_data\Metadata') -Force | Out-Null
foreach ($file in @('Big Walk.exe', 'GameAssembly.dll', 'Big Walk_Data\il2cpp_data\Metadata\global-metadata.dat', 'user-file.txt')) {
    'fixture - preserve this file' | Set-Content -LiteralPath (Join-Path $fixture $file)
}
$sentinels = @{}
Get-ChildItem -LiteralPath $fixture -File -Recurse | ForEach-Object { $sentinels[$_.FullName] = (Get-FileHash -LiteralPath $_.FullName).Hash }
& "$root\scripts\Install.ps1" -GamePath $fixture
& "$root\scripts\Install.ps1" -GamePath $fixture
if (-not (Test-Path -LiteralPath (Join-Path $fixture 'BepInEx\plugins\BigWalk.Assist\BigWalk.Assist.dll'))) { throw 'Plugin installation failed.' }
$escaped = $false
try { Get-ContainedPath $fixture '..\outside.txt' | Out-Null } catch { $escaped = $true }
if (-not $escaped) { throw 'Traversal guard did not reject an escaping path.' }
& "$root\scripts\Uninstall.ps1" -GamePath $fixture
if (Test-Path -LiteralPath (Join-Path $fixture 'winhttp.dll')) { throw 'Owned loader was not removed.' }
if (Test-Path -LiteralPath (Join-Path $fixture 'BepInEx\plugins\BigWalk.Assist\BigWalk.Assist.dll')) { throw 'Plugin was not removed.' }
foreach ($file in $sentinels.Keys) {
    if ((Get-FileHash -LiteralPath $file).Hash -ne $sentinels[$file]) { throw "Original file changed: $file" }
}
# A pre-existing foreign loader must cause a full preflight failure before any writes.
'foreign-loader' | Set-Content -LiteralPath (Join-Path $fixture 'winhttp.dll')
$foreign = (Get-FileHash -LiteralPath (Join-Path $fixture 'winhttp.dll')).Hash
$rejected = $false
try { & "$root\scripts\Install.ps1" -GamePath $fixture } catch { $rejected = $true }
if (-not $rejected -or (Get-FileHash -LiteralPath (Join-Path $fixture 'winhttp.dll')).Hash -ne $foreign) { throw 'Foreign loader conflict was not safely rejected.' }
if (Test-Path -LiteralPath (Join-Path $fixture 'BepInEx\plugins\BigWalk.Assist\BigWalk.Assist.dll')) { throw 'Preflight failure left a partial plugin installation.' }
Write-Host 'PASS: install, repeat install, uninstall, original-file preservation, path traversal rejection, foreign-loader collision preflight.'
