# Perfect Wholesaler POS — Release Notes

---

## v2.4.0 — 2026-08-31 (Production)

### Added
- **Automatic updates.** The app now checks for a new version on startup and via the new **Help ▸ Check for Update** menu. When an update is found it shows the version and change notes; **Install & Restart** downloads and applies it and reopens the app on the new version — no Administrator prompt, no manual installer.
- **Help menu** in the top navigation bar: *Check for Update* and *About*.
- **About** panel — product, version, edition, build date, server, support contact.
- Running version is shown in the bottom status bar.

### Changed
- The installed app updates itself per-user via the new update engine (Velopack). Delivery moves from the WiX MSI to a generated `Setup.exe` + an update feed served at `https://billing.perfectwholesaler.in/updates`.
- `appsettings.json` gains an `UpdateSettings` section (`FeedUrl`, `Channel`, `CheckOnStartup`).
- Assembly, file and product version raised to **2.4.0**.

### Notes
- Auto-update works only in the installed build — a portable copy or dev run reports "updates only available in the installed version".
- Needs the server release that serves `/updates/` behind the billing edge.
- Engineering / release-pipeline detail: see `AUTO_UPDATE.md` in the repository root.

### Upgrade
Machines on v2.3.0 or earlier (MSI in `C:\Program Files`): uninstall the old build once, then run `PerfectWholesalerPOS-stable-Setup.exe`. Every version after that installs itself.

---

## v2.3.0 — 2026-08-20 (Production)

### Added
- **Super admin password reset.** Settings → Users now has a **🔑 Password** action on every user row, visible only to super admins. It opens a dialog with password generation, a show/copy control and a live rule checklist, and resets the chosen user's password after confirmation.
- Resetting a password revokes every active session of that user, so the old credential stops working immediately and they must log in again on all devices.

### Notes
- Requires the matching server release (`POST /users/:id/reset-password`). The endpoint is restricted to the super admin role on top of the `users:update` grant, and refuses a self-reset — a super admin changes their own password through Change Password, which requires the current one.

---

## v2.2.0 — 2026-08-20 (Production)

**Production endpoint release.** The application now ships pointed at the live billing API on the production domain, with a complete documentation set inside the package.

### Changed
- Production API endpoint moved to **`https://billing.perfectwholesaler.in/api/v1`** (previously `https://api.billing.twistark.cloud/api/v1`). This is baked into `appsettings.json` at build time and written again by the installer.
- Installer default API URL updated to the production endpoint, so a plain `INSTALL.bat` run needs no arguments.
- Assembly, file and product version raised to **2.2.0**.

### Added
- Full documentation set shipped inside the package under `Docs\`: installation guide, user guide, keyboard shortcuts, configuration reference, roles and permissions, troubleshooting, release notes.
- `VERSION.json` build metadata (version, API URL, build timestamp, runtime).
- `SHA256SUMS.txt` checksums for every shipped file.
- Licence copy shipped with the package.

### Notes
- Application functionality is unchanged from v2.1.0; this release re-targets the production API and ships the documentation package.
- Self-contained build — the .NET runtime is not required on client machines.
- No client-side data migration. All business data lives on the server.

### Upgrade
Run the v2.2.0 MSI (major upgrade, removes the old version automatically), or run `INSTALL.bat` as administrator over the existing installation. Verify after upgrading that `appsettings.json` reads `https://billing.perfectwholesaler.in/api/v1`.

---

## v2.1.0 — 2026-07-27

- Generic export UI (Excel / CSV) with a rows-per-page selector on list screens.
- Franchise and purchase view-model updates.
- Sale-return account picker; supplier-only party UI for purchase flows.

## v2.0.0 — 2026-07-19

- Day Book report screen.
- WiX MSI installer added alongside the ZIP package.
- Inventory / Stock report screen.
- Split-leg settlement, sales stats strip, purchase print action.
- Sale settlement (receive payment) UI, centralised receipt building.
- Franchise Sales module and full expense payable-account UI.
- Salesman attribution on sales, wired to incentive achievement.
- Cash session close gate (19:00 IST rule) enforced in the UI.

## v1.5.0 — 2026-07-05

- Header stats on Purchase and Franchise report screens.
- Profit Report and analytics report screens.

## v1.4.0 — 2026-07-04

- Reports module expansion, MSI packaging groundwork.

## v1.0.0 — 2026-06-15

- First production release: login, dashboard, sale invoice, purchase invoice, inventory, printing.
