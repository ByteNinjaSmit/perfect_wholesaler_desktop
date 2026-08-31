# Auto-Update — Engineering & Release Guide

The WPF POS ships with an in-app updater built on **[Velopack](https://velopack.io) 1.2.0**.
Installed clients check a static HTTP **feed** on the billing host and can download +
apply a new build with no Administrator prompt and no manual installer step.

```
 dev pushes tag v2.4.1
        │
        ▼
 .github/workflows/desktop-release.yml   (windows-latest)
   dotnet publish (self-contained folder)
   vpk download http  ← existing feed (delta base)
   vpk pack           → Releases/  (Setup.exe, *-full.nupkg, *-delta.nupkg, releases.stable.json)
        │
        ▼   (ubuntu, gated on vars.DEPLOY_ENABLED == 'true')
   rsync Releases/ →  $DESKTOP_FEED_PATH  on the billing host
        │
        ▼
 ERP nginx  serves  /usr/share/nginx/updates  →  https://billing.perfectwholesaler.in/updates/
        │
        ▼
 client:  Help ▸ Check for Update  /  startup check
   UpdateManager.CheckForUpdatesAsync()  →  DownloadUpdatesAsync()  →  ApplyUpdatesAndRestart()
```

---

## Client side

| Piece | File |
|---|---|
| Process entry point (runs Velopack hooks before WPF) | `POS.Client/Program.cs` |
| Service wrapper (safe on non-installed builds) | `POS.Client/Services/UpdateService.cs` |
| Config keys + defaults | `POS.Client/Constants/UpdateConstants.cs` |
| Feed URL / channel / startup-check flag | `appsettings.json` → `UpdateSettings` |
| "Update available" modal (download + progress + relaunch) | `POS.Client/Views/Common/UpdateWindow.xaml` |
| Version / build / support panel | `POS.Client/Views/Common/AboutWindow.xaml` |
| Help menu + status-bar version | `POS.Client/Views/MainWindow.xaml` |
| Commands + startup check | `ViewModels/MainViewModel.cs`, `App.xaml.cs` |

### `UpdateSettings`

```json
"UpdateSettings": {
  "FeedUrl": "https://billing.perfectwholesaler.in/updates",
  "Channel": "stable",
  "CheckOnStartup": true
}
```

- `CheckOnStartup` is `false` in the dev `appsettings.json`, `true` in
  `appsettings.Production.json` and in every release build.
- On a dev run / portable copy `UpdateManager.IsInstalled` is `false`, so checks
  report *"updates only available in the installed version"* and nothing is
  downloaded. **Auto-update can only be tested from an actual install.**

---

## Cutting a release

### From CI (normal path)

```bash
git tag v2.4.1
git push origin v2.4.1
```

The `Desktop Release` workflow builds, packs, publishes the feed, and attaches a
GitHub Release. `--packVersion` comes from the tag (`v2.4.1` → `2.4.1`).

Or run it manually: **Actions ▸ Desktop Release ▸ Run workflow** with a `version`.

### Locally (dry run / offline)

```powershell
dotnet tool install --global vpk            # first time only
cd perfect_wholesaler_desktop\installer
.\pack_update.ps1 -Version 2.4.1
# artifacts land in installer\Releases\ — copy the CONTENTS to the host ./updates dir
```

### Versioning rules

- SemVer, always forward. Velopack refuses a downgrade unless
  `UpdateOptions.AllowVersionDowngrade` is set (it is not).
- Keep `<Version>` in `POS.Client.csproj` in step so dev builds report sanely;
  CI overrides it per-tag anyway.
- **Never delete old `*.nupkg` from the feed.** A client two versions behind
  needs an older full package as its delta base. The rsync step deliberately
  omits `--delete`.

---

## Code signing

`Setup.exe`, `Update.exe`, the stub and the packaged `POS.Client.exe` are
Authenticode-signed during `vpk pack` via `--signParams` (SHA-256 + RFC-3161
timestamp). The cert is **self-signed** — see `installer/signing/README.md` for
the full rationale, one-time setup and the SmartScreen caveat.

- **CI**: signing turns on when the repo secrets `WINDOWS_CODESIGN_PFX_BASE64`
  and `WINDOWS_CODESIGN_PFX_PASSWORD` are present. Missing → the workflow logs a
  warning and ships an unsigned build (it does not fail).
- **Local**: `.\pack_update.ps1 -Version x.y.z -SignCertPath .\signing\pw-codesign.pfx -SignCertPassword '…'`
  (or set `PW_SIGN_PFX` / `PW_SIGN_PFX_PASSWORD`).
- **Store PCs**: trust `installer/signing/pw-codesign.cer` once with
  `Install-CodeSigningCert.ps1` (or GPO). Velopack's per-user install to
  `%LocalAppData%` then updates silently as before.
- **Cert rotation**: signatures are timestamped, so old feed packages stay valid
  after the cert expires. Never delete old `*.nupkg` (unchanged rule).

## One-time infra setup

### GitHub → repo **Settings ▸ Secrets and variables ▸ Actions**

Reuses the same SSH deploy identity as the server repo.

| Kind | Name | Value |
|---|---|---|
| Variable | `DEPLOY_ENABLED` | `true` to actually publish the feed |
| Variable | `DESKTOP_FEED_PATH` | `<server DEPLOY_PATH>/updates`, e.g. `/srv/pw-erp/updates` |
| Variable | `DESKTOP_FEED_URL` | `https://billing.perfectwholesaler.in/updates` (optional; this is the default) |
| Variable | `DESKTOP_API_URL` | `https://billing.perfectwholesaler.in/api/v1` (optional; default) |
| Secret | `SSH_PRIVATE_KEY` | deploy key (same as server repo) |
| Secret | `SSH_HOST` / `SSH_USER` / `SSH_PORT` | deployment host |
| Secret | `SSH_KNOWN_HOSTS` | pinned host key (recommended) |
| Secret | `WINDOWS_CODESIGN_PFX_BASE64` | base64 of `pw-codesign.pfx` (unset → unsigned build) |
| Secret | `WINDOWS_CODESIGN_PFX_PASSWORD` | PFX password |

`DESKTOP_FEED_PATH` **must** be the `updates` directory next to the ERP
`docker-compose.yml` on the host — that is the server repo's `DEPLOY_PATH`
(`/srv/pw-erp`) **+ `/updates`** — so the bind mount
`${ERP_UPDATES_DIR:-./updates}:/usr/share/nginx/updates:ro` picks it up.
A path anywhere else uploads files nginx never sees (feed 404s / 403s).

### Deployment host

The ERP `docker compose up` auto-creates the bind-mount source as **root**, so
the SSH deploy user cannot rsync into it until it is chowned — once:

```bash
sudo mkdir -p /srv/pw-erp/updates
sudo chown -R "$DEPLOY_USER":"$DEPLOY_USER" /srv/pw-erp/updates
```

### Server repo (`perfect_wholesaler_server`) — already patched

- `docker-compose.yml` — nginx gains `- ${ERP_UPDATES_DIR:-./updates}:/usr/share/nginx/updates:ro`
- `deploy/nginx/conf.d/api.conf` — `location /updates/` serves it as static files (`no-cache`)

Roll the ERP stack once after those land:

```bash
./deploy/scripts/rolling-update.sh
```

### System-level nginx / TLS

`billing.perfectwholesaler.in` is fronted by a system nginx (certbot) that
already proxies the domain to the ERP stack's published port. `/updates/` rides
the same vhost — no extra rule needed unless that proxy is path-scoped, in which
case add `location /updates/ { proxy_pass http://127.0.0.1:<ERP_HTTP_PORT>; }`.

### Verify

```bash
curl -sS https://billing.perfectwholesaler.in/updates/releases.stable.json | head
```

---

## Migrating existing v2.3.0 installs (MSI / Program Files)

Velopack installs **per-user** to `%LocalAppData%\PerfectWholesalerPOS` — it does
not upgrade the old per-machine MSI in `C:\Program Files`. For each machine still
on ≤ 2.3.0, once:

1. Uninstall the old build — *Control Panel ▸ Programs ▸ Perfect Wholesaler POS*
   (or `UNINSTALL.bat`).
2. Run the new **`PerfectWholesalerPOS-stable-Setup.exe`** (from the feed or the
   GitHub Release).

From then on that machine self-updates and the WiX MSI / `Install-*.ps1` path is
no longer used. `build_release.ps1` is kept only for the legacy MSI and is not
part of the auto-update pipeline.
