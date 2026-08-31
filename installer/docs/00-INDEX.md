# Perfect Wholesaler POS — Documentation Index
**Version 2.3.0 · Production build · API `https://billing.perfectwholesaler.in/api/v1`**

| # | Document | Read it for |
|---|----------|-------------|
| 01 | [Installation Guide](01-INSTALLATION-GUIDE.md) | System requirements, MSI and ZIP install, silent install, upgrade, uninstall, integrity check |
| 02 | [User Guide](02-USER-GUIDE.md) | Every screen: sales, purchase, returns, franchise, stock, parties, cash, expenses, staff, reports, settings |
| 03 | [Keyboard Shortcuts](03-KEYBOARD-SHORTCUTS.md) | Function keys and billing shortcuts per screen |
| 04 | [Configuration Reference](04-CONFIGURATION.md) | `appsettings.json` keys, endpoint, headers, data folders, network and printer requirements |
| 05 | [Roles and Permissions](05-ROLES-AND-PERMISSIONS.md) | RBAC modules, actions, store scope, built-in role presets, user setup |
| 06 | [Troubleshooting](06-TROUBLESHOOTING.md) | Startup, login, connectivity, billing, printing, reports, upgrade problems |
| 07 | [Release Notes](07-RELEASE-NOTES.md) | What changed in 2.3.0 and in earlier versions |
| 08 | [Automatic Updates](08-AUTO-UPDATE.md) | How the app updates itself, checking manually, requirements |

---

## Quick Facts

| Item | Value |
|------|-------|
| Product | Perfect Wholesaler POS — Billing and Inventory Management |
| Version | 2.3.0 |
| Platform | Windows 10 / 11, 64-bit |
| Runtime | Self-contained — .NET installation not required |
| API base URL | `https://billing.perfectwholesaler.in/api/v1` |
| Health check | `https://billing.perfectwholesaler.in/health` |
| Default install path | `C:\Program Files\Perfect Wholesaler POS` |
| Data folders | `C:\ProgramData\PerfectWholesalerPOS\{Logs,Backup,Reports}` |

---

## Fastest Path to a Working Install

1. Run the MSI, or extract the ZIP and run `INSTALL.bat` as administrator.
2. Launch the app from the desktop shortcut.
3. Confirm the top-right indicator reads **Online**.
4. Log in with the credentials from your administrator.
5. Open **Dashboard** and confirm figures load.

Anything unexpected: go to [Troubleshooting](06-TROUBLESHOOTING.md).
