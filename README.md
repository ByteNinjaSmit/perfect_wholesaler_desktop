# Perfect Wholesaler POS — Desktop Billing Software

> Windows billing & inventory management for garment wholesale business.  
> Built with .NET 9 WPF (MVVM) · Node.js backend API · JWT authentication · Indian GST billing

---

## Table of Contents

1. [Overview](#overview)
2. [Tech Stack](#tech-stack)
3. [Project Structure](#project-structure)
4. [Prerequisites](#prerequisites)
5. [Development Setup](#development-setup)
6. [Running in Development](#running-in-development)
7. [Building for Production](#building-for-production)
8. [Client Installation Guide](#client-installation-guide)
9. [Configuration Reference](#configuration-reference)
10. [Keyboard Shortcuts](#keyboard-shortcuts)
11. [Screens & Features](#screens--features)
12. [Troubleshooting](#troubleshooting)

---

## Overview

Perfect Wholesaler POS is a Windows desktop billing application that connects to a Node.js backend API. It supports:

- Sale invoice billing with GST (CGST + SGST / IGST)
- Purchase invoice entry with margin calculation
- Dashboard with today's sales, receivables, low stock alerts
- JWT-based login with role-based access
- Thermal / A5 / A4 print support
- Fully offline-capable once authenticated (token cached in memory)

---

## Tech Stack

| Layer | Technology |
|-------|-----------|
| Desktop UI | .NET 9 WPF (Windows Presentation Foundation) |
| Pattern | MVVM — CommunityToolkit.Mvvm 8.4.0 |
| DI / IoC | Microsoft.Extensions.DependencyInjection |
| HTTP | IHttpClientFactory + DelegatingHandler (auto JWT) |
| Config | Microsoft.Extensions.Configuration.Json |
| Backend | Node.js + Express (TypeScript) on port 5000 |
| Auth | JWT Bearer tokens (access + refresh) |
| GST | CGST + SGST (within state) / IGST (outside state) |

---

## Project Structure

```
perfect_wholesaler_desktop/
├── POS.Client/                          # WPF application
│   ├── App.xaml / App.xaml.cs           # DI setup, startup flow
│   ├── appsettings.json                 # Dev config (localhost:5000)
│   ├── appsettings.Production.json      # Production API URL
│   ├── app.manifest                     # UAC + DPI settings
│   ├── Models/                          # Data models
│   │   ├── Auth.cs                      # LoginRequest, AuthResponse, UserInfo
│   │   ├── SaleInvoice.cs / SaleInvoiceItem.cs
│   │   ├── PurchaseInvoice.cs / PurchaseInvoiceItem.cs
│   │   ├── DashboardStats.cs
│   │   ├── Customer.cs / Product.cs / Supplier.cs
│   ├── DTOs/
│   │   └── ApiResponse.cs               # ApiResponse<T>, PagedResponse<T>
│   ├── Services/
│   │   ├── Interfaces/                  # IAuthService, IProductService, etc.
│   │   ├── AuthService.cs               # Singleton — holds JWT token
│   │   ├── AuthenticatedHttpHandler.cs  # Auto-attaches Bearer, retries on 401
│   │   ├── ProductService.cs
│   │   ├── CustomerService.cs
│   │   ├── SalesService.cs
│   │   ├── PurchaseService.cs
│   │   └── InventoryService.cs
│   ├── ViewModels/
│   │   ├── BaseViewModel.cs             # IsBusy, StatusMessage, HasError
│   │   ├── LoginViewModel.cs
│   │   ├── MainViewModel.cs
│   │   ├── DashboardViewModel.cs
│   │   ├── SalesViewModel.cs            # GST calculation, barcode scan
│   │   └── PurchaseViewModel.cs         # Margin calc, SGST/IGST toggle
│   ├── Views/
│   │   ├── Auth/LoginWindow.xaml        # Frameless login (draggable)
│   │   ├── MainWindow.xaml              # Top nav + content area
│   │   ├── Dashboard/DashboardView.xaml
│   │   ├── Sales/SalesView.xaml
│   │   └── Purchase/PurchaseView.xaml
│   ├── Resources/
│   │   ├── Colors.xaml                  # Brand color system
│   │   ├── Styles.xaml                  # Reusable control styles
│   │   ├── Icons/app.ico                # Multi-size app icon (16–256px)
│   │   └── Images/perfectwholesalerlogo.png
│   ├── Helpers/Converters.cs            # WPF value converters
│   └── Controls/NumericTextBox.cs       # Reusable numeric input
├── installer/
│   ├── Install-PerfectWholesalerPOS.ps1
│   ├── Uninstall-PerfectWholesalerPOS.ps1
│   └── build_release.ps1
├── dev_start.ps1                        # Start server + desktop (dev mode)
└── dev_start.bat                        # Double-click launcher for dev_start.ps1
```

---

## Prerequisites

### Developer Machine

| Requirement | Version | Download |
|-------------|---------|---------|
| Windows | 10 / 11 (64-bit) | — |
| .NET SDK | 9.0+ | https://dotnet.microsoft.com/download/dotnet/9.0 |
| Node.js | 18+ | https://nodejs.org |
| Git | Any | https://git-scm.com |
| Visual Studio 2022 | (optional, for IDE) | Community edition free |

Verify installs:
```powershell
dotnet --version     # should print 9.x.x
node --version       # should print v18+
npm --version
```

### Client Machine (end user)

- Windows 10 / 11 (64-bit)
- No .NET install needed — app is self-contained
- Network access to billing API server

---

## Development Setup

### 1. Clone the repository

```powershell
git clone <repo-url>
cd "Perfect Wholesaler\Project"
```

### 2. Install backend dependencies

```powershell
cd perfect_wholesaler_server
npm install
```

### 3. Configure backend `.env`

```powershell
cd perfect_wholesaler_server
copy .env.example .env
```

Edit `.env` — minimum required:
```env
PORT=5000
JWT_SECRET=your-secret-key
DATABASE_URL=your-db-connection-string
CORS_ORIGINS=http://localhost:5173,http://localhost:3000
```

> **Note:** Desktop WPF app does NOT send `Origin` headers (it's not a browser).  
> CORS settings do not affect the desktop app — all API calls pass through regardless.

### 4. Restore desktop NuGet packages

```powershell
cd perfect_wholesaler_desktop\POS.Client
dotnet restore
```

### 5. Verify desktop config points to local server

File: `POS.Client\appsettings.json`
```json
{
  "ApiSettings": {
    "BaseUrl": "http://localhost:5000/api",
    "Timeout": 30
  }
}
```
This is already set correctly for local development.

---

## Running in Development

### Option A — One-click launch (recommended)

From `perfect_wholesaler_desktop\`, double-click:
```
dev_start.bat
```

This opens two PowerShell windows:
- **Window 1 — Server:** `npm run dev` (tsx watch, auto-reloads on server changes)
- **Window 2 — Desktop:** `dotnet watch run` (hot-reloads on `.cs` / `.xaml` changes)

### Option B — Manual (two separate terminals)

**Terminal 1 — Backend server:**
```powershell
cd perfect_wholesaler_server
npm run dev
# Server starts on http://localhost:5000
```

**Terminal 2 — WPF desktop:**
```powershell
cd perfect_wholesaler_desktop\POS.Client
dotnet watch run
```

### Hot Reload Behavior

| Change type | Behavior |
|-------------|---------|
| `.cs` ViewModel / Service | Auto-restart |
| `.xaml` layout / style | Auto-restart |
| `appsettings.json` | Auto-restart |
| New file added | Must stop and re-run `dotnet watch run` |
| `App.xaml.cs` DI changes | Must stop and re-run |
| `.csproj` changes | Must stop and re-run |

---

## Building for Production

### Step 1 — Build self-contained single-file EXE

```powershell
cd perfect_wholesaler_desktop\installer

# Basic build
.\build_release.ps1

# With custom version and API URL
.\build_release.ps1 -Version "1.2.0" -ApiUrl "https://api.perfectwholesaler.com/api"

# Build + create ZIP installer package
.\build_release.ps1 -Version "1.0.0" -ApiUrl "https://api.perfectwholesaler.com/api" -Package
```

Output goes to: `installer\publish\`

Build output:
```
installer\publish\
├── POS.Client.exe               # ~80MB self-contained, no runtime required
├── appsettings.json             # Production config (API URL baked in)
├── Install-PerfectWholesalerPOS.ps1
├── Uninstall-PerfectWholesalerPOS.ps1
├── INSTALL.bat
├── UNINSTALL.bat
└── README.txt
```

If `-Package` flag used, also creates:
```
installer\PerfectWholesalerPOS-v1.0.0-Setup.zip
```

---

## Client Installation Guide

> Share the `installer\publish\` folder (or ZIP) with the client.

### Installing on client machine

1. Copy the `publish\` folder to client PC
2. Right-click `INSTALL.bat` → **Run as Administrator**

Or from PowerShell (Admin):
```powershell
powershell -ExecutionPolicy Bypass -File Install-PerfectWholesalerPOS.ps1
```

With custom install path:
```powershell
powershell -ExecutionPolicy Bypass -File Install-PerfectWholesalerPOS.ps1 `
    -InstallDir "D:\PerfectWholesalerPOS" `
    -ApiUrl "https://api.perfectwholesaler.com/api"
```

### What the installer does

- Copies app to `C:\Program Files\Perfect Wholesaler POS\`
- Creates **Desktop shortcut** and **Start Menu** entry
- Registers in **Control Panel → Programs** (Add/Remove Programs)
- Adds Windows Firewall outbound rule
- Creates data folders with correct permissions:
  - `C:\ProgramData\PerfectWholesalerPOS\Logs\`
  - `C:\ProgramData\PerfectWholesalerPOS\Backup\`
  - `C:\ProgramData\PerfectWholesalerPOS\Reports\`

### Uninstalling

**Via Control Panel:**
> Control Panel → Programs → Perfect Wholesaler POS → Uninstall

**Or right-click** `UNINSTALL.bat` → Run as Administrator

---

## Configuration Reference

### `appsettings.json` (development)

```json
{
  "ApiSettings": {
    "BaseUrl": "http://localhost:5000/api",
    "Timeout": 30
  },
  "AppSettings": {
    "AppName": "Perfect Wholesaler POS",
    "Version": "1.0.0",
    "FirmName": "Perfect Wholesaler",
    "DefaultPrinter": "Thermal"
  }
}
```

### `appsettings.Production.json` (production)

```json
{
  "ApiSettings": {
    "BaseUrl": "https://api.perfectwholesaler.com/api",
    "Timeout": 30
  },
  "AppSettings": {
    "AppName": "Perfect Wholesaler POS",
    "Version": "1.0.0",
    "FirmName": "Perfect Wholesaler",
    "DefaultPrinter": "Thermal",
    "Environment": "Production"
  }
}
```

> The installer rewrites `appsettings.json` in the install folder with the production URL.  
> No manual file editing needed after install.

### API Endpoints Expected

The desktop app calls these API endpoints:

| Action | Endpoint |
|--------|---------|
| Login | `POST /api/auth/login` |
| Refresh token | `POST /api/auth/refresh` |
| Dashboard stats | `GET /api/dashboard/stats` |
| Product search | `GET /api/products?search=...` |
| Customer search | `GET /api/customers?search=...` |
| Save sale | `POST /api/sales` |
| Save purchase | `POST /api/purchases` |
| Inventory list | `GET /api/inventory` |

---

## Keyboard Shortcuts

| Key | Action |
|-----|--------|
| `F2` | Go to Sales / Billing screen |
| `F9` | Go to Inventory screen |
| `F10` | Go to Reports screen |
| `Enter` (barcode field) | Auto-lookup product by barcode |
| `Tab` | Move to next field |

---

## Screens & Features

### Login
- Frameless draggable window
- Company logo header
- JWT authentication (access + refresh token)
- Auto-shows login again on session expiry

### Dashboard
- Today's sales total
- Today's purchase total
- Total receivable (credit sales)
- Low stock item count
- Live stock table with negative stock alerts
- Recent sales list

### Sale Invoice (F2)
- Customer: English name, Marathi name, Mobile, Aadhar, GSTIN, Address
- Bill type: Cash / Credit
- Barcode scan — auto-fills product details
- Product search with dropdown suggestions
- Qty, Free Qty, Rate (with GST), Discount %, Discount Rs.
- Auto GST calculation: CGST + SGST (or IGST for inter-state)
- CESS support
- Received amount (जमा रक्कम) + Return amount (परत रक्कम)
- Line discount, Last bill reference
- Save | Save & Print | Reset

### Purchase Invoice
- Supplier info + bill date
- State type: Within State (CGST+SGST) / Outside State (IGST)
- Product entry: Batch, Size, Manufacturer, Margin %
- Auto-computes: Retail / Wholesale / Credit rates from MRP + margin
- Footer: SGST or IGST based on state type
- Save | Reset

---

## Troubleshooting

### Build errors

**`CS0246: HttpClient not found`**
```
Ensure `using System.Net.Http;` is at top of the service file.
```

**`MSB4232: Items outside Target must have Include/Update/Remove`**
```
Watch items in .csproj must use Exclude inline on Include, not standalone.
Correct:  <Watch Include="**\*.cs" Exclude="bin\**;obj\**" />
Wrong:    <Watch Exclude="bin\**" />
```

### Login fails

1. Confirm server is running: `http://localhost:5000/api/auth/login`
2. Check `appsettings.json` BaseUrl matches server port
3. Check backend `.env` has correct `JWT_SECRET` and DB connection

### App won't start after install

1. Check `C:\ProgramData\PerfectWholesalerPOS\Logs\` for error log
2. Verify `appsettings.json` in install folder has correct API URL
3. Confirm network access to API server from client machine

### `dotnet watch` infinite restart loop

Already fixed — `bin\` and `obj\` are excluded in `.csproj`:
```xml
<Watch Include="**\*.cs" Exclude="bin\**;obj\**" />
```

### CORS errors

Desktop WPF app does **not** send `Origin` headers (it is not a browser).  
CORS is a browser-only restriction. The desktop app is never blocked by CORS.  
If seeing 401/403 errors, the issue is JWT token, not CORS.

---

## Development Notes

### Auth Flow

```
App starts
  └─ Shows LoginWindow (ShowDialog — blocks)
       └─ User enters credentials
            └─ POST /api/auth/login
                 └─ AuthService stores token in memory (singleton)
                      └─ LoginWindow closes (DialogResult = true)
                           └─ MainWindow opens
                                └─ All API calls auto-attach Bearer token
                                     └─ 401 received → auto-refresh token → retry once
```

### GST Calculation Logic

```
TaxableRate    = RateWithGst / (1 + GstPercent/100)
TotalTaxable   = TaxableRate * Qty
TotalGst       = TotalTaxable * GstPercent / 100
CGST           = TotalGst / 2
SGST           = TotalGst / 2    (within state)
IGST           = TotalGst        (outside state — purchase only)
TotalAmount    = TotalTaxable + TotalGst
```

### Adding a New Screen

1. Create `Views/ScreenName/ScreenNameView.xaml` (UserControl)
2. Create `ViewModels/ScreenNameViewModel.cs` (extends BaseViewModel)
3. Register both in `App.xaml.cs` DI container
4. Add navigation case in `MainWindow.xaml.cs → NavigateTo()`
5. Add nav button in `MainWindow.xaml` top bar

---

## Contact & Support

**Developer:** Twistark  
**Email:** smitrajbankar11@gmail.com  
**Client:** Perfect Wholesaler  
**Software:** Perfect Wholesaler POS v1.0.0
