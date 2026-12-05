[CmdletBinding()]
param()
. "$PSScriptRoot\Common.ps1"
$root = Split-Path $PSScriptRoot -Parent
$dist = Join-Path $root 'dist'
$releaseVersion = [regex]::Match((Get-Content -LiteralPath (Join-Path $root 'shared\DesktopProtocol.cs') -Raw -Encoding UTF8), 'const string Version = "([0-9.]+)"').Groups[1].Value
if (-not $releaseVersion) { throw 'Release version was not found.' }
$package = Join-Path $dist "BigWalkAssist-$releaseVersion"
New-Item -ItemType Directory -Path $package,(Join-Path $package 'scripts'),(Join-Path $package 'BepInEx\plugins\BigWalk.Assist'),(Join-Path $package 'loader') -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'src\BigWalk.Assist\bin\Release\net6.0\BigWalk.Assist.dll') -Destination (Join-Path $package 'BepInEx\plugins\BigWalk.Assist\BigWalk.Assist.dll') -Force
foreach ($name in @('Common.ps1','Install.ps1','Uninstall.ps1')) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination (Join-Path $package "scripts\$name") -Force }
foreach ($name in @('README.md','VALIDATION.md','THIRD-PARTY-NOTICES.md','Install.cmd','Uninstall.cmd')) { Copy-Item -LiteralPath (Join-Path $root $name) -Destination (Join-Path $package $name) -Force }
Get-ChildItem -LiteralPath (Join-Path $root '.tools\bepinex') -Force | Copy-Item -Destination (Join-Path $package 'loader') -Recurse -Force
Copy-Item -LiteralPath (Join-Path $root 'licenses') -Destination $package -Recurse -Force
Copy-Item -LiteralPath (Join-Path $root 'validation') -Destination $package -Recurse -Force
$zip = Join-Path $dist "BigWalkAssist-$releaseVersion.zip"
Compress-Archive -LiteralPath $package -DestinationPath $zip -Force
Get-FileHash -LiteralPath $zip -Algorithm SHA256 | Format-List
Write-Host "Created $zip"
