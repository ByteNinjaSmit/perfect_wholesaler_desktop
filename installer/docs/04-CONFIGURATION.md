# Perfect Wholesaler POS — Configuration Reference
**Version 2.2.0**

---

## 1. Configuration File

The application reads `appsettings.json` from its install folder:

```
C:\Program Files\Perfect Wholesaler POS\appsettings.json
```

Production build contents:

```json
{
  "ApiSettings": {
    "BaseUrl": "https://billing.perfectwholesaler.in/api/v1",
    "Timeout": 30
  },
  "AppSettings": {
    "AppName": "Perfect Wholesaler POS",
    "Version": "2.2.0",
    "FirmName": "Perfect Wholesaler",
    "DefaultPrinter": "Thermal",
    "Environment": "Production"
  }
}
```

| Key | Meaning |
|-----|---------|
| `ApiSettings.BaseUrl` | Root URL of the billing API, including the `/api/v1` prefix. No trailing slash. |
| `ApiSettings.Timeout` | HTTP timeout in seconds. Raise to 60 on slow links. |
| `AppSettings.AppName` | Window and shortcut title. |
| `AppSettings.Version` | Version shown on the login window. |
| `AppSettings.FirmName` | Firm name used on printed documents when the server has no business profile. |
| `AppSettings.DefaultPrinter` | Fallback print template when no per-module template is set. |
| `AppSettings.Environment` | `Production` on release builds. |

Editing the file requires Administrator rights because it lives under `Program Files`. **Restart the application after any change** — configuration is read once at startup.

---

## 2. Production Endpoint

| Item | Value |
|------|-------|
| API base URL | `https://billing.perfectwholesaler.in/api/v1` |
| Health check | `https://billing.perfectwholesaler.in/health` |
| Protocol | HTTPS, TCP 443 |
| Auth | JWT Bearer, access + refresh token |

Quick reachability test from the client machine:

```powershell
Invoke-RestMethod https://billing.perfectwholesaler.in/health
```

---

## 3. Pointing the App at a Different Server

Reinstall with the URL you need:

```powershell
powershell -ExecutionPolicy Bypass -File .\Install-PerfectWholesalerPOS.ps1 `
    -ApiUrl "https://staging.example.com/api/v1" -Silent
```

Or edit `appsettings.json` in the install folder (as Administrator) and restart the application.

---

## 4. Request Headers Sent by the Client

| Header | Purpose |
|--------|---------|
| `Authorization: Bearer <token>` | Attached automatically to every authenticated call; refreshed on `401`. |
| `X-Financial-Year-Id` | Active financial year, applied to report queries. |
| `Content-Type: application/json` | All write calls. |

The desktop client is not a browser and sends no `Origin` header, so the server CORS configuration does not affect it.

---

## 5. Data Folders on the Client Machine

| Path | Contents |
|------|----------|
| `C:\ProgramData\PerfectWholesalerPOS\Logs` | Application logs |
| `C:\ProgramData\PerfectWholesalerPOS\Backup` | Local exports and backups |
| `C:\ProgramData\PerfectWholesalerPOS\Reports` | Report exports |
| `%TEMP%\PW_POS_Install.log` | Installer log |

All business data is stored on the server. The client keeps no local database, so a machine can be rebuilt and reinstalled without data loss.

---

## 6. Network Requirements

| Requirement | Detail |
|-------------|--------|
| Outbound HTTPS to `billing.perfectwholesaler.in` | TCP 443 |
| DNS | Must resolve `billing.perfectwholesaler.in` |
| Proxy | If a corporate proxy is in use, it must allow the host and must not break TLS for the application |
| Firewall | The installer adds an outbound allow rule for `POS.Client.exe` |

---

## 7. Printers

- Install and set the default printer in Windows before first use.
- Thermal 80 mm printers must be installed with an 80 mm paper size in the driver.
- The template used per document type is configured in **Settings → Business Settings**.

---

## 8. Version and Integrity Metadata

The package ships two files that identify the build:

- `VERSION.json` — version, API URL and build timestamp.
- `SHA256SUMS.txt` — SHA-256 of every shipped file.

Verify a file:

```powershell
Get-FileHash "C:\Program Files\Perfect Wholesaler POS\POS.Client.exe" -Algorithm SHA256
```
