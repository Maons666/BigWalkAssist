[CmdletBinding()]
param([string]$GamePath)
. "$PSScriptRoot\Common.ps1"
$projectRoot = Split-Path $PSScriptRoot -Parent
$game = Get-BigWalkPath $GamePath
Assert-BigWalkDirectory $game
$ProgressPreference = 'SilentlyContinue'
Push-Location $projectRoot
try {
    New-Item -ItemType Directory -Path '.tools\downloads','.tools\cpp2il','.local' -Force | Out-Null
    function Get-CheckedFile([string]$Uri, [string]$File, [string]$Hash, [string]$Algorithm = 'SHA256') {
        if (-not (Test-Path -LiteralPath $File)) { Invoke-WebRequest -Uri $Uri -OutFile $File -UseBasicParsing -TimeoutSec 600 }
        if ((Get-FileHash -LiteralPath $File -Algorithm $Algorithm).Hash -ne $Hash) { throw "Checksum mismatch: $File" }
    }
    Get-CheckedFile 'https://builds.dotnet.microsoft.com/dotnet/Sdk/8.0.428/dotnet-sdk-8.0.428-win-x64.zip' '.tools\downloads\dotnet-sdk.zip' 'cce1dc5cfb2c5b73ddd9d3658f6009deb85be3a58dbec44a6dfe3910bb32b044ad2fc6bb28c77aded70c73270a204d207fe790dcb82ffca6c7b42c1335b51c21' 'SHA512'
    if (-not (Test-Path -LiteralPath '.tools\dotnet\dotnet.exe')) { Expand-Archive -LiteralPath '.tools\downloads\dotnet-sdk.zip' -DestinationPath '.tools\dotnet' -Force }
    Get-CheckedFile 'https://github.com/SamboyCoding/Cpp2IL/releases/download/2022.1.0-pre-release.21/Cpp2IL-2022.1.0-pre-release.21-Windows.exe' '.tools\cpp2il\Cpp2IL.exe' '663fb432433b4371fd1ee0ebc321a8fff2a9aac5ac4230c843f9e03ddee4e04c'
    Get-CheckedFile 'https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785%2B6abdba4.zip' '.tools\downloads\bepinex-785.zip' '2A7CBF74D26ABE4765C3E662DB1721B923BAC39849EBFEF2CA5DC7DE7E2D9B7F'
    if (-not (Test-Path -LiteralPath '.tools\bepinex\winhttp.dll')) { Expand-Archive -LiteralPath '.tools\downloads\bepinex-785.zip' -DestinationPath '.tools\bepinex' -Force }
    Get-CheckedFile 'https://unity.bepinex.dev/libraries/6000.3.17.zip' '.tools\downloads\unity-6000.3.17.zip' '00056A1EE303BB1F3833C3B8680440324AF2C5EB3B7E70F1C76171CF3ACAD19B'
    if (-not (Test-Path -LiteralPath '.tools\unity-libs\UnityEngine.CoreModule.dll')) { Expand-Archive -LiteralPath '.tools\downloads\unity-6000.3.17.zip' -DestinationPath '.tools\unity-libs' -Force }
    New-Item -ItemType Directory -Path '.tools\bepinex\BepInEx\unity-libs' -Force | Out-Null
    Copy-Item -LiteralPath '.tools\downloads\unity-6000.3.17.zip' -Destination '.tools\bepinex\BepInEx\unity-libs\6000.3.17.zip' -Force
    $engineVersion = (Get-Item -LiteralPath (Join-Path $game 'UnityPlayer.dll')).VersionInfo.ProductVersion
    if ($engineVersion -notlike '6000.3.17f1*') { throw "This project targets Unity 6000.3.17f1; detected $engineVersion. Update dependencies before building." }
    & '.\.tools\cpp2il\Cpp2IL.exe' --game-path $game --exe-name 'Big Walk' --use-processor attributeinjector --output-as dummydll --output-to '.local\dummy' *> '.local\cpp2il.log'
    if ($LASTEXITCODE -ne 0) { throw 'Cpp2IL failed; see .local\cpp2il.log' }
    $env:DOTNET_CLI_HOME = Join-Path $projectRoot '.local\dotnet-home'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    $env:NUGET_PACKAGES = Join-Path $projectRoot '.tools\nuget'
    & '.\.tools\dotnet\dotnet.exe' build 'tools\InteropGen\InteropGen.csproj' --configfile 'NuGet.Config' -p:NuGetAudit=false -v:q
    if ($LASTEXITCODE -ne 0) { throw 'Interop generator build failed.' }
    & '.\.tools\dotnet\dotnet.exe' 'tools\InteropGen\bin\Debug\net8.0\InteropGen.dll' '.local\dummy' '.local\interop' '.tools\unity-libs' (Join-Path $game 'GameAssembly.dll') *> '.local\interop-generation.log'
    if ($LASTEXITCODE -ne 0) { throw 'Interop generation failed; see .local\interop-generation.log' }
    Write-Host 'Build references are ready. Run scripts\Build.ps1.'
} finally { Pop-Location }
