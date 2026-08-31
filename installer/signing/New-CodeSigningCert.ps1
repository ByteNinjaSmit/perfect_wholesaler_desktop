<#
.SYNOPSIS
    One-time: create the self-signed Authenticode code-signing certificate for
    Perfect Wholesaler POS and export it for signing + fleet distribution.

.DESCRIPTION
    Produces three files in -OutDir (default: this folder):

      pw-codesign.pfx          private key + cert. SIGNING ONLY. Never commit.
                               Store in the team password vault + GitHub secret.
      pw-codesign.cer          public cert. Ship to every store PC and import
                               with Install-CodeSigningCert.ps1.
      pw-codesign.pfx.b64.txt  base64 of the PFX, for the GitHub Actions secret
                               WINDOWS_CODESIGN_PFX_BASE64. Never commit.

    Self-signed limits (documented in signing\README.md):
      - Removes the UAC "Unknown publisher" text once the .cer is trusted.
      - Does NOT satisfy Microsoft SmartScreen reputation - see README.

.PARAMETER Password
    PFX password. Prompted securely if omitted.

.EXAMPLE
    .\New-CodeSigningCert.ps1
    .\New-CodeSigningCert.ps1 -YearsValid 6 -OutDir C:\secure\pw-signing
#>
[CmdletBinding()]
param(
    [int]$YearsValid = 5,
    [string]$OutDir  = $PSScriptRoot,
    [securestring]$Password
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Sign-Common.ps1')

if (-not $Password) {
    $Password = Read-Host -AsSecureString "Set a password for pw-codesign.pfx"
    $confirm  = Read-Host -AsSecureString "Confirm password"
    $p1 = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($Password))
    $p2 = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($confirm))
    if ($p1 -ne $p2) { throw "Passwords do not match." }
    if ($p1.Length -lt 12) { throw "Use at least 12 characters." }
}

New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
$pfxPath = Join-Path $OutDir 'pw-codesign.pfx'
$cerPath = Join-Path $OutDir 'pw-codesign.cer'
$b64Path = Join-Path $OutDir 'pw-codesign.pfx.b64.txt'

if (Test-Path $pfxPath) {
    throw "pw-codesign.pfx already exists in $OutDir. Refusing to overwrite an existing signing key. " +
          "Move it aside first if you truly intend to rotate the certificate."
}

Write-Host "`n  Creating self-signed code-signing certificate..." -ForegroundColor Cyan
Write-Host "  Subject : $script:PwSignSubject"
Write-Host "  Valid   : $YearsValid year(s)`n"

$cert = New-SelfSignedCertificate `
    -Type CodeSigningCert `
    -Subject $script:PwSignSubject `
    -FriendlyName 'Perfect Wholesaler POS Code Signing' `
    -KeyAlgorithm RSA -KeyLength 3072 `
    -HashAlgorithm SHA256 `
    -KeyUsage DigitalSignature `
    -KeyExportPolicy Exportable `
    -CertStoreLocation Cert:\CurrentUser\My `
    -NotAfter (Get-Date).AddYears($YearsValid) `
    -TextExtension @('2.5.29.19={text}CA=false')   # explicit end-entity, not a CA

Export-PfxCertificate -Cert $cert -FilePath $pfxPath -Password $Password        | Out-Null
Export-Certificate    -Cert $cert -FilePath $cerPath -Type CERT                  | Out-Null
[IO.File]::WriteAllText($b64Path, [Convert]::ToBase64String([IO.File]::ReadAllBytes($pfxPath)))

# Keep the private key out of the personal store; signing scripts re-import on demand.
Remove-Item "Cert:\CurrentUser\My\$($cert.Thumbprint)" -Force -ErrorAction SilentlyContinue

Write-Host "  Done." -ForegroundColor Green
Write-Host "  Thumbprint : $($cert.Thumbprint)"
Write-Host "  PFX        : $pfxPath"
Write-Host "  CER        : $cerPath"
Write-Host "  Base64     : $b64Path"
Write-Host ""
Write-Host "  NEXT STEPS" -ForegroundColor Yellow
Write-Host "   1. Store pw-codesign.pfx + its password in the team password vault."
Write-Host "   2. GitHub > Settings > Secrets and variables > Actions:"
Write-Host "        WINDOWS_CODESIGN_PFX_BASE64   = contents of pw-codesign.pfx.b64.txt"
Write-Host "        WINDOWS_CODESIGN_PFX_PASSWORD = the PFX password"
Write-Host "   3. Ship pw-codesign.cer to every store PC; run Install-CodeSigningCert.ps1 there."
Write-Host "   4. DELETE pw-codesign.pfx and pw-codesign.pfx.b64.txt from this machine"
Write-Host "      once 1-2 are done. Both are .gitignored but must never be committed."
Write-Host ""
