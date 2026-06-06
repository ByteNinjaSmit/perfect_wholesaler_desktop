#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Uninstaller for Perfect Wholesaler POS Billing Software
#>

param([switch]$Silent)

$AppName      = "Perfect Wholesaler POS"
$InstallDir   = "C:\Program Files\Perfect Wholesaler POS"
$UninstallKey = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PerfectWholesalerPOS"

# Read install location from registry if exists
if (Test-Path $UninstallKey) {
    $regDir = (Get-ItemProperty $UninstallKey -ErrorAction SilentlyContinue).InstallLocation
    if ($regDir -and (Test-Path $regDir)) { $InstallDir = $regDir }
}

function Write-Log {
    param([string]$Msg, [string]$Color = "White")
    Write-Host $Msg -ForegroundColor $Color
}

Write-Log ""
Write-Log "  Perfect Wholesaler POS - Uninstaller" "DarkRed"
Write-Log ""

if (-not (Test-Path $InstallDir)) {
    Write-Log "Application not found at: $InstallDir" "Yellow"
    Write-Log "Cleaning up registry entries..."
    Remove-Item -Path $UninstallKey -Recurse -Force -ErrorAction SilentlyContinue
    exit 0
}

if (-not $Silent) {
    $confirm = Read-Host "Are you sure you want to uninstall '$AppName'? [Y/N]"
    if ($confirm -notmatch "^[Yy]") { Write-Log "Uninstall cancelled." "Yellow"; exit 0 }

    $keepData = Read-Host "Keep application data (logs, backups, reports)? [Y/N]"
}

# Stop running instance
Write-Log "Stopping running instances..."
Get-Process -Name "POS.Client" -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 1

# Remove Desktop shortcut
Write-Log "Removing shortcuts..."
Remove-Item "$env:Public\Desktop\Perfect Wholesaler POS.lnk" -Force -ErrorAction SilentlyContinue

# Remove Start Menu folder
$startMenuDir = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Perfect Wholesaler"
Remove-Item $startMenuDir -Recurse -Force -ErrorAction SilentlyContinue

# Remove firewall rule
Write-Log "Removing firewall rule..."
Remove-NetFirewallRule -DisplayName $AppName -ErrorAction SilentlyContinue

# Remove app data (optional)
if (-not $Silent -and $keepData -notmatch "^[Yy]") {
    Write-Log "Removing application data..."
    Remove-Item "$env:ProgramData\PerfectWholesalerPOS" -Recurse -Force -ErrorAction SilentlyContinue
}

# Remove install directory
Write-Log "Removing application files..."
Start-Sleep -Seconds 1
try {
    Remove-Item $InstallDir -Recurse -Force -ErrorAction Stop
} catch {
    # Schedule deletion on next reboot if files are locked
    Write-Log "Some files locked. Scheduling removal on next reboot." "Yellow"
    $null = Start-Process "cmd.exe" -ArgumentList "/c rd /s /q `"$InstallDir`"" -WindowStyle Hidden
}

# Remove registry entry
Write-Log "Removing registry entries..."
Remove-Item -Path $UninstallKey -Recurse -Force -ErrorAction SilentlyContinue

Write-Log ""
Write-Log "Perfect Wholesaler POS has been uninstalled." "Green"
Write-Log ""

if (-not $Silent) {
    Write-Host "Press any key to exit..."
    $null = $Host.UI.RawUI.ReadKey("NoEcho,IncludeKeyDown")
}
