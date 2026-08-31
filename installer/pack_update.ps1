<#
.SYNOPSIS
    Build a Velopack release for Perfect Wholesaler POS auto-update.

.DESCRIPTION
    Produces the update feed artifacts (Setup.exe, portable zip, *-full.nupkg,
    delta nupkg, releases.{channel}.json) under installer\Releases.

    First run on a machine: `dotnet tool install --global vpk`

    The feed is served as static files at $FeedUrl (nginx). To publish a release,
    copy the CONTENTS of installer\Releases to the server's ./updates directory
    (the GitHub Actions workflow does this automatically on a version tag).

.EXAMPLE
    .\pack_update.ps1 -Version 2.4.0
    .\pack_update.ps1 -Version 2.4.1 -ApiUrl "https://billing.perfectwholesaler.in/api/v1"
#>

param(
    [Parameter(Mandatory)] [string]$Version,
    [string]$ApiUrl   = "https://billing.perfectwholesaler.in/api/v1",
    [string]$FeedUrl  = "https://billing.perfectwholesaler.in/updates",
    [string]$Channel  = "stable",
    [switch]$SkipFeedDownload
)

$ErrorActionPreference = "Stop"
$root       = Split-Path $PSScriptRoot
$projectDir = Join-Path $root "POS.Client"
$publishDir = Join-Path $PSScriptRoot "publish-velopack"
$releaseDir = Join-Path $PSScriptRoot "Releases"
$icon       = Join-Path $projectDir "Resources\Icons\app.ico"

function Step { param([string]$Msg) Write-Host "`n  >> $Msg" -ForegroundColor Cyan }

Write-Host "`n  Perfect Wholesaler POS - Velopack Release v$Version ($Channel)" -ForegroundColor DarkBlue
Write-Host "  Feed: $FeedUrl`n" -ForegroundColor DarkBlue

# vpk present?
if (-not (Get-Command vpk -ErrorAction SilentlyContinue)) {
    Write-Host "  vpk (Velopack CLI) not found. Install it with:" -ForegroundColor Red
    Write-Host "    dotnet tool install --global vpk" -ForegroundColor Yellow
    exit 1
}

# Clean publish dir (NOT Releases — that holds prior versions for delta patches)
Step "Cleaning publish folder..."
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
New-Item -ItemType Directory -Path $publishDir -Force | Out-Null
New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null

# Publish self-contained FOLDER build (Velopack does its own single-file compression).
Step "Publishing (self-contained, framework folder)..."
& dotnet publish "$projectDir\POS.Client.csproj" `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    --output $publishDir `
    -p:PublishSingleFile=false `
    -p:AssemblyVersion="$Version.0" `
    -p:FileVersion="$Version.0" `
    -p:Version=$Version
if ($LASTEXITCODE -ne 0) { Write-Host "  BUILD FAILED" -ForegroundColor Red; exit 1 }

# Production configuration baked into the release.
Step "Writing production appsettings.json..."
$cfg = [ordered]@{
    ApiSettings    = [ordered]@{ BaseUrl = $ApiUrl; Timeout = 30 }
    AppSettings    = [ordered]@{
        AppName        = "Perfect Wholesaler POS"
        Version        = $Version
        FirmName       = "Perfect Wholesaler"
        DefaultPrinter = "Thermal"
        Environment    = "Production"
    }
    UpdateSettings = [ordered]@{ FeedUrl = $FeedUrl; Channel = $Channel; CheckOnStartup = $true }
}
$cfg | ConvertTo-Json -Depth 5 | Out-File "$publishDir\appsettings.json" -Encoding utf8 -Force
Copy-Item "$publishDir\appsettings.json" "$publishDir\appsettings.Production.json" -Force

# Build metadata (read by Help > About).
Step "Writing VERSION.json..."
[ordered]@{
    product    = "Perfect Wholesaler POS"
    version    = $Version
    channel    = $Channel
    apiBaseUrl = $ApiUrl
    feedUrl    = $FeedUrl
    builtAtUtc = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
    builtOn    = $env:COMPUTERNAME
} | ConvertTo-Json -Depth 4 | Out-File "$publishDir\VERSION.json" -Encoding utf8 -Force

# Pull existing releases so vpk can generate a delta patch against them.
if (-not $SkipFeedDownload) {
    Step "Downloading existing feed for delta base..."
    try {
        & vpk download http --url $FeedUrl --channel $Channel --outputDir $releaseDir
    } catch {
        Write-Host "  (no existing feed reachable - first release, full only)" -ForegroundColor Yellow
    }
}

# Pack.
Step "Packing Velopack release..."
$packArgs = @(
    "pack"
    "--packId";      "PerfectWholesalerPOS"
    "--packVersion"; $Version
    "--packDir";     $publishDir
    "--mainExe";     "POS.Client.exe"
    "--outputDir";   $releaseDir
    "--channel";     $Channel
    "--packTitle";   "Perfect Wholesaler POS"
    "--packAuthors"; "Perfect Wholesaler"
)
if (Test-Path $icon) { $packArgs += @("--icon", $icon) }
& vpk @packArgs
if ($LASTEXITCODE -ne 0) { Write-Host "  PACK FAILED" -ForegroundColor Red; exit 1 }

Write-Host "`n  Release packed." -ForegroundColor Green
Write-Host "  Artifacts : $releaseDir"
Write-Host "  Feed file : releases.$Channel.json"
Write-Host "`n  Publish by copying the folder CONTENTS to the server's ./updates dir." -ForegroundColor Yellow
Write-Host "  (CI does this automatically when you push a v$Version tag.)`n" -ForegroundColor Yellow
