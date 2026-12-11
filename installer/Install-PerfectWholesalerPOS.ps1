#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Installer for Perfect Wholesaler POS Billing Software
.DESCRIPTION
    Installs the app, creates shortcuts, registers uninstaller in Add/Remove Programs.
    Must be run as Administrator.
.EXAMPLE
    .\Install-PerfectWholesalerPOS.ps1
    .\Install-PerfectWholesalerPOS.ps1 -InstallDir "D:\POS" -ApiUrl "https://billing.perfectwholesaler.in/api/v1"
#>

param(
    [string]$InstallDir   = "C:\Program Files\Perfect Wholesaler POS",
    [string]$ApiUrl       = "https://billing.perfectwholesaler.in/api/v1",
    [string]$FeedUrl      = "https://billing.perfectwholesaler.in/updates",
    [string]$Version      = "2.4.0",
    [switch]$Silent
)

$AppName      = "Perfect Wholesaler POS"
$Publisher    = "Twistark Technologies"
$ExeName      = "POS.Client.exe"
$UninstallKey = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PerfectWholesalerPOS"
$LogFile      = "$env:TEMP\PW_POS_Install.log"

function Write-Log {
    param([string]$Msg, [string]$Color = "White")
    $ts = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
    "$ts  $Msg" | Out-File -FilePath $LogFile -Append -Encoding utf8
    Write-Host $Msg -ForegroundColor $Color
}

function Show-Banner {
    Write-Host ""
    Write-Host "  ==============================================" -ForegroundColor DarkBlue
    Write-Host "     Perfect Wholesaler POS - Installer v$Version" -ForegroundColor DarkBlue
    Write-Host "          Billing & Inventory Software" -ForegroundColor DarkBlue
    Write-Host "  ==============================================" -ForegroundColor DarkBlue
    Write-Host ""
}

# --- Find publish directory ------------------------------------------------
$scriptDir   = $PSScriptRoot
$publishDir  = Join-Path $scriptDir "publish"
$releaseDir  = Join-Path (Split-Path $scriptDir) "POS.Client\bin\Release\net9.0-windows10.0.19041.0\publish"

if (Test-Path $publishDir) {
    $sourceDir = $publishDir
} elseif (Test-Path $releaseDir) {
    $sourceDir = $releaseDir
} else {
    Write-Log "ERROR: Cannot find publish directory. Run build_release.ps1 first." "Red"
    exit 1
}

Show-Banner
Write-Log "Starting installation..." "Cyan"
Write-Log "Source : $sourceDir"
Write-Log "Target : $InstallDir"
Write-Log "API URL: $ApiUrl"
Write-Log ""

# --- Trust the code-signing certificate (if shipped alongside) ------------
# Removes the "Unknown publisher" warning for this and future signed builds.
$cerPath = @(
    (Join-Path $scriptDir "pw-codesign.cer"),
    (Join-Path $scriptDir "signing\pw-codesign.cer")
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if ($cerPath) {
    Write-Log "Trusting code-signing certificate ($cerPath)..."
    try {
        $c = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2 $cerPath
        foreach ($store in 'Root', 'TrustedPublisher') {
            $have = Get-ChildItem "Cert:\LocalMachine\$store" -ErrorAction SilentlyContinue |
                Where-Object Thumbprint -eq $c.Thumbprint
            if (-not $have) {
                Import-Certificate -FilePath $cerPath -CertStoreLocation "Cert:\LocalMachine\$store" | Out-Null
            }
        }
        Write-Log "Certificate trusted (thumbprint $($c.Thumbprint))." "Green"
    } catch {
        Write-Log "WARNING: could not import signing certificate: $_" "Yellow"
    }
}

# --- Confirm -------------------------------------------------------------
if (-not $Silent) {
    $confirm = Read-Host "Install $AppName to '$InstallDir'? [Y/N]"
    if ($confirm -notmatch "^[Yy]") { Write-Log "Installation cancelled." "Yellow"; exit 0 }
}

# --- Stop running instance ---------------------------------------------
Write-Log "Checking for running instances..."
$running = Get-Process -Name "POS.Client" -ErrorAction SilentlyContinue
if ($running) {
    Write-Log "Stopping running POS instance..." "Yellow"
    $running | Stop-Process -Force
    Start-Sleep -Seconds 2
}

# --- Create install directory ----------------------------------------
Write-Log "Creating install directory..."
New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null

# --- Copy files ------------------------------------------------------
Write-Log "Copying application files..."
try {
    Copy-Item -Path "$sourceDir\*" -Destination $InstallDir -Recurse -Force
    Write-Log "Files copied successfully." "Green"
} catch {
    Write-Log "ERROR copying files: $_" "Red"
    exit 1
}

# --- Write production appsettings ----------------------------------
Write-Log "Writing production configuration..."
$appSettings = @{
    ApiSettings = @{
        BaseUrl = $ApiUrl
        Timeout = 30
    }
    AppSettings = @{
        AppName        = $AppName
        Version        = $Version
        FirmName       = "Perfect Wholesaler"
        DefaultPrinter = "Thermal"
        Environment    = "Production"
    }
    UpdateSettings = @{
        FeedUrl        = $FeedUrl
        Channel        = "stable"
        CheckOnStartup = $true
    }
} | ConvertTo-Json -Depth 5

$appSettings | Out-File -FilePath "$InstallDir\appsettings.json" -Encoding utf8 -Force

# --- Create Start Menu shortcut ----------------------------------
Write-Log "Creating Start Menu shortcut..."
$startMenuDir = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Perfect Wholesaler"
New-Item -ItemType Directory -Path $startMenuDir -Force | Out-Null

$wsh      = New-Object -ComObject WScript.Shell
$shortcut = $wsh.CreateShortcut("$startMenuDir\Perfect Wholesaler POS.lnk")
$shortcut.TargetPath       = "$InstallDir\$ExeName"
$shortcut.WorkingDirectory = $InstallDir
$shortcut.IconLocation     = "$InstallDir\$ExeName,0"
$shortcut.Description      = "Perfect Wholesaler Billing Software"
$shortcut.Save()

# Uninstall shortcut in Start Menu
$uninstShortcut = $wsh.CreateShortcut("$startMenuDir\Uninstall Perfect Wholesaler POS.lnk")
$uninstShortcut.TargetPath       = "powershell.exe"
$uninstShortcut.Arguments        = "-ExecutionPolicy Bypass -File `"$InstallDir\Uninstall-PerfectWholesalerPOS.ps1`""
$uninstShortcut.WorkingDirectory = $InstallDir
$uninstShortcut.Description      = "Uninstall Perfect Wholesaler POS"
$uninstShortcut.Save()

# --- Desktop shortcut ----------------------------------------------
Write-Log "Creating Desktop shortcut..."
$desktopShortcut = $wsh.CreateShortcut("$env:Public\Desktop\Perfect Wholesaler POS.lnk")
$desktopShortcut.TargetPath       = "$InstallDir\$ExeName"
$desktopShortcut.WorkingDirectory = $InstallDir
$desktopShortcut.IconLocation     = "$InstallDir\$ExeName,0"
$desktopShortcut.Description      = "Perfect Wholesaler Billing Software"
$desktopShortcut.Save()

# --- Copy uninstaller into install dir --------------------------------
Write-Log "Installing uninstaller..."
$uninstScript = Join-Path $scriptDir "Uninstall-PerfectWholesalerPOS.ps1"
if (Test-Path $uninstScript) {
    Copy-Item $uninstScript "$InstallDir\Uninstall-PerfectWholesalerPOS.ps1" -Force
}

# --- Register in Add/Remove Programs --------------------------------
Write-Log "Registering in Add/Remove Programs..."
$installSize = [math]::Round(((Get-ChildItem $InstallDir -Recurse | Measure-Object Length -Sum).Sum) / 1KB)

$uninstallCmd = "powershell.exe -ExecutionPolicy Bypass -File `"$InstallDir\Uninstall-PerfectWholesalerPOS.ps1`" -Silent"

New-Item -Path $UninstallKey -Force | Out-Null
Set-ItemProperty -Path $UninstallKey -Name "DisplayName"        -Value $AppName
Set-ItemProperty -Path $UninstallKey -Name "DisplayVersion"     -Value $Version
Set-ItemProperty -Path $UninstallKey -Name "Publisher"          -Value $Publisher
Set-ItemProperty -Path $UninstallKey -Name "InstallLocation"    -Value $InstallDir
Set-ItemProperty -Path $UninstallKey -Name "UninstallString"    -Value $uninstallCmd
Set-ItemProperty -Path $UninstallKey -Name "QuietUninstallString" -Value "$uninstallCmd -Silent"
Set-ItemProperty -Path $UninstallKey -Name "DisplayIcon"        -Value "$InstallDir\$ExeName,0"
Set-ItemProperty -Path $UninstallKey -Name "InstallDate"        -Value (Get-Date -Format "yyyyMMdd")
Set-ItemProperty -Path $UninstallKey -Name "EstimatedSize"      -Value $installSize -Type DWord
Set-ItemProperty -Path $UninstallKey -Name "NoModify"           -Value 1 -Type DWord
Set-ItemProperty -Path $UninstallKey -Name "NoRepair"           -Value 1 -Type DWord
Set-ItemProperty -Path $UninstallKey -Name "VersionMajor"       -Value 1 -Type DWord
Set-ItemProperty -Path $UninstallKey -Name "VersionMinor"       -Value 0 -Type DWord

# --- Firewall rule (allow API calls outbound) ------------------------
Write-Log "Adding firewall rule..."
$fwRule = Get-NetFirewallRule -DisplayName "$AppName" -ErrorAction SilentlyContinue
if (-not $fwRule) {
    New-NetFirewallRule -DisplayName $AppName `
        -Direction Outbound `
        -Action Allow `
        -Program "$InstallDir\$ExeName" `
        -Profile Any `
        -Description "Allow Perfect Wholesaler POS to connect to billing API" | Out-Null
}

# --- Set AppData folder with write permissions ----------------------
Write-Log "Setting up application data directory..."
$appDataDir = "$env:ProgramData\PerfectWholesalerPOS"
New-Item -ItemType Directory -Path "$appDataDir\Logs" -Force | Out-Null
New-Item -ItemType Directory -Path "$appDataDir\Backup" -Force | Out-Null
New-Item -ItemType Directory -Path "$appDataDir\Reports" -Force | Out-Null

# Grant all users write access to ProgramData folder
$acl  = Get-Acl $appDataDir
$rule = New-Object System.Security.AccessControl.FileSystemAccessRule(
    "Users", "Modify", "ContainerInherit,ObjectInherit", "None", "Allow"
)
$acl.SetAccessRule($rule)
Set-Acl $appDataDir $acl

Write-Log ""
Write-Log "==========================================" "Green"
Write-Log "   Installation completed successfully!"    "Green"
Write-Log "==========================================" "Green"
Write-Log ""
Write-Log "Install location : $InstallDir" "Cyan"
Write-Log "Log file         : $LogFile" "Cyan"
Write-Log ""
Write-Log "Launch from Desktop shortcut or Start Menu." "White"

if (-not $Silent) {
    $launch = Read-Host "Launch Perfect Wholesaler POS now? [Y/N]"
    if ($launch -match "^[Yy]") {
        Start-Process "$InstallDir\$ExeName"
    }
}
