<#
.SYNOPSIS
    Shared helpers for the Perfect Wholesaler POS code-signing scripts.

.DESCRIPTION
    Dot-sourced by New-CodeSigningCert.ps1, Sign-Artifacts.ps1, pack_update.ps1
    and build_release.ps1. Contains no side effects on load.
#>

# Certificate identity - the software publisher shown in the UAC prompt.
# Twistark Technologies is the vendor; "Perfect Wholesaler POS" is the product.
$script:PwSignSubjectCn = 'Twistark Technologies'
$script:PwSignSubject   = 'CN=Twistark Technologies, O=Twistark Technologies, C=IN'

# RFC-3161 timestamp authorities, tried in order. A timestamp lets signatures
# stay valid after the signing certificate itself expires.
$script:PwSignTimestampUrls = @(
    'http://timestamp.digicert.com',
    'http://timestamp.sectigo.com',
    'http://time.certum.pl'
)

function Resolve-SignTool {
    <#
      Locates signtool.exe: PATH first, then the newest x64 build shipped with
      any installed Windows 10/11 SDK. Throws if none is present.
    #>
    [CmdletBinding()]
    param()

    $onPath = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if ($onPath) { return $onPath.Source }

    $roots = @(
        "${env:ProgramFiles(x86)}\Windows Kits\10\bin",
        "${env:ProgramFiles}\Windows Kits\10\bin"
    ) | Where-Object { $_ -and (Test-Path $_) }

    $hit = Get-ChildItem -Path $roots -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\' } |
        Sort-Object {
            $v = $_.Directory.Parent.Name
            if ($v -as [version]) { [version]$v } else { [version]'0.0' }
        } -Descending |
        Select-Object -First 1

    if (-not $hit) {
        throw "signtool.exe not found. Install the Windows 10/11 SDK " +
              "(component 'Windows SDK Signing Tools for Desktop Apps')."
    }
    return $hit.FullName
}

function Import-PfxToUserStore {
    <#
      Imports a PFX into Cert:\CurrentUser\My and returns its SHA-1 thumbprint.
      Signing by thumbprint (/sha1) keeps the PFX password off the signtool
      command line and out of process listings / CI logs.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [string]$PfxPath,
        [string]$PfxPassword
    )

    if (-not (Test-Path $PfxPath)) { throw "PFX not found: $PfxPath" }

    $securePwd = if ($PfxPassword) {
        ConvertTo-SecureString $PfxPassword -AsPlainText -Force
    } else {
        (New-Object System.Security.SecureString)
    }

    $imported = Import-PfxCertificate -FilePath $PfxPath `
        -CertStoreLocation Cert:\CurrentUser\My `
        -Password $securePwd -Exportable:$false

    return $imported.Thumbprint
}

function Remove-UserStoreCert {
    [CmdletBinding()]
    param([Parameter(Mandatory)] [string]$Thumbprint)

    $path = "Cert:\CurrentUser\My\$Thumbprint"
    if (Test-Path $path) { Remove-Item $path -Force -ErrorAction SilentlyContinue }
}

function Get-SignParams {
    <#
      Builds the argument string passed to `signtool sign` (and to Velopack's
      `vpk pack --signParams`). File paths are appended by the caller / vpk.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [string]$Thumbprint,
        [string]$TimestampUrl = $script:PwSignTimestampUrls[0]
    )
    return "/fd sha256 /sha1 $Thumbprint /tr $TimestampUrl /td sha256"
}
