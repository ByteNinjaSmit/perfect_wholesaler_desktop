# Perfect Wholesaler POS — Installation Guide
**Version 2.2.0 · Production Release**

---

## 1. System Requirements

| Item | Requirement |
|------|-------------|
| Operating System | Windows 10 (1809+) or Windows 11, 64-bit |
| CPU | Dual-core 2.0 GHz or better |
| RAM | 4 GB minimum, 8 GB recommended |
| Disk Space | 400 MB free |
| .NET Runtime | **Not required** — the application is self-contained |
| Network | Stable internet connection to `billing.perfectwholesaler.in` (HTTPS / port 443) |
| Printer | Thermal 80 mm, A5 or A4 Windows printer (optional) |
| Rights | Local Administrator rights are required to install |

---

## 2. Package Contents

```
PerfectWholesalerPOS-v2.2.0-Setup.zip
├── POS.Client.exe                      Application (self-contained, single file)
├── appsettings.json                    Production configuration (API URL baked in)
├── appsettings.Production.json         Reference production configuration
├── INSTALL.bat                         One-click installer launcher
├── UNINSTALL.bat                       One-click uninstaller launcher
├── Install-PerfectWholesalerPOS.ps1    Installer script
├── Uninstall-PerfectWholesalerPOS.ps1  Uninstaller script
├── README.txt                          Quick-start card
├── VERSION.json                        Build metadata (version, API URL, build date)
├── SHA256SUMS.txt                      File integrity checksums
└── Docs\                               Full documentation set (this folder)
```

---

## 3. Installation — Recommended (MSI)

1. Copy `PerfectWholesalerPOS-v2.2.0.msi` to the client machine.
2. Double-click the MSI.
3. Accept the licence, choose the install folder (default `C:\Program Files\Perfect Wholesaler POS`), click **Install**.
4. Approve the Windows UAC prompt.
5. Launch from the **Desktop shortcut** or **Start Menu → Perfect Wholesaler → Perfect Wholesaler POS**.

The MSI registers the product in *Control Panel → Programs and Features*, so upgrades and removal are handled by Windows.

---

## 4. Installation — ZIP package

1. Copy `PerfectWholesalerPOS-v2.2.0-Setup.zip` to the client machine.
2. Right-click the ZIP → **Properties** → tick **Unblock** (if shown) → **OK**.
3. Extract the ZIP to a temporary folder, for example `C:\Temp\PWPOS`.
4. Right-click `INSTALL.bat` → **Run as administrator**.
5. Confirm the install path when prompted (press `Y` + Enter).
6. Wait for `Installation completed successfully`, then close the window.

### Silent / scripted install

```powershell
powershell -ExecutionPolicy Bypass -File .\Install-PerfectWholesalerPOS.ps1 -Silent
```

### Custom install path or API URL

```powershell
powershell -ExecutionPolicy Bypass -File .\Install-PerfectWholesalerPOS.ps1 `
    -InstallDir "D:\PerfectWholesalerPOS" `
    -ApiUrl     "https://billing.perfectwholesaler.in/api/v1" `
    -Silent
```

---

## 5. What the Installer Does

- Stops any running `POS.Client` process.
- Copies the application to the install folder.
- Writes `appsettings.json` with the production API URL.
- Creates a **Desktop shortcut** and a **Start Menu** folder.
- Registers the product under *Control Panel → Programs and Features*.
- Adds a Windows Firewall outbound rule for the application.
- Creates the data folders:
  - `C:\ProgramData\PerfectWholesalerPOS\Logs`
  - `C:\ProgramData\PerfectWholesalerPOS\Backup`
  - `C:\ProgramData\PerfectWholesalerPOS\Reports`
- Writes an install log to `%TEMP%\PW_POS_Install.log`.

---

## 6. Verifying the Installation

1. Launch **Perfect Wholesaler POS**.
2. The login window must show the company logo and version `2.2.0`.
3. Log in with the credentials supplied by your administrator.
4. Check the **connectivity indicator** in the top-right of the main window — it must read **Online** with a latency figure in milliseconds.
5. Open **Dashboard** — today's figures must load without an error banner.

Server-side sanity check from any machine on the network:

```powershell
Invoke-RestMethod https://billing.perfectwholesaler.in/health
```

Expected response:

```json
{ "success": true, "message": "Perfect Wholesaler Server is running", "version": "1.0.0" }
```

---

## 7. Upgrading From an Earlier Version

**MSI:** run the new MSI. It performs a major upgrade — the old version is removed automatically. No data is lost; all business data lives on the server.

**ZIP:** run `INSTALL.bat` as administrator over the existing installation. The installer stops the running app and overwrites the program files.

> After any upgrade, confirm `appsettings.json` in the install folder points to
> `https://billing.perfectwholesaler.in/api/v1`.

---

## 8. Uninstalling

- *Control Panel → Programs and Features → Perfect Wholesaler POS → Uninstall*, **or**
- right-click `UNINSTALL.bat` → **Run as administrator**.

The uninstaller removes the program files, shortcuts, firewall rule and registry entry. Data folders under `C:\ProgramData\PerfectWholesalerPOS` are retained.

---

## 9. Integrity Verification

Verify the downloaded package before deploying it:

```powershell
Get-FileHash .\POS.Client.exe -Algorithm SHA256
```

Compare the result with the matching line in `SHA256SUMS.txt`.
