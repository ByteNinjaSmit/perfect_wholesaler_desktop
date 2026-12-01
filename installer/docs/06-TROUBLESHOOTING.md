# Perfect Wholesaler POS — Troubleshooting
**Version 2.3.0**

---

## 1. First Checks

| Check | How |
|-------|-----|
| Server reachable | `Invoke-RestMethod https://billing.perfectwholesaler.in/health` |
| Correct API URL | Open `C:\Program Files\Perfect Wholesaler POS\appsettings.json` — `BaseUrl` must be `https://billing.perfectwholesaler.in/api/v1` |
| Version installed | Login window footer, or *Control Panel → Programs and Features* |
| Connectivity indicator | Top-right of the main window — must read **Online** |
| Install log | `%TEMP%\PW_POS_Install.log` |
| Application logs | `C:\ProgramData\PerfectWholesalerPOS\Logs` |

---

## 2. Application Will Not Start

**Nothing happens on double-click**
- Check Task Manager for an existing `POS.Client.exe` and end it, then relaunch.
- Confirm the shortcut target still exists after an upgrade.
- Check *Event Viewer → Windows Logs → Application* for a .NET fault entry.

**"This app cannot run on your PC"**
- The build is 64-bit only. Confirm the machine runs 64-bit Windows: `System Information → System Type` must read `x64-based PC`.

**SmartScreen or antivirus blocks the executable**
- Verify the SHA-256 against `SHA256SUMS.txt`, then allow the file in the antivirus console.
- On the ZIP package, unblock the archive before extracting (right-click the ZIP → Properties → Unblock).

---

## 2a. "Windows protected your PC" / "Unknown publisher"

The installer is signed with the Twistark Technologies code-signing certificate.
Two separate prompts can still appear:

**"Unknown publisher" (UAC prompt shows no publisher name)**
- The signing certificate is not yet trusted on this PC. Run
  `signing\Install-CodeSigningCert.ps1` **as Administrator** once per machine
  (domain fleets: push `pw-codesign.cer` to *Trusted Root* **and** *Trusted
  Publishers* by Group Policy). The bundled `INSTALL.bat` does this automatically
  when run as Administrator.
- Confirm it worked: `Get-AuthenticodeSignature .\PerfectWholesalerPOS-*-Setup.exe`
  → `Status` must read `Valid`.

**"Windows protected your PC — SmartScreen prevented an unrecognized app"**
- Expected on a file **downloaded** from a browser/email (Mark-of-the-Web). The
  certificate is self-signed, so Microsoft SmartScreen does not recognise it.
  Any one of these clears it:
  1. Copy the installer to the PC over a **network share or USB** instead of
     downloading it — those paths carry no Mark-of-the-Web.
  2. `Unblock-File .\PerfectWholesalerPOS-*-Setup.exe` (or Right-click →
     Properties → ✅ Unblock) before running it.
  3. Domain fleet: set Group Policy *Configure Windows Defender SmartScreen* to
     **Disabled** or **Warn** (not block).
  4. One time, per user: on the prompt click **More info → Run anyway**.
- Full detail: `signing\README.md`.

---

## 3. Login Fails

| Symptom | Cause | Fix |
|---------|-------|-----|
| `Invalid credentials` | Wrong username or password | Re-enter; ask an administrator to reset the password |
| `Access token is required` after login | Token not being sent | Restart the application; if it persists, reinstall |
| Login window hangs, then times out | API unreachable | Check DNS, proxy, firewall; run the health check |
| Immediate connection error | Wrong `BaseUrl` | Correct `appsettings.json` and restart |
| Repeated logouts | Refresh token rejected by the server | Confirm the machine clock and time zone are correct, then log in again |

Machine clock skew is a common cause of token failures — JWT validation is time-sensitive. Enable automatic time sync in Windows.

---

## 4. Connectivity Indicator Shows Offline

1. Run the health check from the same machine.
2. If it fails, test DNS: `Resolve-DnsName billing.perfectwholesaler.in`.
3. If DNS resolves but HTTPS fails, check the corporate proxy or firewall for the host on TCP 443.
4. Confirm the installer firewall rule exists: *Windows Defender Firewall → Advanced → Outbound Rules → Perfect Wholesaler POS*.
5. Re-test on another machine on the same network to separate a machine problem from a network problem.

---

## 5. Billing Problems

**Barcode scan does not add a line**
- Click into the barcode box — the billing screens auto-focus it, but a modal dialog can steal focus.
- Confirm the scanner suffix is `Enter` (`CR`), configured in the scanner manual.
- Confirm the barcode exists on the product; open Items List and search for it.

**Product found but no stock**
- Check *Inventory / Stock* for the location. A store user only sees their own store.
- Stock arrives through Purchase, Transfer Stock or Franchise Sale.

**Wrong GST split (CGST/SGST versus IGST)**
- The split follows the party GSTIN state code against the firm state. Correct the GSTIN on the party or in Business Settings.

**Save fails with a validation message**
- The message names the field. The most common causes are a missing customer mobile, zero quantity, or a rate of zero on a line.

**Total does not match expectation**
- Check line discount (`Alt + D`), bill-level discount and the tax rate on each line.

---

## 6. Printing Problems

| Symptom | Fix |
|---------|-----|
| Nothing prints | Set a default printer in Windows and print a Windows test page first |
| Thermal output cut off | Set the driver paper width to 80 mm; select the Thermal 80 mm template in Business Settings |
| Wrong template used | Business Settings sets the default per module; use the print dialog to override a single document |
| Print dialog opens behind the window | Alt+Tab to it; this is a Windows focus behaviour |

---

## 7. Cash Session Cannot Be Closed

Store users may close a session only after **19:00 IST**. Before that the close button is refused by design. Super Admin can close at any time. Confirm the machine time zone is *India Standard Time*.

---

## 8. Reports Are Empty

1. Check the date range in the filter bar.
2. Check the selected **financial year** — reports are scoped to it.
3. Check the store filter; store users see only their own store.
4. Clear the search box and re-apply the filters.

---

## 9. Upgrade Problems

**Installer reports files in use**
- Close the application on every session of the machine, including other Windows users, then re-run.

**Old version still launches after upgrade**
- Confirm the shortcut target folder, and check for a second copy in another folder.
- Check the version in the login window footer.

**Configuration reverted after upgrade**
- The installer rewrites `appsettings.json`. Re-apply any custom `BaseUrl` or `Timeout` after upgrading.

---

## 10. Collecting Information for Support

Send the following:

1. Version from the login window.
2. A screenshot of the error, including the message text.
3. `%TEMP%\PW_POS_Install.log` for install problems.
4. The newest file from `C:\ProgramData\PerfectWholesalerPOS\Logs`.
5. Output of the health check command.
6. What was being done at the time — screen, document number, keystroke.
