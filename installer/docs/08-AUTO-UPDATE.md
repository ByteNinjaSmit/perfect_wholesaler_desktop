# Automatic Updates

From v2.4.0 the installed app keeps itself up to date.

## How it works

- **On startup** the app quietly checks the update server. If a newer version is
  available it shows a small **"Update available"** window with the version
  number and what changed.
- Click **Install & Restart** — the update downloads, installs, and the app
  reopens on the new version. Nothing else is required; no Administrator prompt,
  no re-running an installer.
- Click **Later** to keep working; you will be asked again next time you open the
  app.

## Check manually

**Help ▸ Check for Update** (top menu bar) checks immediately and tells you:

- *"…is up to date"* — you have the latest version, or
- shows the **Update available** window.

The current version is always shown in the bottom status bar and in
**Help ▸ About**.

## Requirements

- The app must be the **installed** version (not a portable copy).
- Outbound HTTPS access to `https://billing.perfectwholesaler.in` — the same
  server the app already uses for billing.

## If an update fails

The current version keeps working. Try **Help ▸ Check for Update** again later.
If it keeps failing, check the connectivity indicator in the top-right corner and
see [Troubleshooting](06-TROUBLESHOOTING.md).
