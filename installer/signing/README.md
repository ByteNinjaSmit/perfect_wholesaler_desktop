# Code Signing — Perfect Wholesaler POS

The WPF POS ships with a **self-signed** Authenticode certificate. This is the
free option chosen for a controlled fleet of store PCs the business owns.

## What self-signing fixes and does not fix

| Symptom | Self-signed result |
|---|---|
| UAC / installer: **"Unknown publisher"** | Fixed — shows `Twistark Technologies` **once the `.cer` is trusted on the PC** |
| `Get-AuthenticodeSignature` → `NotSigned` | Fixed — becomes `Valid` on trusted PCs |
| AppLocker / Smart App Control publisher rules | Works — cert is in `TrustedPublisher` |
| **"Windows protected your PC" — SmartScreen prevented an unrecognized app** | **NOT fixed by signing alone.** SmartScreen reputation is granted by Microsoft to a cert over many clean downloads; a self-signed cert can never earn it. Use one of the SmartScreen options below. |

### SmartScreen options (pick per fleet)

SmartScreen only fires on files carrying the **Mark-of-the-Web** (downloaded via
browser, email, chat). Any one of these removes the prompt:

1. **Distribute without MOTW** — copy `…-Setup.exe` to store PCs over a mapped
   network share, USB, or an MDM push. Files copied via SMB/USB have no MOTW,
   so SmartScreen never inspects them.
2. **Unblock on the PC** — after downloading:
   `Unblock-File .\PerfectWholesalerPOS-*-Setup.exe` (or Right-click ▸ Properties
   ▸ ✅ Unblock). The bundled `INSTALL.bat` path already tells users to do this.
3. **Group Policy (domain fleet)** — Computer Config ▸ Administrative Templates ▸
   Windows Components ▸ File Explorer ▸ *Configure Windows Defender SmartScreen*
   → **Disabled**, or set to "Warn" without "block".
4. **Per user, one time** — on the prompt click **More info → Run anyway**.

If SmartScreen must stay fully on for downloaded files, the only real fix is a
CA-issued OV/EV certificate or Azure Trusted Signing (see `../../AUTO_UPDATE.md`
history) — not in scope here.

---

## One-time setup

### 1. Create the certificate (on one secure machine)

```powershell
cd perfect_wholesaler_desktop\installer\signing
.\New-CodeSigningCert.ps1            # prompts for a PFX password (12+ chars)
```

Outputs (all in this folder unless `-OutDir`):

| File | Purpose | Committed? |
|---|---|---|
| `pw-codesign.pfx` | private key — **signing only** | ❌ `.gitignore` |
| `pw-codesign.pfx.b64.txt` | base64 of the PFX for the CI secret | ❌ `.gitignore` |
| `pw-codesign.cer` | public cert — trust + GPO | ✅ committed |

### 2. Store the secrets

- Put `pw-codesign.pfx` + its password in the team password vault.
- GitHub ▸ **Settings ▸ Secrets and variables ▸ Actions**:

  | Kind | Name | Value |
  |---|---|---|
  | Secret | `WINDOWS_CODESIGN_PFX_BASE64` | contents of `pw-codesign.pfx.b64.txt` |
  | Secret | `WINDOWS_CODESIGN_PFX_PASSWORD` | the PFX password |

  With both set, the **Desktop Release** workflow signs every build. With them
  unset it still builds — just unsigned.

### 3. Delete the loose private key

Once 1–2 are done, delete `pw-codesign.pfx` and `pw-codesign.pfx.b64.txt` from
the working tree. Keep only the vault copy.

### 4. Trust the cert on every store PC

Per machine (Administrator):

```powershell
.\Install-CodeSigningCert.ps1                 # uses pw-codesign.cer beside it
.\Install-CodeSigningCert.ps1 -CerPath \\fileserver\deploy\pw-codesign.cer
```

Domain fleet: deploy `pw-codesign.cer` to **Trusted Root Certification
Authorities** *and* **Trusted Publishers** via Group Policy instead.

The installer (`Install-PerfectWholesalerPOS.ps1`) and the Velopack `Setup.exe`
bootstrap also auto-import a co-located `pw-codesign.cer` when run as admin, so
shipping the `.cer` next to the installer covers most cases.

---

## Signing locally

```powershell
# Velopack auto-update build
cd perfect_wholesaler_desktop\installer
.\pack_update.ps1 -Version 2.4.1 `
    -SignCertPath .\signing\pw-codesign.pfx -SignCertPassword '<pwd>'

# Legacy MSI / ZIP build
.\build_release.ps1 -Version 2.4.1 -Package `
    -SignCertPath .\signing\pw-codesign.pfx -SignCertPassword '<pwd>'
```

Or set once for the session and drop the params:

```powershell
$env:PW_SIGN_PFX          = "$PWD\signing\pw-codesign.pfx"
$env:PW_SIGN_PFX_PASSWORD = '<pwd>'
```

Ad-hoc signing of arbitrary files:

```powershell
.\signing\Sign-Artifacts.ps1 -Path .\publish -CertPath .\signing\pw-codesign.pfx -CertPassword '<pwd>'
```

---

## Rotating the certificate

1. Move the old `pw-codesign.pfx` aside, run `New-CodeSigningCert.ps1` again.
2. Replace the two GitHub secrets.
3. Commit the new `pw-codesign.cer`.
4. Re-run `Install-CodeSigningCert.ps1` / re-push the GPO on every store PC
   (it is idempotent and adds the new cert alongside the old).
5. Old signed builds stay valid — their signatures are timestamped.

Requires: **Windows 10/11 SDK** ("Windows SDK Signing Tools for Desktop Apps")
for `signtool.exe`. The GitHub `windows-latest` runner already has it.
