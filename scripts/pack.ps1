<#
.SYNOPSIS
    Builds Quick Search, runs its unit tests, checks its version, packs the release zip, and
    optionally installs it.

.DESCRIPTION
    Run this through PowerShell, not Bash: Bash mangles 'H:\5PT' into 'H:5PT'.
    SPT 5.0 build: compiles against the install's BepInEx\interop (launch the game once first).

    The zip is unpacked over the SPT root, so it carries the full path BepInEx/plugins/... and
    nothing else: no README or other loose file lands in a player's SPT folder. Entries are
    written by hand with forward slashes: PowerShell 5.1's Compress-Archive writes backslashes,
    which some extractors turn into file names instead of folders.

.PARAMETER SPTPath
    The SPT install root to compile against (and install into, with -Install). Its
    Assembly-CSharp.dll must be the SPT-patched one.

.PARAMETER Install
    Also copy the built plugin into the install's BepInEx\plugins.

.PARAMETER SkipTests
    Do not run the unit tests first.

.EXAMPLE
    scripts\pack.ps1 -SPTPath H:\5PT
    scripts\pack.ps1 -SPTPath H:\5PT -Install
#>
param(
    [Parameter(Mandatory = $true)][string] $SPTPath,
    [switch] $Install,
    [switch] $SkipTests
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\QuickSearch\QuickSearch.csproj'
$source = Join-Path $root 'src\QuickSearch\QuickSearchPlugin.cs'
$tests = Join-Path $root 'tests\QuickSearch.Tests\QuickSearch.Tests.csproj'

if (-not (Test-Path (Join-Path $SPTPath 'BepInEx\interop\Assembly-CSharp.dll'))) {
    throw "SPTPath '$SPTPath' has no BepInEx\interop\Assembly-CSharp.dll: not an SPT 5 install, or the game has not been launched once."
}

# ---- version agreement -----------------------------------------------------------
$csprojVersion = ([xml](Get-Content $project)).Project.PropertyGroup.Version | Where-Object { $_ }
$sourceVersion = (Select-String -Path $source -Pattern 'PluginVersion\s*=\s*"([^"]+)"').Matches[0].Groups[1].Value
if ($csprojVersion -ne $sourceVersion) {
    throw "Version mismatch: csproj says '$csprojVersion', QuickSearchPlugin.PluginVersion says '$sourceVersion'."
}
$version = $csprojVersion
Write-Host "Version $version" -ForegroundColor Cyan

# ---- tests -----------------------------------------------------------------------
if (-not $SkipTests) {
    dotnet test $tests --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Unit tests failed.' }
}

# ---- build -----------------------------------------------------------------------
dotnet build $project -c Release "-p:SPTPath=$SPTPath" -p:DeployToSPT=false --nologo
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
$built = Join-Path $root 'src\QuickSearch\bin\Release\QuickSearch.dll'

# ---- zip -------------------------------------------------------------------------
$entries = [ordered]@{
    'BepInEx/plugins/QuickSearch/QuickSearch.dll' = $built
}

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$zip = Join-Path $dist "QuickSearch-$version-SPT5.0.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }

$archive = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($e in $entries.GetEnumerator()) {
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $e.Value, $e.Key, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally {
    $archive.Dispose()
}

$check = [System.IO.Compression.ZipFile]::OpenRead($zip)
try {
    $names = @($check.Entries | ForEach-Object { $_.FullName })
}
finally {
    $check.Dispose()
}
$missing = $entries.Keys | Where-Object { $names -notcontains $_ }
if ($missing) { throw "Zip is missing: $($missing -join ', ')" }
if ($names.Count -ne $entries.Count) { throw "Zip holds unexpected entries: $($names -join ', ')" }
Write-Host "Packed $zip" -ForegroundColor Green
$names | ForEach-Object { Write-Host "  $_" }

# ---- install ---------------------------------------------------------------------
if ($Install) {
    if (Get-Process EscapeFromTarkov, SPT.Server -ErrorAction SilentlyContinue) {
        throw 'The game or the SPT server is running; close both before installing.'
    }
    $dest = Join-Path $SPTPath 'BepInEx\plugins\QuickSearch'
    New-Item -ItemType Directory -Force -Path $dest | Out-Null
    Copy-Item $built $dest -Force
    Write-Host "Installed to $dest" -ForegroundColor Green
}
