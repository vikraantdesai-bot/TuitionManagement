<#
.SYNOPSIS
    Builds the Veers Academy API Windows-service installer (VeersAcademyApi-Setup-<version>.exe).

.DESCRIPTION
    1. Publishes TuitionManagement.Api self-contained for win-x64 (no .NET install needed on the
       server). It is a normal folder of files: no single-file bundle, trimming or packing, which
       keeps antivirus heuristics quiet.
    2. Optionally signs the API binaries and the setup with your code-signing certificate.
    3. Compiles VeersAcademyApi.iss with Inno Setup 6 (https://jrsoftware.org/isinfo.php,
       or: winget install JRSoftware.InnoSetup).

    For a new release, bump <Version> in TuitionManagement.Api.csproj (or pass -Version) and run
    this again. Running the new setup on the server upgrades the service in place.

.EXAMPLE
    .\installer\Api\build-installer.ps1

.EXAMPLE
    .\installer\Api\build-installer.ps1 -Version 1.1.0 -CertificateThumbprint 0123456789ABCDEF...
#>
[CmdletBinding()]
param(
    # Release version, e.g. 1.2.0. Defaults to <Version> in the API project.
    [string]$Version,

    # SHA1 thumbprint of a code-signing certificate in your certificate store. Optional, but a
    # signed setup avoids SmartScreen "unknown publisher" warnings and false AV positives.
    [string]$CertificateThumbprint,

    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'

$root       = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$project    = Join-Path $root 'src\TuitionManagement.Api\TuitionManagement.Api.csproj'
$publishDir = Join-Path $PSScriptRoot 'publish'
$outputDir  = Join-Path $PSScriptRoot 'Output'
$script     = Join-Path $PSScriptRoot 'VeersAcademyApi.iss'

if (-not $Version) {
    $Version = ([xml](Get-Content -Raw $project)).Project.PropertyGroup.Version |
        Where-Object { $_ } | Select-Object -First 1
}
if ($Version -notmatch '^\d+(\.\d+){1,3}$') {
    throw "Version '$Version' must look like 1.2.3 (numbers only)."
}
Write-Host "Building Veers Academy API $Version" -ForegroundColor Cyan

# --- 1. Publish ---------------------------------------------------------------------------
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }

& dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:Version=$Version -p:PublishSingleFile=false -p:PublishTrimmed=false `
    -p:DebugType=None -p:DebugSymbols=false -o $publishDir
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

# Per-machine files are created by the installer or the service, never shipped.
foreach ($name in 'appsettings.Development.json', 'appsettings.Production.json', 'jwt-signing.key') {
    $path = Join-Path $publishDir $name
    if (Test-Path $path) { Remove-Item $path -Force }
}

# --- 2. Optional code signing -------------------------------------------------------------
$signTool = $null
if ($CertificateThumbprint) {
    $signTool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
    if (-not $signTool) { throw 'signtool.exe not found. Install the Windows SDK to sign.' }

    # Our own binaries only; Microsoft's runtime files are already signed by Microsoft.
    $ours = Get-ChildItem $publishDir -File |
        Where-Object { $_.Name -like 'TuitionManagement*.dll' -or $_.Name -eq 'TuitionManagement.Api.exe' }
    & $signTool sign /sha1 $CertificateThumbprint /fd sha256 /tr $TimestampUrl /td sha256 $ours.FullName
    if ($LASTEXITCODE -ne 0) { throw 'Signing the API binaries failed.' }
}

# --- 3. Compile the setup -----------------------------------------------------------------
$iscc = @(
    (Get-Command ISCC.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source),
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1

if (-not $iscc) {
    Write-Warning "Inno Setup 6 was not found. The API is published to $publishDir."
    Write-Warning 'Install Inno Setup 6 (winget install JRSoftware.InnoSetup) and run this script again.'
    exit 1
}

$isccArgs = @("/DAppVersion=$Version", "/DPublishDir=$publishDir", "/DOutputDir=$outputDir")
if ($signTool) {
    # Inno Setup signs the setup and the uninstaller itself; $f is the file, $q a quote.
    $isccArgs += '/DSignToolName=veers'
    $isccArgs += "/Sveers=`$q$signTool`$q sign /sha1 $CertificateThumbprint /fd sha256 /tr $TimestampUrl /td sha256 `$f"
}
$isccArgs += $script

& $iscc @isccArgs
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compile failed.' }

$setup = Join-Path $outputDir "VeersAcademyApi-Setup-$Version.exe"
Write-Host "`nInstaller ready: $setup" -ForegroundColor Green
