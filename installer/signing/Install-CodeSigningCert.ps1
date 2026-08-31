#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Trust the Perfect Wholesaler POS code-signing certificate on this PC.

.DESCRIPTION
    Imports pw-codesign.cer (public key only) into the LocalMachine trust stores
    so Windows accepts Authenticode signatures from Twistark Technologies:

      Cert:\LocalMachine\Root              -> chain trust (removes "Unknown publisher")
      Cert:\LocalMachine\TrustedPublisher  -> silent AppLocker / SmartAppControl allow

    Run once per store machine. Idempotent - safe to re-run (e.g. after cert
    rotation with a new .cer). For a domain fleet, deploy the .cer via Group
    Policy (Computer Config > Policies > Windows Settings > Security Settings >
    Public Key Policies) instead of running this by hand.

    NOTE: This does NOT stop Microsoft Defender SmartScreen on files downloaded
    from a browser/email (Mark-of-the-Web). See signing\README.md for the
    SmartScreen options (distribute without MOTW / Unblock-File / GPO).

.EXAMPLE
    .\Install-CodeSigningCert.ps1
    .\Install-CodeSigningCert.ps1 -CerPath \\fileserver\deploy\pw-codesign.cer
#>
[CmdletBinding()]
param(
    [string]$CerPath = (Join-Path $PSScriptRoot 'pw-codesign.cer')
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $CerPath)) {
    throw "Certificate not found: $CerPath"
}

$cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2 $CerPath
Write-Host "`n  Trusting code-signing certificate" -ForegroundColor Cyan
Write-Host "  Subject    : $($cert.Subject)"
Write-Host "  Thumbprint : $($cert.Thumbprint)"
Write-Host "  Expires    : $($cert.NotAfter.ToString('yyyy-MM-dd'))`n"

foreach ($store in 'Root', 'TrustedPublisher') {
    $already = Get-ChildItem "Cert:\LocalMachine\$store" -ErrorAction SilentlyContinue |
        Where-Object Thumbprint -eq $cert.Thumbprint
    if ($already) {
        Write-Host "  [$store] already trusted." -ForegroundColor DarkGray
        continue
    }
    Import-Certificate -FilePath $CerPath -CertStoreLocation "Cert:\LocalMachine\$store" | Out-Null
    Write-Host "  [$store] imported." -ForegroundColor Green
}

Write-Host "`n  Certificate trusted. Signed Perfect Wholesaler POS installers will no" -ForegroundColor Green
Write-Host "  longer show 'Unknown publisher'.`n" -ForegroundColor Green
