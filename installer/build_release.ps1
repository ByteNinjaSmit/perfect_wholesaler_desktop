<#
.SYNOPSIS
    Build production release for Perfect Wholesaler POS.
    Creates self-contained single-file exe and packages installer.
.EXAMPLE
    .\build_release.ps1
    .\build_release.ps1 -Version "1.2.0" -ApiUrl "https://api.myserver.com/api" -Package
#>

param(
    [string]$Version = "1.0.0",
    [string]$ApiUrl  = "http://localhost:5000/api",
    [switch]$Package
)

$ErrorActionPreference = "Stop"
$root        = Split-Path $PSScriptRoot
$projectDir  = Join-Path $root "POS.Client"
$publishDir  = Join-Path $PSScriptRoot "publish"
$outZip      = Join-Path $PSScriptRoot "PerfectWholesalerPOS-v$Version-Setup.zip"

function Step { param([string]$Msg) Write-Host "`n  >> $Msg" -ForegroundColor Cyan }

Write-Host "`n  Perfect Wholesaler POS - Release Build v$Version`n" -ForegroundColor DarkBlue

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
)
& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { Write-Host "  BUILD FAILED" -ForegroundColor Red; exit 1 }

# Production appsettings
Step "Writing production appsettings.json..."
$cfg = @{
    ApiSettings = @{ BaseUrl = $ApiUrl; Timeout = 30 }
    AppSettings = @{
        AppName        = "Perfect Wholesaler POS"
        Version        = $Version
        FirmName       = "Perfect Wholesaler"
        DefaultPrinter = "Thermal"
        Environment    = "Production"
    }
}
$cfg | ConvertTo-Json -Depth 5 | Out-File "$publishDir\appsettings.json" -Encoding utf8 -Force

# Copy installer scripts
Step "Copying installer scripts..."
Copy-Item "$PSScriptRoot\Install-PerfectWholesalerPOS.ps1"   $publishDir -Force
Copy-Item "$PSScriptRoot\Uninstall-PerfectWholesalerPOS.ps1" $publishDir -Force

# Batch launchers
Step "Creating INSTALL.bat and UNINSTALL.bat..."
"@echo off`r`npowershell.exe -ExecutionPolicy Bypass -File `"%~dp0Install-PerfectWholesalerPOS.ps1`"`r`npause" |
    Out-File "$publishDir\INSTALL.bat" -Encoding ascii -Force

"@echo off`r`npowershell.exe -ExecutionPolicy Bypass -File `"%~dp0Uninstall-PerfectWholesalerPOS.ps1`"`r`npause" |
    Out-File "$publishDir\UNINSTALL.bat" -Encoding ascii -Force

# README
Step "Writing README.txt..."
@"
Perfect Wholesaler POS v$Version
=================================

INSTALL
  Right-click INSTALL.bat -> Run as Administrator

  Or from PowerShell (Admin):
    powershell -ExecutionPolicy Bypass -File Install-PerfectWholesalerPOS.ps1
    powershell -ExecutionPolicy Bypass -File Install-PerfectWholesalerPOS.ps1 -ApiUrl "https://your-api.com/api"

UNINSTALL
  Control Panel -> Programs -> Perfect Wholesaler POS -> Uninstall
  Or right-click UNINSTALL.bat -> Run as Administrator

DEFAULT INSTALL PATH
  C:\Program Files\Perfect Wholesaler POS

REQUIREMENTS
  Windows 10 / 11 (64-bit)
  .NET 9 Runtime NOT required (self-contained)
  Network access to billing API server
"@ | Out-File "$publishDir\README.txt" -Encoding utf8 -Force

# ZIP
if ($Package) {
    Step "Creating installer ZIP..."
    if (Test-Path $outZip) { Remove-Item $outZip -Force }
    Compress-Archive -Path "$publishDir\*" -DestinationPath $outZip
    $zipMB = [math]::Round((Get-Item $outZip).Length / 1MB, 1)
    Write-Host "  ZIP: $outZip ($zipMB MB)" -ForegroundColor Green
}

# MSI
if ($Package) {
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
    $msiMB = [math]::Round((Get-Item $outMsi).Length / 1MB, 1)
    Write-Host "  MSI: $outMsi ($msiMB MB)" -ForegroundColor Green
}

# Summary
$exeItem = Get-Item "$publishDir\POS.Client.exe" -ErrorAction SilentlyContinue
$exeMB   = if ($exeItem) { [math]::Round($exeItem.Length / 1MB, 1) } else { "?" }

Write-Host "`n  Build complete!" -ForegroundColor Green
Write-Host "  Output : $publishDir"
Write-Host "  EXE    : $exeMB MB"
Write-Host "`n  To install: right-click INSTALL.bat -> Run as Administrator`n" -ForegroundColor Yellow
