[CmdletBinding()]
param([ValidateSet('Full','Laser')][string]$Edition = 'Full')
. "$PSScriptRoot\Common.ps1"
$projectRoot = Split-Path $PSScriptRoot -Parent
Push-Location $projectRoot
try {
    if ($Edition -eq 'Full') { & "$PSScriptRoot\Build-Icons.ps1" }
    $env:DOTNET_CLI_HOME = Join-Path $projectRoot '.local\dotnet-home'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    $env:NUGET_PACKAGES = Join-Path $projectRoot '.tools\nuget'
    $dotnetExe = Join-Path $projectRoot '.tools\dotnet\dotnet.exe'
    if (-not (Test-Path -LiteralPath $dotnetExe)) { $dotnetExe = (Get-Command dotnet -ErrorAction Stop).Source }
    if (-not (Test-Path -LiteralPath '.local\interop\Assembly-CSharp.dll')) { throw 'Run scripts\Prepare.ps1 first to generate game references.' }
    & $dotnetExe build 'src\BigWalk.Assist\BigWalk.Assist.csproj' -c Release --configfile 'NuGet.Config' -p:NuGetAudit=false "-p:Edition=$Edition" -v:minimal
    if ($LASTEXITCODE -ne 0) { throw 'Plugin build failed.' }
    & $dotnetExe build 'tests\MapGeometry\MapGeometry.csproj' --configfile 'NuGet.Config' -p:NuGetAudit=false -v:q
    if ($LASTEXITCODE -ne 0) { throw 'Geometry test build failed.' }
    & $dotnetExe 'tests\MapGeometry\bin\Debug\net8.0\MapGeometry.dll'
    if ($LASTEXITCODE -ne 0) { throw 'Geometry tests failed.' }
    & $dotnetExe build 'tests\LaserProtocol\LaserProtocol.csproj' --configfile 'NuGet.Config' -p:NuGetAudit=false -v:q
    if ($LASTEXITCODE -ne 0) { throw 'Laser protocol test build failed.' }
    & $dotnetExe 'tests\LaserProtocol\bin\Debug\net8.0\LaserProtocol.dll'
    if ($LASTEXITCODE -ne 0) { throw 'Laser protocol tests failed.' }
    & $dotnetExe build 'tools\Audit\Audit.csproj' --configfile 'NuGet.Config' -p:NuGetAudit=false -v:q
    if ($LASTEXITCODE -ne 0) { throw 'Compatibility audit build failed.' }
    & $dotnetExe 'tools\Audit\bin\Debug\net8.0\Audit.dll' "src\BigWalk.Assist\bin\$Edition\Release\net6.0\BigWalk.Assist.dll" '.local\interop' '.tools\bepinex\BepInEx\core' '.tools\bepinex\dotnet'
    if ($LASTEXITCODE -ne 0) { throw 'The plugin calls a stripped, missing or unsafe Unity method.' }
} finally { Pop-Location }
