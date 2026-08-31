<#
.SYNOPSIS
    Authenticode-sign Perfect Wholesaler POS build artifacts.

.DESCRIPTION
    SHA-256 signs + RFC-3161 timestamps every requested file. Accepts either a
    .pfx (path + password) or the SHA-1 thumbprint of a cert already imported
    into Cert:\CurrentUser\My.

    A directory in -Path is expanded to the files under it matching -Include.
    Returns nothing; throws on signing failure.

    Used by installer\pack_update.ps1, installer\build_release.ps1 and the
    Desktop Release workflow. For Velopack (Setup.exe + stub + Update.exe) the
    pack scripts additionally pass `vpk pack --signParams` so vpk signs the
    artifacts it generates itself.

.EXAMPLE
    .\Sign-Artifacts.ps1 -Path ..\publish -CertPath .\pw-codesign.pfx -CertPassword $env:PW_SIGN_PWD

.EXAMPLE
    .\Sign-Artifacts.ps1 -Path Setup.exe -Thumbprint 1A2B3C...
#>
[CmdletBinding(DefaultParameterSetName = 'Pfx')]
param(
    [Parameter(Mandatory)] [string[]]$Path,

    [Parameter(ParameterSetName = 'Pfx', Mandatory)] [string]$CertPath,
    [Parameter(ParameterSetName = 'Pfx')]            [string]$CertPassword,

    [Parameter(ParameterSetName = 'Thumbprint', Mandatory)] [string]$Thumbprint,

    [string[]]$Include = @('*.exe', '*.dll', '*.msi'),

    # Skip files that already carry a valid signature from our cert.
    [switch]$SkipAlreadySigned
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Sign-Common.ps1')

# ?? Resolve the target file list ????????????????????????????????????????????
$targets = [System.Collections.Generic.List[string]]::new()
foreach ($p in $Path) {
    if (Test-Path $p -PathType Container) {
        Get-ChildItem $p -Recurse -File -Include $Include |
            ForEach-Object { $targets.Add($_.FullName) }
    } elseif (Test-Path $p -PathType Leaf) {
        $targets.Add((Resolve-Path $p).Path)
    } else {
        throw "Path not found: $p"
    }
}
if ($targets.Count -eq 0) {
    Write-Warning "Sign-Artifacts: nothing to sign under $($Path -join ', ')"
    return
}

# ?? Resolve the signing identity ????????????????????????????????????????????
$ownThumb   = $null
$importedTemp = $false
try {
    if ($PSCmdlet.ParameterSetName -eq 'Pfx') {
        $ownThumb = Import-PfxToUserStore -PfxPath $CertPath -PfxPassword $CertPassword
        $importedTemp = $true
    } else {
        $ownThumb = $Thumbprint
        if (-not (Test-Path "Cert:\CurrentUser\My\$ownThumb") -and
            -not (Test-Path "Cert:\LocalMachine\My\$ownThumb")) {
            throw "No certificate with thumbprint $ownThumb in CurrentUser\My or LocalMachine\My."
        }
    }

    $signtool = Resolve-SignTool
    Write-Host "  signtool : $signtool" -ForegroundColor DarkGray
    Write-Host "  cert     : $ownThumb" -ForegroundColor DarkGray

    if ($SkipAlreadySigned) {
        $filtered = $targets | Where-Object {
            $sig = Get-AuthenticodeSignature $_
            -not ($sig.SignerCertificate -and $sig.SignerCertificate.Thumbprint -eq $ownThumb)
        }
        $targets = [System.Collections.Generic.List[string]]::new()
        $filtered | ForEach-Object { $targets.Add($_) }
        if ($targets.Count -eq 0) { Write-Host "  All targets already signed." -ForegroundColor Green; return }
    }

    # ?? Sign (timestamp servers tried in order) ?????????????????????????????
    $signed = $false
    foreach ($tsUrl in $script:PwSignTimestampUrls) {
        $stArgs = @(
            'sign', '/v',
            '/fd', 'sha256',
            '/sha1', $ownThumb,
            '/tr', $tsUrl, '/td', 'sha256',
            '/d', 'Perfect Wholesaler POS'
        ) + [string[]]$targets

        & $signtool @stArgs
        if ($LASTEXITCODE -eq 0) { $signed = $true; break }
        Write-Warning "signtool failed against timestamp $tsUrl (exit $LASTEXITCODE) - trying next."
    }
    if (-not $signed) { throw "signtool failed against every timestamp authority." }

    # ?? Report (chain will read as untrusted on build boxes without the .cer) ?
    foreach ($f in $targets) {
        $sig = Get-AuthenticodeSignature $f
        $col = if ($sig.Status -eq 'Valid') { 'Green' } else { 'Yellow' }
        Write-Host ("  {0,-10} {1}" -f $sig.Status, (Split-Path $f -Leaf)) -ForegroundColor $col
    }
    Write-Host "  Signed $($targets.Count) file(s)." -ForegroundColor Green
}
finally {
    if ($importedTemp -and $ownThumb) { Remove-UserStoreCert -Thumbprint $ownThumb }
}
