<#
.SYNOPSIS
    Start local dev environment: Node server + WPF desktop app (with hot reload).

    Terminal 1: perfect_wholesaler_server  -> npm run dev  (tsx watch, port 5000)
    Terminal 2: POS.Client                 -> dotnet watch run

    Run from: perfect_wholesaler_desktop\
#>

$projectRoot = "D:\Twistark\Perfect Wholesaler\Project"
$serverDir   = "$projectRoot\perfect_wholesaler_server"
$desktopDir  = "$projectRoot\perfect_wholesaler_desktop\POS.Client"

Write-Host "`n  Perfect Wholesaler POS - Dev Mode`n" -ForegroundColor DarkBlue
Write-Host "  Server  : $serverDir" -ForegroundColor Gray
Write-Host "  Desktop : $desktopDir`n" -ForegroundColor Gray

# -- 1. Start backend server in new window -----------------------------------
Write-Host "  [1] Starting backend server (npm run dev)..." -ForegroundColor Cyan
Start-Process powershell -ArgumentList @(
    "-NoExit"
    "-Command"
    "Write-Host '  PERFECT WHOLESALER SERVER' -ForegroundColor Green; Set-Location '$serverDir'; npm run dev"
) -WindowStyle Normal

Start-Sleep -Seconds 2

# -- 2. Start WPF desktop with hot reload ------------------------------------
Write-Host "  [2] Starting WPF desktop (dotnet watch)..." -ForegroundColor Cyan
Start-Process powershell -ArgumentList @(
    "-NoExit"
    "-Command"
    "Write-Host '  PERFECT WHOLESALER DESKTOP' -ForegroundColor Magenta; Set-Location '$desktopDir'; dotnet watch run"
) -WindowStyle Normal

Write-Host "`n  Both processes started." -ForegroundColor Green
Write-Host "  Server  -> http://localhost:5000" -ForegroundColor White
Write-Host "  Desktop -> WPF app window`n" -ForegroundColor White
Write-Host "  Close the two PowerShell windows to stop everything.`n" -ForegroundColor Yellow
