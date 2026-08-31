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
    [switch]$SkipFeedDownload,

    # Code signing (optional). Falls back to env vars so CI / a warmed shell can
    # omit them. See installer\signing\README.md.
    [string]$SignCertPath     = $env:PW_SIGN_PFX,
    [string]$SignCertPassword = $env:PW_SIGN_PFX_PASSWORD,
    [string]$SignThumbprint   = $env:PW_SIGN_THUMBPRINT
)

$ErrorActionPreference = "Stop"
$root       = Split-Path $PSScriptRoot
$projectDir = Join-Path $root "POS.Client"
$publishDir = Join-Path $PSScriptRoot "publish-velopack"
$releaseDir = Join-Path $PSScriptRoot "Releases"
$icon       = Join-Path $projectDir "Resources\Icons\app.ico"
$signCommon = Join-Path $PSScriptRoot "signing\Sign-Common.ps1"

function Step { param([string]$Msg) Write-Host "`n  >> $Msg" -ForegroundColor Cyan }

Write-Host "`n  Perfect Wholesaler POS - Velopack Release v$Version ($Channel)" -ForegroundColor DarkBlue
Write-Host "  Feed: $FeedUrl`n" -ForegroundColor DarkBlue

# vpk present?
if (-not (Get-Command vpk -ErrorAction SilentlyContinue)) {
    Write-Host "  vpk (Velopack CLI) not found. Install it with:" -ForegroundColor Red
    Write-Host "    dotnet tool install --global vpk" -ForegroundColor Yellow
    exit 1
}

# Resolve code-signing identity (thumbprint in CurrentUser\My) so vpk can sign
# Setup.exe, the update stub and the packaged app in one pass.
$signParams   = $null
$signTempCert = $null
if ($SignThumbprint -or ($SignCertPath -and (Test-Path $SignCertPath))) {
    . $signCommon
    if ($SignThumbprint) {
        $thumb = $SignThumbprint
    } else {
        Step "Importing signing certificate..."
        $thumb = Import-PfxToUserStore -PfxPath $SignCertPath -PfxPassword $SignCertPassword
        $signTempCert = $thumb
    }
    # vpk shells out to signtool.exe by name - make sure it is on PATH.
    $signToolDir = Split-Path (Resolve-SignTool)
    if ($env:PATH -notlike "*$signToolDir*") { $env:PATH = "$signToolDir;$env:PATH" }
    $signParams = Get-SignParams -Thumbprint $thumb
    Write-Host "  Signing enabled (cert $thumb)" -ForegroundColor Green
} else {
    Write-Host "  Signing DISABLED - no -SignCertPath / PW_SIGN_* set. Build will be unsigned." -ForegroundColor Yellow
}

try {

# Clean publish dir (NOT Releases - that holds prior versions for delta patches)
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
if ($LASTEXITCODE -ne 0) { throw "BUILD FAILED" }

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
if ($signParams)     { $packArgs += @("--signParams", $signParams) }
& vpk @packArgs
if ($LASTEXITCODE -ne 0) { throw "PACK FAILED" }

Write-Host "`n  Release packed." -ForegroundColor Green
Write-Host "  Artifacts : $releaseDir"
Write-Host "  Feed file : releases.$Channel.json"
if ($signParams) { Write-Host "  Signed    : yes" -ForegroundColor Green }
else             { Write-Host "  Signed    : NO (unsigned build)" -ForegroundColor Yellow }
Write-Host "`n  Publish by copying the folder CONTENTS to the server's ./updates dir." -ForegroundColor Yellow
Write-Host "  (CI does this automatically when you push a v$Version tag.)`n" -ForegroundColor Yellow

}
finally {
    if ($signTempCert) {
        . $signCommon
        Remove-UserStoreCert -Thumbprint $signTempCert
    }
}
