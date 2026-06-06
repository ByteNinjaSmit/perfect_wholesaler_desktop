<#
.SYNOPSIS
    Build and run in development mode.
#>

$projectDir = Join-Path (Split-Path $PSScriptRoot) "POS.Client"

Write-Host "Building in Debug mode..." -ForegroundColor Cyan
Set-Location $projectDir
& dotnet run --configuration Debug

