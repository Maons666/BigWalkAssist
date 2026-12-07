[CmdletBinding()]
param([switch]$SkipPluginBuild, [string]$OutputDirectory, [ValidateSet('Full','Laser')][string]$Edition = 'Full')
. "$PSScriptRoot\Common.ps1"
$projectRoot = Split-Path $PSScriptRoot -Parent
Push-Location $projectRoot
try {
    if (-not $SkipPluginBuild) { & "$PSScriptRoot\Build.ps1" -Edition $Edition }
    & "$PSScriptRoot\Package.ps1" -Edition $Edition
    $releaseVersion = Get-BigWalkReleaseVersion $Edition
    $package = Join-Path $projectRoot "dist\BigWalkAssist-$releaseVersion"
    $payload = Join-Path $projectRoot "dist\BigWalkAssist-$releaseVersion.zip"
    $outputRoot = Join-Path $projectRoot ".local\desktop-build-$Edition"
    New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
    $files = @()
    $loader = Join-Path $package 'loader'
    foreach ($file in Get-ChildItem -LiteralPath $loader -Recurse -File) {
        $relative = $file.FullName.Substring($loader.Length).TrimStart('\')
        $files += [pscustomobject]@{ Relative=$relative; Entry="BigWalkAssist-$releaseVersion/loader/" + $relative.Replace('\','/'); Sha256=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash; Kind='loader' }
    }
    $pluginRelative = 'BepInEx\plugins\BigWalk.Assist\BigWalk.Assist.dll'
    $files += [pscustomobject]@{ Relative=$pluginRelative; Entry="BigWalkAssist-$releaseVersion/" + $pluginRelative.Replace('\','/'); Sha256=(Get-FileHash -LiteralPath (Join-Path $package $pluginRelative) -Algorithm SHA256).Hash; Kind='plugin' }
    $manifest = Join-Path $outputRoot 'payload-manifest.json'
    [pscustomobject]@{ Version=$releaseVersion; Files=$files } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $manifest -Encoding UTF8
    $notices = Join-Path $outputRoot 'notices.txt'
    $parts = @('README.md','VERSIONING.md','VALIDATION.md','THIRD-PARTY-NOTICES.md','licenses\BepInEx-LGPL-2.1.txt','licenses\Il2CppInterop-LGPL-3.0.txt') | ForEach-Object { Get-Content -LiteralPath (Join-Path $projectRoot $_) -Raw -Encoding UTF8 }
    [IO.File]::WriteAllText($notices, ($parts -join "`r`n`r`n"), (New-Object Text.UTF8Encoding($false)))
    $frameworkPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = 'dist\release\' + $Edition.ToLowerInvariant() }
    $releaseOutput = if ([IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory } else { Join-Path $projectRoot $OutputDirectory }
    New-Item -ItemType Directory -Path $releaseOutput -Force | Out-Null
    $exe = Join-Path $releaseOutput "BigWalkAssist-v$releaseVersion.exe"
    $arguments = @('/nologo','/noconfig','/nostdlib+','/target:winexe','/platform:x64','/optimize+','/codepage:65001',
        "/out:$exe", "/win32manifest:$projectRoot\desktop\app.manifest", "/resource:$payload,BigWalk.Payload.zip", "/resource:$manifest,BigWalk.PayloadManifest.json", "/resource:$notices,BigWalk.Notices.txt")
    if ($Edition -eq 'Laser') { $arguments += '/define:LASER_ONLY' }
    foreach ($assembly in @('mscorlib','System','System.Core','Accessibility','System.Drawing','System.Windows.Forms','System.Web.Extensions','System.IO.Compression','System.IO.Compression.FileSystem')) {
        $arguments += '/reference:' + (Join-Path $frameworkPath "$assembly.dll")
    }
    $arguments += @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'shared'),(Join-Path $projectRoot 'desktop') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
    $dotnetExe = Join-Path $projectRoot '.tools\dotnet\dotnet.exe'
    $compiler = Get-ChildItem -LiteralPath (Join-Path $projectRoot '.tools\dotnet\sdk') -Directory | Sort-Object Name -Descending | Select-Object -First 1
    & $dotnetExe (Join-Path $compiler.FullName 'Roslyn\bincore\csc.dll') @arguments
    if ($LASTEXITCODE -ne 0) { throw 'Desktop compilation failed.' }
    $hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
    "$hash  $([IO.Path]::GetFileName($exe))" | Set-Content -LiteralPath "$exe.sha256" -Encoding ASCII
    foreach ($source in @($payload, (Join-Path $projectRoot 'THIRD-PARTY-NOTICES.md'))) {
        $destination = Join-Path $releaseOutput ([IO.Path]::GetFileName($source))
        if ([IO.Path]::GetFullPath($source) -ne [IO.Path]::GetFullPath($destination)) { Copy-Item -LiteralPath $source -Destination $destination -Force }
    }
    $assetNames = @([IO.Path]::GetFileName($exe), [IO.Path]::GetFileName($payload), ([IO.Path]::GetFileName($exe) + '.sha256'), 'THIRD-PARTY-NOTICES.md')
    $sums = foreach ($name in $assetNames) { $assetHash = (Get-FileHash -LiteralPath (Join-Path $releaseOutput $name) -Algorithm SHA256).Hash; "$assetHash  $name" }
    [IO.File]::WriteAllLines((Join-Path $releaseOutput 'SHA256SUMS.txt'), $sums, [Text.Encoding]::ASCII)
    Write-Host "Release directory: $releaseOutput"
    Write-Host "Single-file EXE: $exe"
    Write-Host "Bytes: $((Get-Item -LiteralPath $exe).Length)"
    Write-Host "SHA256: $hash"
} finally { Pop-Location }
