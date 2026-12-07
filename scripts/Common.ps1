Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-BigWalkReleaseVersion([ValidateSet('Full','Laser')][string]$Edition = 'Full') {
    $source = Join-Path (Split-Path $PSScriptRoot -Parent) 'shared\DesktopProtocol.cs'
    $raw = Get-Content -LiteralPath $source -Raw -Encoding UTF8
    $sections = [regex]::Match($raw, '(?s)#if LASER_ONLY(?<laser>.*?)#else(?<full>.*?)#endif')
    $section = $sections.Groups[$Edition.ToLowerInvariant()].Value
    $version = [regex]::Match($section, 'const string Version = "([^"]+)"').Groups[1].Value
    if ($version -notmatch '^\d+\.\d+\.\d+(?:-[a-z][a-z0-9]*\.[1-9]\d*)?$') { throw 'Invalid main or sub-edition release version.' }
    return $version
}

function Get-BigWalkPath([string]$ExplicitPath) {
    if ($ExplicitPath) { return (Resolve-Path -LiteralPath $ExplicitPath).Path }
    if ($env:BIGWALK_PATH) { return (Resolve-Path -LiteralPath $env:BIGWALK_PATH).Path }
    $steamRoots = @()
    foreach ($key in @('HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'HKLM:\SOFTWARE\Valve\Steam')) {
        if (Test-Path -LiteralPath $key) {
            $properties = Get-ItemProperty -LiteralPath $key
            foreach ($name in @('SteamPath', 'InstallPath')) {
                if ($properties.PSObject.Properties[$name] -and $properties.$name) { $steamRoots += $properties.$name }
            }
        }
    }
    $libraries = @($steamRoots)
    foreach ($steamRoot in $steamRoots) {
        $vdf = Join-Path $steamRoot 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf) {
            foreach ($match in [regex]::Matches((Get-Content -LiteralPath $vdf -Raw), '"path"\s+"([^"]+)"')) {
                $libraries += $match.Groups[1].Value.Replace('\\', '\')
            }
        }
    }
    foreach ($library in ($libraries | Select-Object -Unique)) {
        $candidate = Join-Path $library 'steamapps\common\Big Walk'
        if (Test-Path -LiteralPath (Join-Path $candidate 'Big Walk.exe')) { return (Resolve-Path -LiteralPath $candidate).Path }
    }
    throw 'Big Walk was not found. Supply -GamePath with the game installation directory.'
}

function Assert-BigWalkClosed {
    if (Get-Process -Name 'Big Walk' -ErrorAction SilentlyContinue) { throw 'Close Big Walk before installing or uninstalling.' }
}

function Assert-BigWalkDirectory([string]$GamePath) {
    foreach ($relative in @('Big Walk.exe', 'GameAssembly.dll', 'Big Walk_Data\il2cpp_data\Metadata\global-metadata.dat')) {
        if (-not (Test-Path -LiteralPath (Join-Path $GamePath $relative) -PathType Leaf)) { throw "Not a supported Big Walk installation: missing $relative" }
    }
}

function Get-ContainedPath([string]$Root, [string]$Relative) {
    $rootFull = [IO.Path]::GetFullPath($Root).TrimEnd('\') + '\'
    $target = [IO.Path]::GetFullPath((Join-Path $rootFull $Relative))
    if (-not $target.StartsWith($rootFull, [StringComparison]::OrdinalIgnoreCase)) { throw "Path escapes target directory: $Relative" }
    return $target
}
