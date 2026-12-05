[CmdletBinding()]
param([string]$GamePath, [switch]$CoreOnly)
. "$PSScriptRoot\..\scripts\Common.ps1"
$projectRoot = Split-Path $PSScriptRoot -Parent
$game = ''
if (-not $CoreOnly) { $game = Get-BigWalkPath $GamePath; Assert-BigWalkClosed }
$releaseVersion = [regex]::Match((Get-Content -LiteralPath (Join-Path $projectRoot 'shared\DesktopProtocol.cs') -Raw -Encoding UTF8), 'const string Version = "([0-9.]+)"').Groups[1].Value
$frameworkPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$buildRoot = Join-Path $projectRoot '.local\desktop-build'
$testExe = Join-Path $buildRoot 'DesktopTests.exe'
$payload = Join-Path $projectRoot "dist\BigWalkAssist-$releaseVersion.zip"
$arguments = @('/nologo','/noconfig','/nostdlib+','/target:exe','/platform:x64','/optimize+','/codepage:65001','/main:BigWalk.Desktop.DesktopTests',
    "/out:$testExe", "/resource:$payload,BigWalk.Payload.zip", "/resource:$buildRoot\payload-manifest.json,BigWalk.PayloadManifest.json", "/resource:$buildRoot\notices.txt,BigWalk.Notices.txt")
foreach ($assembly in @('mscorlib','System','System.Core','Accessibility','System.Drawing','System.Windows.Forms','System.Web.Extensions','System.IO.Compression','System.IO.Compression.FileSystem')) {
    $arguments += '/reference:' + (Join-Path $frameworkPath "$assembly.dll")
}
$arguments += @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'shared'),(Join-Path $projectRoot 'desktop') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
$arguments += Join-Path $PSScriptRoot 'DesktopTests.cs'
$compiler = Get-ChildItem -LiteralPath (Join-Path $projectRoot '.tools\dotnet\sdk') -Directory | Sort-Object Name -Descending | Select-Object -First 1
& (Join-Path $projectRoot '.tools\dotnet\dotnet.exe') (Join-Path $compiler.FullName 'Roslyn\bincore\csc.dll') @arguments
if ($LASTEXITCODE -ne 0) { throw 'Desktop tests did not compile.' }
$fixture = Join-Path $projectRoot ('.local\desktop-test-' + [guid]::NewGuid().ToString('N'))
if ($CoreOnly) { & $testExe $fixture '--core-only' } else { & $testExe $fixture $game }
if ($LASTEXITCODE -ne 0) { throw "Desktop checks failed. Evidence: $fixture" }
Write-Host "Evidence: $fixture"
