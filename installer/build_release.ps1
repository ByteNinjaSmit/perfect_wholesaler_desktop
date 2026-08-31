<#
.SYNOPSIS
    Build production release for Perfect Wholesaler POS.
    Creates a self-contained single-file exe, bundles the documentation set,
    and packages the ZIP + MSI installers.
.EXAMPLE
    .\build_release.ps1
    .\build_release.ps1 -Version "2.3.0" -ApiUrl "https://billing.perfectwholesaler.in/api/v1" -Package
#>

param(
    [string]$Version = "2.4.0",
    [string]$ApiUrl  = "https://billing.perfectwholesaler.in/api/v1",
    [string]$FeedUrl = "https://billing.perfectwholesaler.in/updates",
    [switch]$Package,
    [switch]$SkipMsi,

    # Code signing (optional). See installer\signing\README.md.
    [string]$SignCertPath     = $env:PW_SIGN_PFX,
    [string]$SignCertPassword = $env:PW_SIGN_PFX_PASSWORD,
    [string]$SignThumbprint   = $env:PW_SIGN_THUMBPRINT
)

$ErrorActionPreference = "Stop"
$root        = Split-Path $PSScriptRoot
$projectDir  = Join-Path $root "POS.Client"
$publishDir  = Join-Path $PSScriptRoot "publish"
$signScript  = Join-Path $PSScriptRoot "signing\Sign-Artifacts.ps1"

# Resolve signing args once; $signArgs is splatted into Sign-Artifacts.ps1.
$signArgs = $null
if ($SignThumbprint) {
    $signArgs = @{ Thumbprint = $SignThumbprint }
} elseif ($SignCertPath -and (Test-Path $SignCertPath)) {
    $signArgs = @{ CertPath = $SignCertPath; CertPassword = $SignCertPassword }
}
function Invoke-Sign {
    param([Parameter(Mandatory)] [string[]]$Path)
    if (-not $signArgs) { Write-Host "  (signing skipped - no cert configured)" -ForegroundColor Yellow; return }
    & $signScript @signArgs -Path $Path
}
$docsSrcDir  = Join-Path $PSScriptRoot "docs"
$docsOutDir  = Join-Path $publishDir "Docs"
$outZip      = Join-Path $PSScriptRoot "PerfectWholesalerPOS-v$Version-Setup.zip"

function Step { param([string]$Msg) Write-Host "`n  >> $Msg" -ForegroundColor Cyan }

Write-Host "`n  Perfect Wholesaler POS - Release Build v$Version" -ForegroundColor DarkBlue
Write-Host "  API: $ApiUrl`n" -ForegroundColor DarkBlue

# Clean
Step "Cleaning previous build..."
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
New-Item -ItemType Directory -Path $publishDir -Force | Out-Null

# Build
Step "Building release (self-contained single-file)..."
$publishArgs = @(
    "publish"
    "$projectDir\POS.Client.csproj"
    "--configuration"; "Release"
    "--runtime"; "win-x64"
    "--self-contained"; "true"
    "--output"; $publishDir
    "-p:PublishSingleFile=true"
    "-p:EnableCompressionInSingleFile=true"
    "-p:IncludeNativeLibrariesForSelfExtract=true"
    "-p:PublishReadyToRun=true"
    "-p:AssemblyVersion=$Version.0"
    "-p:FileVersion=$Version.0"
    "-p:Version=$Version"
)
& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { Write-Host "  BUILD FAILED" -ForegroundColor Red; exit 1 }

# Strip debug symbols - they are not shipped to clients.
Step "Removing debug symbols..."
Get-ChildItem $publishDir -Filter *.pdb -Recurse -File | Remove-Item -Force

# Authenticode-sign the application before it is bundled / hashed.
Step "Signing application binaries..."
Invoke-Sign -Path @("$publishDir\POS.Client.exe")

# Production appsettings
Step "Writing production appsettings.json..."
$cfg = [ordered]@{
    ApiSettings = [ordered]@{ BaseUrl = $ApiUrl; Timeout = 30 }
    AppSettings = [ordered]@{
        AppName        = "Perfect Wholesaler POS"
        Version        = $Version
        FirmName       = "Perfect Wholesaler"
        DefaultPrinter = "Thermal"
        Environment    = "Production"
    }
    UpdateSettings = [ordered]@{
        FeedUrl        = $FeedUrl
        Channel        = "stable"
        CheckOnStartup = $true
    }
}
$cfg | ConvertTo-Json -Depth 5 | Out-File "$publishDir\appsettings.json" -Encoding utf8 -Force
Copy-Item "$publishDir\appsettings.json" "$publishDir\appsettings.Production.json" -Force

# Copy installer scripts
Step "Copying installer scripts..."
Copy-Item "$PSScriptRoot\Install-PerfectWholesalerPOS.ps1"   $publishDir -Force
Copy-Item "$PSScriptRoot\Uninstall-PerfectWholesalerPOS.ps1" $publishDir -Force
# Ship the public code-signing cert so the installer can self-trust it.
$cerSrc = Join-Path $PSScriptRoot "signing\pw-codesign.cer"
if (Test-Path $cerSrc) { Copy-Item $cerSrc $publishDir -Force }

# Documentation set
Step "Bundling documentation set..."
if (-not (Test-Path $docsSrcDir)) { Write-Host "  ERROR: docs folder missing at $docsSrcDir" -ForegroundColor Red; exit 1 }
New-Item -ItemType Directory -Path $docsOutDir -Force | Out-Null
Copy-Item "$docsSrcDir\*.md" $docsOutDir -Force
$licenseSrc = Join-Path $PSScriptRoot "wix\License.rtf"
if (Test-Path $licenseSrc) { Copy-Item $licenseSrc (Join-Path $docsOutDir "LICENSE.rtf") -Force }
$docCount = (Get-ChildItem $docsOutDir -File).Count
Write-Host "  Docs bundled: $docCount file(s)" -ForegroundColor Green

# Batch launchers
Step "Creating INSTALL.bat and UNINSTALL.bat..."
"@echo off`r`npowershell.exe -ExecutionPolicy Bypass -File `"%~dp0Install-PerfectWholesalerPOS.ps1`"`r`npause" |
    Out-File "$publishDir\INSTALL.bat" -Encoding ascii -Force

"@echo off`r`npowershell.exe -ExecutionPolicy Bypass -File `"%~dp0Uninstall-PerfectWholesalerPOS.ps1`"`r`npause" |
    Out-File "$publishDir\UNINSTALL.bat" -Encoding ascii -Force

# Build metadata
Step "Writing VERSION.json..."
[ordered]@{
    product     = "Perfect Wholesaler POS"
    version     = $Version
    channel     = "production"
    apiBaseUrl  = $ApiUrl
    healthUrl   = "https://billing.perfectwholesaler.in/health"
    builtAtUtc  = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
    builtOn     = $env:COMPUTERNAME
    runtime     = "win-x64, self-contained (.NET runtime not required)"
    targetOs    = "Windows 10 / 11 (64-bit)"
} | ConvertTo-Json -Depth 4 | Out-File "$publishDir\VERSION.json" -Encoding utf8 -Force

# README
Step "Writing README.txt..."
@"
Perfect Wholesaler POS v$Version  (Production)
==============================================

API SERVER
  $ApiUrl
  Health check: https://billing.perfectwholesaler.in/health

INSTALL
  Right-click INSTALL.bat -> Run as Administrator

  Or from PowerShell (Admin):
    powershell -ExecutionPolicy Bypass -File Install-PerfectWholesalerPOS.ps1
    powershell -ExecutionPolicy Bypass -File Install-PerfectWholesalerPOS.ps1 -Silent

  Custom install path / API URL:
    powershell -ExecutionPolicy Bypass -File Install-PerfectWholesalerPOS.ps1 ``
        -InstallDir "D:\PerfectWholesalerPOS" -ApiUrl "$ApiUrl"

UNINSTALL
  Control Panel -> Programs -> Perfect Wholesaler POS -> Uninstall
  Or right-click UNINSTALL.bat -> Run as Administrator

DOCUMENTATION  (Docs folder)
  00-INDEX.md                 Start here
  01-INSTALLATION-GUIDE.md    Requirements, install, upgrade, uninstall
  02-USER-GUIDE.md            Every screen and daily working routine
  03-KEYBOARD-SHORTCUTS.md    Billing function keys
  04-CONFIGURATION.md         appsettings.json, endpoint, network, printers
  05-ROLES-AND-PERMISSIONS.md RBAC modules and role presets
  06-TROUBLESHOOTING.md       Fixes for common problems
  07-RELEASE-NOTES.md         What changed in this version
  LICENSE.rtf                 Licence terms

DEFAULT INSTALL PATH
  C:\Program Files\Perfect Wholesaler POS

DATA FOLDERS
  C:\ProgramData\PerfectWholesalerPOS\Logs
  C:\ProgramData\PerfectWholesalerPOS\Backup
  C:\ProgramData\PerfectWholesalerPOS\Reports

REQUIREMENTS
  Windows 10 / 11 (64-bit)
  .NET 9 Runtime NOT required (self-contained)
  Outbound HTTPS (443) access to billing.perfectwholesaler.in

INTEGRITY
  Verify files against SHA256SUMS.txt:
    Get-FileHash .\POS.Client.exe -Algorithm SHA256
"@ | Out-File "$publishDir\README.txt" -Encoding utf8 -Force

# Checksums (written last so it covers every shipped file)
Step "Writing SHA256SUMS.txt..."
$sumFile = Join-Path $publishDir "SHA256SUMS.txt"
$lines = Get-ChildItem $publishDir -Recurse -File |
    Where-Object { $_.Name -ne "SHA256SUMS.txt" -and $_.Extension -ne ".pdb" } |
    Sort-Object FullName |
    ForEach-Object {
        $rel = $_.FullName.Substring($publishDir.Length + 1)
        "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash, $rel
    }
$lines | Out-File $sumFile -Encoding utf8 -Force

# ZIP
if ($Package) {
    Step "Creating installer ZIP..."
    if (Test-Path $outZip) { Remove-Item $outZip -Force }
    Compress-Archive -Path "$publishDir\*" -DestinationPath $outZip
    $zipMB = [math]::Round((Get-Item $outZip).Length / 1MB, 1)
    Write-Host "  ZIP: $outZip ($zipMB MB)" -ForegroundColor Green
}

# MSI
if ($Package -and -not $SkipMsi) {
    Step "Building MSI installer (WiX)..."
    $outMsi = Join-Path $PSScriptRoot "PerfectWholesalerPOS-v$Version.msi"
    Push-Location $PSScriptRoot
    & dotnet wix build -arch x64 `
        -ext WixToolset.UI.wixext -ext WixToolset.Util.wixext -ext WixToolset.Firewall.wixext `
        -d ProductVersion=$Version `
        -d PublishDir="publish" `
        -b "wix" `
        -o $outMsi `
        "wix\Package.wxs"
    Pop-Location
    if ($LASTEXITCODE -ne 0) { Write-Host "  MSI BUILD FAILED" -ForegroundColor Red; exit 1 }
    Step "Signing MSI..."
    Invoke-Sign -Path @($outMsi)
    $msiMB = [math]::Round((Get-Item $outMsi).Length / 1MB, 1)
    Write-Host "  MSI: $outMsi ($msiMB MB)" -ForegroundColor Green
}

# Summary
$exeItem = Get-Item "$publishDir\POS.Client.exe" -ErrorAction SilentlyContinue
$exeMB   = if ($exeItem) { [math]::Round($exeItem.Length / 1MB, 1) } else { "?" }

Write-Host "`n  Build complete!" -ForegroundColor Green
Write-Host "  Version : $Version"
Write-Host "  API     : $ApiUrl"
Write-Host "  Output  : $publishDir"
Write-Host "  EXE     : $exeMB MB"
Write-Host "`n  To install: right-click INSTALL.bat -> Run as Administrator`n" -ForegroundColor Yellow
