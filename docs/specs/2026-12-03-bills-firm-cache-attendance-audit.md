# Spec 2026-12-03: Read-only bills, firm/deposit memory, offline lookup cache, attendance, audit log, cash-account dedupe, single scope picker

Status: ready for implementation. Author: Architect (Opus). Implementers: Sonnet.

## 0. Ground rules for every implementer

- Workspace root: `D:\Twistark\Perfect Wholesaler\Project`. Before your first grep or source read, run `graphify query "<question>"` from the workspace root (also `graphify path "A" "B"`, `graphify explain "X"`). Read raw files only for lines the graph or this spec already located. After code changes run `graphify update .` from the workspace root.
- ERP scope is DESKTOP ONLY. Frontend = `perfect_wholesaler_desktop` (WPF .NET 9, `POS.Client`). Backend = `perfect_wholesaler_server`, in scope only as the desktop's backend. `perfect_wholesaler_client` (ERP web) is out of scope: do not read it, edit it, or mention it.
- Engineering: SOLID, reusable pieces, no duplicated logic, constants/enums in their own files, thin controllers, logic in services, keep existing business logic, make minimal safe changes.
- WPF: every `<Run Text="{Binding ...}">` must use `Mode=OneWay`. Get-only properties bound TwoWay crash the app.
- Desktop POSTs serialize with `WhenWritingNull` because Zod rejects JSON `null`.
- Mongoose models you touch get the `mongoose.models.X || model()` guard.
- Any schema or index change means a deploy note: `npm run sync:indexes` (prod runs with `autoIndex` off).
- Paths below are relative to `perfect_wholesaler_desktop/POS.Client/` (desktop) or `perfect_wholesaler_server/src/` (server) unless written in full. Line numbers are as of commit 3105d15 (desktop) and current server main.

---

## 1. Today's bills panels: saved bills are view + print only; View opens a read-only window

### 1.1 Current state

| Screen | Panel XAML (row buttons) | Eye command → behaviour | Delete command |
|---|---|---|---|
| Sale Invoice | `Views/Sales/SalesView.xaml` 1008-1019 | `LoadSaleCommand` → `SalesViewModel.LoadSaleAsync` (`ViewModels/SalesViewModel.cs` 1523-1585). Loads ANY bill into the editor. Drafts become editable. Confirmed bills load as a "fresh copy". | `DeleteSaleCommand` (1605-1628) → `ISalesService.CancelAsync` |
| Franchise Sale | `Views/FranchiseSales/FranchiseSalesView.xaml` 836-846 | `LoadSaleCommand` → `FranchiseSalesViewModel.LoadSaleAsync` (1168-1229). Non-draft already raises `ViewSaleRequested` and opens `Views/FranchiseSales/FranchiseSaleViewWindow`. Drafts load into the form. | `DeleteSaleCommand` (1247-1270) |
| Purchase | `Views/Purchase/PurchaseView.xaml` 1020-1029 | `LoadPurchaseCommand` → `PurchaseViewModel.LoadPurchaseAsync` (1149-1195). Loads into the form with `IsViewMode = true`. | `DeletePurchaseCommand` (1247-1256). **Existing bug: it only shows a message and never calls `IPurchaseService.CancelAsync`.** Do not fix it here; the button becomes hidden for all saved purchases. Logged as a follow-up. |
| Purchase Return | `Views/Purchase/PurchaseReturnView.xaml` 783-792 | `ViewReturnCommand` → `PurchaseReturnViewModel.ViewReturnAsync` (653-~720). Loads into the form in edit mode (`IsEditMode = true`). | `CancelReturnCommand` (780-805) |
| Sale Return | `Views/Sales/SaleReturnView.xaml` 584-590 | `ViewReturnCommand` raises `ViewReturnRequested`, and `SaleReturnView.xaml.cs` 75-79 opens the read-only `Views/Sales/SaleReturnViewWindow`. | `CancelReturnCommand` (`SaleReturnModuleViewModel.cs` 1426-1446) |

Read-only viewers that already exist:
- `Views/Reports/SaleViewWindow`, bound to `SaleDetail`. Has a settlement tab. Used by reports, audit and GST.
- `Views/Reports/PurchaseViewWindow` (`PurchaseInvoice`).
- `Views/Sales/SaleReturnViewWindow` (`SaleReturnDetail`).
- `Views/FranchiseSales/FranchiseSaleViewWindow` (`SaleDetail`).

None of them shows the payment split, and each one duplicates the same layout. There is no Purchase Return viewer.

Status values: the server's `sale`, `purchase` and `franchise-sale` models use `draft | confirmed | cancelled`. Returns (`returns/return.model.ts` 334/399) use `draft | pending | approved | completed | cancelled`. Hold bills are `status = "draft"`. Estimates are `billType = "estimate"` with status `confirmed`, so they count as saved.

### 1.2 Design

1. **One rule** in a new file, `Helpers/BillLifecycle.cs`:
   `public static class BillLifecycle { public const string DraftStatus = "draft"; public static bool IsHold(string? status) => string.Equals(status, DraftStatus, OrdinalIgnoreCase); }`
   Every status that is not `draft` (confirmed, estimate, completed, pending, approved, cancelled) counts as saved. Saved bills get view + print only.
2. **Delete button visibility, frontend only.** Add `Helpers/HoldStatusToVisibilityConverter.cs` (`IValueConverter`: `BillLifecycle.IsHold(value) ? Visible : Collapsed`). In each of the 5 panel templates, add `Visibility="{Binding Status, Converter={StaticResource HoldStatusToVis}}"` to the trash button. Declare the converter as a local resource in each view, so App.xaml is not touched. Do NOT remove or rename any delete/cancel command, method or service call.
3. **One reusable read-only window**: `Views/Common/BillDetail/BillDetailWindow.xaml(.cs)`, bound to a presentation model `Models/BillDetail/BillDetailDocument.cs`:
   ```
   BillDetailDocument {
     string Title;            // "Sale Invoice", "Purchase", "Franchise Sale", "Sale Return", "Purchase Return"
     string BillNo; DateTime BillDate; string StatusLabel; string BillTypeLabel;
     string ScopeLabel;       // store / warehouse / "Warehouse -> Store X"
     BillParty Party;         // Heading ("Customer"/"Supplier"/"Buyer store"), Name, Mobile, Address, Gstin, Extra lines
     IReadOnlyList<BillDetailField> HeaderFields;   // label/value pairs: Ref bill, Salesman, Narration, Original bill, Reason ...
     IReadOnlyList<BillDetailLine> Lines;           // No, Name, Qty, FreeQty, Unit, Mrp, Rate, Disc, Gst%, Taxable, Gst, Total
     IReadOnlyList<BillDetailLine> SecondaryLines;  // exchange items (sale return); empty otherwise
     string SecondaryLinesTitle;
     IReadOnlyList<BillDetailAmount> Totals;        // Taxable, CGST, SGST, IGST, Discount, Freight, Round off, Grand total
     IReadOnlyList<BillDetailAmount> TaxSummary;    // per GST-rate rows when available (taxable + tax by rate)
     IReadOnlyList<BillDetailAmount> Payments;      // Cash Rs x (account), UPI Rs y, Credit Rs z, Paid, Due; or settlement rows for returns
     decimal GrandTotal;
   }
   ```
   The window is pure view: header band, party block, header-fields grid, items DataGrid (read-only, wrapped name column), optional secondary grid, totals + tax summary + payments panels, and a Close button. Esc closes it. No editing, no settlement tab. `<Run>` bindings use `Mode=OneWay`. Hide any section whose list is empty (`HasX` booleans on the document).
4. **Mappers.** One static class per source model, in `Helpers/BillDetail/`:
   - `SaleBillDetailMapper.From(SaleDetail d, string storeName)`. Payments come from `d.PaymentSplits`; reuse `SaleReceiptBuilder.ResolveTenderSplit` and do not duplicate it.
   - `FranchiseBillDetailMapper.From(SaleDetail d, string warehouseName, string storeName)`
   - `PurchaseBillDetailMapper.From(PurchaseInvoice p)`
   - `SaleReturnBillDetailMapper.From(SaleReturnDetail d)`. Exchange items go to `SecondaryLines`; settlement and collect splits go to `Payments`.
   - `PurchaseReturnBillDetailMapper.From(PurchaseReturnDetail d)`
   Shared line and amount formatting lives in `Helpers/BillDetail/BillDetailFormat.cs`.
5. **ViewModel changes.** Each VM gets one event, `public event Action<BillDetailDocument>? ViewBillRequested;`, and its eye command branches on status:
   - `SalesViewModel.LoadSaleAsync`: after `GetDetailAsync`, if `!BillLifecycle.IsHold(detail.Status)`, raise `ViewBillRequested(SaleBillDetailMapper.From(detail, SelectedStore?.Name))`, set status "Viewing saved bill X (read only)", and return BEFORE `ResetBillAsync()`. The editor must stay untouched. Draft path unchanged.
   - `FranchiseSalesViewModel.LoadSaleAsync`: replace the `ViewSaleRequested` raise with `ViewBillRequested(FranchiseBillDetailMapper.From(...))`. Keep the `ViewSaleRequested` event declared but unused only if other code subscribes to it (it does not; remove the subscription in `FranchiseSalesView.xaml.cs` 55-56 and the event).
   - `PurchaseViewModel.LoadPurchaseAsync`: non-draft → `GetByIdAsync` → raise `ViewBillRequested`, with no `IsViewMode` or form changes. Drafts, if they ever appear, keep the current load path.
   - `PurchaseReturnViewModel.ViewReturnAsync`: non-draft → raise `ViewBillRequested`. Draft → current edit-mode load. Change the eye ToolTip to "View (read-only)".
   - `SaleReturnModuleViewModel`: change the `ViewReturnRequested` handler target to the new window (map via `SaleReturnBillDetailMapper`). Keep the event; only the view's subscriber changes.
   - Eye ToolTip on Sale/Franchise/Purchase rows: "View (read-only)". Drafts still load for editing; the tooltip can say "View / edit held bill" via a DataTrigger on Status (optional).
6. **View code-behind** (each of the 5 `*.xaml.cs`): subscribe `vm.ViewBillRequested += doc => Dispatcher.BeginInvoke(() => new BillDetailWindow(doc) { Owner = Window.GetWindow(this) }.ShowDialog());`. In Sales and Franchise views, route the dialog through the existing child-window counter (`ShowOwnedDialog`) so main-screen shortcuts stay blocked while it is open.
7. The existing report windows (`SaleViewWindow` etc.) are NOT changed in this spec. Follow-up: migrate reports/audit/GST to `BillDetailWindow`, keeping SaleViewWindow's settlement tab.

### 1.3 Files (WP-A)
Create: `Helpers/BillLifecycle.cs`, `Helpers/HoldStatusToVisibilityConverter.cs`, `Models/BillDetail/BillDetailDocument.cs`, `Helpers/BillDetail/{BillDetailFormat,SaleBillDetailMapper,FranchiseBillDetailMapper,PurchaseBillDetailMapper,SaleReturnBillDetailMapper,PurchaseReturnBillDetailMapper}.cs`, `Views/Common/BillDetail/BillDetailWindow.xaml(.cs)`, tests in `POS.Client.Tests/BillDetail/BillDetailMapperTests.cs` and `BillLifecycleTests.cs`.
Modify: `Views/Sales/SalesView.xaml(.cs)`, `ViewModels/SalesViewModel.cs` (LoadSaleAsync region only), `Views/FranchiseSales/FranchiseSalesView.xaml(.cs)`, `ViewModels/FranchiseSalesViewModel.cs` (LoadSaleAsync region only), `Views/Purchase/PurchaseView.xaml(.cs)`, `ViewModels/PurchaseViewModel.cs`, `Views/Purchase/PurchaseReturnView.xaml(.cs)`, `ViewModels/PurchaseReturnViewModel.cs`, `Views/Sales/SaleReturnView.xaml(.cs)` (panel and ViewReturnRequested subscriber only).

### 1.4 Edge cases
- Cancelled rows: trash hidden (not a hold), eye opens the read-only window showing "CANCELLED".
- Estimate rows: saved, so view + print, no trash.
- A detail fetch fails or returns null: `SetError("Bill not found.")` and no window.
- `GetDetailAsync` for a draft: unchanged editor flow.
- Today totals and filters are unchanged.

### 1.5 Acceptance
- In all 5 panels, confirmed/completed/estimate/cancelled rows show only the eye and print icons. Held (draft) rows still show the trash, and it still cancels.
- The eye on a saved row opens a separate modal window with header, party, items, totals, GST and payment/settlement. The editor form (items, customer, bill no) is unchanged afterwards.
- The eye on a held row still loads it into the editor for editing.
- The delete/cancel commands, service methods and server endpoints still exist (grep proves it).

---

## 2. Firm auto-select per device

### 2.1 Current state
- Sale Invoice. "Firm:" is the store combo (`SalesView.xaml` 208-213, bound to `Stores`/`SelectedStore`). `SalesViewModel.LoadStoresAsync` is at 310-336:
  - A super admin gets all stores, then `PickDefaultBillingStoreAsync()` (344-360) picks the first store whose cash session allows billing, else the first store.
  - Everyone else gets a single locked store built from `CurrentUser`.
- Franchise Sale. The "To Franchise/Store:" combo (`FranchiseSalesView.xaml` 245-250) is loaded by `FranchiseSalesViewModel.LoadStoresAsync` (273-283): keep the in-session previous store, else the first store.
- Sale Return. The header "Firm:" text is hard-coded "Perfect Wholesaler" (`SaleReturnView.xaml` 145-146). The real selector is the super-admin "Scope:" combo (`SaleReturnView.xaml` 229-236, `ScopeOptions`/`SelectedScope`). It is built in `SaleReturnModuleViewModel.LoadScopeAsync` (321-347) from stores (retail) plus the warehouse (wholesale), and defaults to the first option. Store users see a locked badge.
- `CurrentUser` is `Models/Auth.cs` `UserInfo` (Username, Role, StoreId, StoreName, FirmName; there is no user id).

### 2.2 Design
- New `Services/Preferences/FirmSelectionStore.cs` (`IFirmSelectionStore`, singleton). File: `%AppData%\PerfectWholesaler\firm-selection.json`. Built on the shared `LocalJsonFileStore` (§4.2).
  - Key: `{scopeKey}|{screen}`, where `scopeKey = UserScopeKey.For(CurrentUser, apiHost)` (§4.2) and screen is one of the constants in `Constants/FirmSelectionScreens.cs`: `SaleInvoice = "sale-invoice"`, `FranchiseSale = "franchise-sale"`, `SaleReturn = "sale-return"`.
  - Value: `{ "optionKey": "store:<id>" | "warehouse:<id>", "savedAtUtc": ... }`.
  - API: `string? GetLast(string screen)` and `void Remember(string screen, string optionKey)`. Both are best-effort and never throw.
- Selection precedence (implemented in each VM; the precedence helper is shared, `Helpers/FirmSelectionResolver.cs`, a pure function `T? Resolve<T>(IReadOnlyList<T> allowed, Func<T,string> keyOf, string? remembered, T? fallback)`):
  1. The remembered option, only if it is still in the allowed list.
  2. The existing default logic, unchanged (Sales: `PickDefaultBillingStoreAsync`; Franchise: previous in-session store, then first; Sale Return: first).
- Sales, super admin only (store users are locked, nothing to remember). If the remembered store is in the list, run the cash-session gate check on it the same way `PickDefaultBillingStoreAsync` does. If the gate allows it, or the gate call throws (offline), select it. If the gate blocks it, fall through to `PickDefaultBillingStoreAsync`. This keeps the existing "never open blocked" behaviour.
- Remember on: the user changing the combo after init (`OnSelectedStoreChanged` / `OnSelectedScopeChanged` when an `_initialized` flag is set; do not remember the programmatic initial selection), and on successful save (the firm actually used).
- Sale Return remembers the scope option key: `store:<StoreId>` or `warehouse:<WarehouseId>`. Optional cosmetic change: bind the hard-coded "Firm:" text to the selected scope's name (`ScopeDisplayName`, OneWay).

### 2.3 Edge cases
- The remembered store is deactivated or removed from the list: ignored, default used.
- A different user or role logs into the same PC: a different key, so there is no cross-user leak.
- A store-scoped user: nothing stored or read (combo locked).
- A corrupt JSON file: treated as empty.

### 2.4 Acceptance
- A super admin selects Store B on Sale Invoice, closes and reopens the screen (or restarts the app): Store B is preselected, provided its cash session is open today.
- Same behaviour on Franchise Sale (buyer store) and Sale Return (scope).
- Remove Store B or deactivate it: the default logic applies and no error is shown.

---

## 3. Payment & Save dialog: deposit-account memory everywhere

### 3.1 Current state (verified)
- `Services/DepositAccountPreferenceStore.cs` stores `%AppData%\PerfectWholesaler\deposit-accounts.json`, keyed by storeId, with `__central__` when null. Values: `{CashAccountId, BankAccountId}`.
- Memory is applied INSIDE `Views/Sales/PaymentSplitDialog.xaml.cs` (`LoadAccountsAsync` 74-92, `SelectAccountOrFirst` 98-~140 with scope validation, `Remember` in `Save_Click` 222-228). So every usage of the dialog is already covered:
  1. Sale Invoice: `Views/Sales/SalesView.xaml.cs` 45-54 (storeId = SelectedStore).
  2. Sale Return collect (exchange where the customer pays): `Views/Sales/SaleReturnView.xaml.cs` 41-47 (scope storeId; null for warehouse scope).
  3. Franchise Sale: `Views/FranchiseSales/FranchiseSalesView.xaml.cs` 59-66 (storeId null, so the central key).
- `Views/Sales/RefundAccountDialog.xaml.cs` 101-135 also reads and writes the memory, but its preselect (113-118) skips the scope check (`InScope`) that PaymentSplitDialog applies.
- Not covered (these are not the Payment & Save dialog, but are deposit pickers):
  - `ViewModels/SaleSettlementViewModel.cs` 94-108 (Receive due from Sales / Franchise / Sale Return reports) always seeds the store's cash drawer.
  - `ViewModels/SaleReturnViewModel.cs` 106-134 (legacy `SaleReturnWindow` opened from the Sales screen, `SalesView.xaml.cs` 311-322) uses `PickDefaultAccount` with no memory and loads accounts unscoped.

### 3.2 Design (gaps only)
- Extract the selection rule from `PaymentSplitDialog.SelectAccountOrFirst` into a pure, testable `Helpers/DepositAccountSelector.cs`: `Account? Pick(IReadOnlyList<Account> accounts, string? preferredId, string? storeId)`. It covers in-scope memory, then the store's own account, then a head-office non-`WEB-` account, then first. Move the logic unchanged; PaymentSplitDialog calls it.
- RefundAccountDialog uses `DepositAccountSelector.Pick` (adds the missing scope check).
- SaleSettlementViewModel: seed the first leg with `DepositAccountSelector.Pick(cashAccounts, DepositAccountPreferenceStore.Get(_accountStoreId).Cash, _accountStoreId)`. On a successful receive, call `DepositAccountPreferenceStore.Remember(...)` for the tender used (cash vs bank by `Account.IsCash`).
- Legacy SaleReturnViewModel: `PickDefaultAccount` uses the selector plus memory (storeId = the loaded sale's store if available, else null). Refactor nothing else.
- The memory stays per device per store scope per tender (cash vs UPI/bank). It is intentionally not per user: a drawer belongs to the store.
- `DepositAccountPreferenceStore` is reimplemented on top of `LocalJsonFileStore` with the SAME file path and JSON shape (backward compatible). Its public API is unchanged.

### 3.3 Acceptance
- On each of the 3 dialog usages, the cash/UPI combos preselect the account last used for that store and tender. A different store gets its own memory.
- The Receive-due dialog on reports preselects the remembered account.
- The refund dialog never preselects another store's drawer.

---

## 4. Offline / slow-internet cache for the firm list and Payment & Save accounts

### 4.1 Current state
- `StoreService.GetAllAsync()` (`Services/StoreService.cs` 18-22) throws on failure and has no CancellationToken.
- `CashBankService.GetAccountsAsync` (`Services/CashBankService.cs` 20-35) swallows every error and returns an empty list, so a caller cannot tell "offline" from "no accounts".
- `IWarehouseService.GetAsync()` has no CancellationToken.
- The `"POS"` HttpClient timeout is `ApiSettings:Timeout` (30 s) (`App.xaml.cs` 146-164). A dead link stalls the Sale Invoice init for 30 s on `LoadStoresAsync`.
- `ConnectivityService` exists (singleton, 4 s poll) but is not consulted by billing.

### 4.2 Design: layering (no duplication)

```
LocalJsonFileStore<TMap>            (generic: path, lock, atomic write, best-effort)
  ├── DepositAccountPreferenceStore (deposit-accounts.json)  : §3
  ├── FirmSelectionStore            (firm-selection.json)    : §2
  └── BillingLookupCache            (billing-lookup-cache.json): §4
UserScopeKey.For(user, apiHost)     (one key builder used by firm memory + cache)
```

- `Services/LocalStore/LocalJsonFileStore.cs`: a generic class, constructed with a file name under `%AppData%\PerfectWholesaler` (folder constant in `Constants/LocalStorePaths.cs`).
  - `T Read<T>() where T: new()` and `void Write<T>(T value)`.
  - It holds a process-wide lock per path and writes atomically (write `*.tmp`, then `File.Replace`/`Move`).
  - Every exception is swallowed: read returns `new T()`, write is a no-op.
- `Helpers/UserScopeKey.cs`: `For(UserInfo? u, string apiHost) => $"{apiHost}|{u.Username}|{u.Role}|{u.StoreId ?? "-"}"`, lower-cased. `apiHost` comes from `ApiSettings:BaseUrl` so dev and prod caches never mix.
- `Services/Interfaces/IBillingLookupCache.cs` plus `Services/BillingLookupCache.cs` (singleton):
  ```
  Task<LookupResult<List<Store>>>    GetStoresAsync();
  Task<LookupResult<Warehouse?>>     GetWarehouseAsync();
  Task<LookupResult<List<Account>>>  GetDepositAccountsAsync(string? storeId);
  record LookupResult<T>(T Value, bool FromCache, DateTime? CachedAtUtc);
  ```
  Policy (constants in `Constants/BillingCachePolicy.cs`): `LiveFetchTimeout = 4 s`, `MaxCacheAge = 30 days`.
  1. Start the live fetch through the existing services (new CT-aware overloads, below), racing a 4 s timeout.
  2. Live success: write the cache entry (`{savedAtUtc, payload}` under key `UserScopeKey|stores`, `|warehouse`, `|accounts:<storeId or central>`) and return it with `FromCache=false`.
  3. Timeout or exception: return the cache entry if it exists and is younger than MaxCacheAge (`FromCache=true`). Otherwise rethrow for stores/warehouse, or return an empty account list, which keeps the current dialog behaviour (method-only splits).
  4. On timeout the live task is NOT cancelled. If it completes later it still refreshes the cache in the background, and the result is ignored by the UI.
- New CT-aware service members. These are additive; existing signatures stay:
  - `IStoreService.GetAllAsync(CancellationToken ct)` (overload).
  - `IWarehouseService.GetAsync(CancellationToken ct)` (overload).
  - `ICashBankService.GetAccountsOrThrowAsync(string? storeId, CancellationToken ct)`, which propagates errors. The existing `GetAccountsAsync` stays as-is for every other caller.
- Who refreshes or uses the cache: ONLY Sale Invoice and Sale Return.
  - `SalesViewModel.LoadStoresAsync` (super admin): `GetStoresAsync()` replaces `_storeService.GetAllAsync()`.
  - `SaleReturnModuleViewModel.LoadScopeAsync`: `GetStoresAsync()` + `GetWarehouseAsync()`.
  - `PaymentSplitDialog` gets an optional constructor parameter `Func<string?, Task<List<Account>>>? accountLoader = null`. When null it uses `cashBankService.GetAccountsAsync` (franchise stays as today). `SalesView.xaml.cs` and `SaleReturnView.xaml.cs` pass `id => cache.GetDepositAccountsAsync(id).ContinueWith(...Value)` (or an async lambda). `RefundAccountDialog` gets the same optional loader, and SaleReturnView passes the cache loader.
  - When `FromCache` is true, the VM sets a status line: "Offline: firm list from cache (dd-MM hh:mm)". The dialog shows a small grey hint, "Accounts from offline cache".
- Nothing else is cached. There is no offline bill queue: saving still needs the server, and the existing errors stay.
- The scope cash-session gate and next-bill-no stay unchanged. They already degrade gracefully (the gate allows on transport error).

### 4.3 Edge cases
- First run while offline with no cache: same as today (Sales super admin: store list fails, so the existing error path runs; the dialog shows empty combos).
- A cached account that was deleted server-side: save may fail server-side. That is an acceptable, existing error path. The next online open refreshes the cache.
- A store user's cache never contains other stores, because the key includes the store and the server already scopes the list.
- The cache file is plain JSON with names and ids, no secrets.

### 4.4 Acceptance
- With the network unplugged (or the API host blackholed), opening Sale Invoice (super admin) shows the firm combo populated within about 5 s from cache. Payment & Save shows the cash and UPI accounts from cache with the remembered ones preselected (§3).
- Same for Sale Return (scope combo and collect dialog).
- Online: the cache file's `savedAtUtc` updates each time those screens open.
- No other screen reads `billing-lookup-cache.json`.

### 4.5 Files (WP-B covers §2, §3, §4)
Create:
- `Services/LocalStore/LocalJsonFileStore.cs`
- `Constants/LocalStorePaths.cs`
- `Helpers/UserScopeKey.cs`
- `Services/Preferences/FirmSelectionStore.cs` + `Services/Interfaces/IFirmSelectionStore.cs`
- `Constants/FirmSelectionScreens.cs`
- `Helpers/FirmSelectionResolver.cs`
- `Helpers/DepositAccountSelector.cs`
- `Services/Interfaces/IBillingLookupCache.cs`
- `Services/BillingLookupCache.cs`
- `Models/LookupResult.cs`
- `Constants/BillingCachePolicy.cs`
- Tests: `POS.Client.Tests/Billing/{DepositAccountSelectorTests,FirmSelectionResolverTests,BillingLookupCacheTests,LocalJsonFileStoreTests}.cs`

Modify:
- `Services/DepositAccountPreferenceStore.cs`
- `Services/StoreService.cs` + `Services/Interfaces/IStoreService.cs`
- `Services/WarehouseService.cs` + `IWarehouseService.cs`
- `Services/CashBankService.cs` + `ICashBankService.cs`
- `Views/Sales/PaymentSplitDialog.xaml(.cs)`
- `Views/Sales/RefundAccountDialog.xaml.cs`
- `ViewModels/SaleSettlementViewModel.cs`
- `ViewModels/SaleReturnViewModel.cs`
- `ViewModels/SalesViewModel.cs` (store-loading and save regions)
- `ViewModels/FranchiseSalesViewModel.cs` (LoadStoresAsync and save regions)
- `ViewModels/SaleReturnModuleViewModel.cs` (LoadScopeAsync, OnSelectedScopeChanged, save)
- `Views/Sales/SalesView.xaml.cs`
- `Views/Sales/SaleReturnView.xaml(.cs)`
- **`App.xaml.cs`** (sole owner: register `IFirmSelectionStore` and `IBillingLookupCache` as singletons; inject them into the three VMs via constructors)
- `POS.Client.Tests/ModuleRegistrationTests.cs` if it asserts registrations.

---

## 5. Staff attendance

### 5.1 Current state
- Server model `modules/staff/staff-attendance.model.ts`:
  - statuses `present | absent | half_day | leave | holiday | week_off`;
  - unique index `{businessId, staffId, date}`;
  - `date` is the IST day at UTC midnight (`istDateOnly`);
  - `recordedBy` is required;
  - there is no `mongoose.models` guard.
- Staff model `modules/staff/staff.model.ts`: `status active|inactive|terminated`, `joiningDate` (nullable), `storeId`, `createdBy`. There is NO weekly-off configuration and no holiday calendar in the schema.
- Cron: BullMQ repeatable job in `core/queue/workers/staff-attendance.worker.ts`. Queue `QUEUE_NAMES.STAFF_ATTENDANCE_AUTO_CLOSE`, job `auto-checkout`, pattern `0 0 * * *`, tz `Asia/Kolkata`, started from `server.ts` 53. It calls `StaffService.autoCloseOpenAttendance()` (`staff.service.ts` 419-439).
- Salary preview: `StaffService.computeSalary` (`staff.service.ts` 481-577) already loads every attendance row in `[periodStart, asOf]` but returns only counts (`days`). Unmarked days produce the warning "N day(s) without attendance are paid as working days".
- Desktop preview: `Views/Staff/StaffSalaryView.xaml` 147-183. The days line is `SalaryPreview.DaysLabel` (`Models/StaffModels.cs` 238-239).
- Attendance list: `GET /staff/attendance/list?staffId&startDate&endDate&storeId&status&page&limit` (`staff.routes.ts` 48-51, controller 160-192; `limit` max 100). Managers and super admin see any range; non-managers see only themselves for today. Server-side store scope is enforced via `req.user.storeId`.
- Desktop attendance screen: `Views/Staff/StaffAttendanceView.xaml` grid 131-156 (record rows: Date, Staff, Status, In, Out, Worked, Actions) and `ViewModels/StaffAttendanceViewModel.cs`. `IStaffService.GetAttendanceAsync(...)` already supports staffId + date range.

### 5.2 Design

**5a. Day list in the salary preview (server + desktop)**
- Engine, a pure function in `staff-payroll.engine.ts`:
  `buildDayStatuses(records: {date: Date; status: AttendanceStatus}[], from: Date, to: Date, joiningDate: Date | null): DayStatus[]`
  with `DayStatus = { date: 'YYYY-MM-DD'; status: AttendanceStatus | 'unmarked' | 'not_joined' }`. It covers every day from..to inclusive.
- `computeSalary` adds `days.list: DayStatus[]` (built from the already-loaded `attendance`, `periodStart`, `asOf`, `staff.joiningDate`). No extra query. `SalaryComputation.days` type is extended. `generateSalary` must not persist `list`: verify it does not spread `days` into the salary document, and strip it there if it does.
- Desktop:
  - `Models/StaffModels.cs` adds `SalaryPreviewDays.List` (`List<AttendanceDayDto>` with `date`, `status`) and `[JsonIgnore] IReadOnlyList<AttendanceDayCell> Cells`.
  - The preview card shows a WrapPanel of small chips (day number on top, code below, coloured) under the counts line, plus a tooltip with the full date and label.
  - Chip template and colours come from the shared `Views/Staff/AttendanceDayResources.xaml` (used again by 5c).

**5b. Auto-absent cron (server)**
- New constants file `modules/staff/staff-attendance.constants.ts`:
  - `AUTO_ABSENT_JOB = 'auto-absent'`
  - `AUTO_ABSENT_CRON = '15 0 * * *'` (00:15 IST)
  - `AUTO_ABSENT_JOB_ID = 'staff-attendance-auto-absent-singleton'`
  - `AUTO_ABSENT_LOOKBACK_DAYS = 3`
  - `AUTO_ABSENT_NOTE = 'Auto-marked absent (no attendance recorded)'`
- `StaffService.markMissingAttendanceAbsent(opts?: { from?: Date; to?: Date; dryRun?: boolean }): Promise<{ days: string[]; created: number; skipped: number }>`
  - Default range: `to` = IST yesterday (`istDateOnly() - 1 day`), `from` = `to - (LOOKBACK-1)` days. The lookback catches up days missed while the server was down.
  - For each day D (date-only):
    - Candidate staff: `status: 'active'`, `effectiveStart <= D`, where `effectiveStart = toDateOnly(joiningDate ?? createdAt)`. Across all businesses and per store (the row copies `staff.storeId`).
    - One `bulkWrite` of `updateOne` with filter `{businessId, staffId, date: D}`, `update: { $setOnInsert: { businessId, staffId, storeId, date: D, status: 'absent', checkInAt: null, checkOutAt: null, workedMinutes: 0, overtimeMinutes: 0, notes: AUTO_ABSENT_NOTE, recordedBy: staff.createdBy } }`, `upsert: true`.
    - `$setOnInsert` plus the unique index make it idempotent and race-safe, and it never overwrites present/half/leave/holiday/week_off rows.
    - `created = result.upsertedCount`.
  - Never touch today or future days.
  - In dry run, count candidates without existing rows and write nothing.
- Worker: in `startStaffAttendanceWorker`, handle `job.name === AUTO_ABSENT_JOB` → `StaffService.markMissingAttendanceAbsent()`, and schedule a second repeatable job on the SAME queue with `repeat: { pattern: AUTO_ABSENT_CRON, tz: 'Asia/Kolkata' }`, the jobId above and the same removeOn settings. The queue name stays the same: it is a generic attendance queue despite its name; add a comment.
- Weekly off / holidays / leave: the schema has no weekly-off or holiday config, so the default is that any unmarked past day becomes absent. Existing `leave/holiday/week_off` rows are respected (never overwritten). Admins can still re-mark an auto-absent day: `markAttendance` upserts with `$set`, so it overrides.
- One-off backfill script `src/scripts/backfill-absent-attendance.ts`:
  - `--from YYYY-MM-DD --to YYYY-MM-DD [--apply]`. Dry run is the default.
  - It reuses `markMissingAttendanceAbsent`.
  - Connect pattern copied from `scripts/check-cash-session-dupes.ts` (DNS_SERVERS handling, `autoIndex:false`).
  - package.json: `"backfill:absent-attendance": "tsx src/scripts/backfill-absent-attendance.ts"`.
- Add the `mongoose.models.StaffAttendance ||` guard to `staff-attendance.model.ts` (the script imports it).
- No index change, so no sync:indexes needed for this item.

**5c. Monthly attendance matrix window (desktop)**
- Endpoint: reuse the existing `GET /staff/attendance/list?staffId=<id>&startDate=<yyyy-MM-01>&endDate=<yyyy-MM-last>&limit=31`. No new endpoint. Server scope and role rules already apply.
- New `ViewModels/StaffAttendanceMonthViewModel.cs`:
  - Built with `IStaffService` and the `Staff` row object (from `StaffAttendanceViewModel`'s loaded staff list, which carries `JoiningDate`).
  - Props: `SelectedMonth` (DateTime, first of month), `MonthOptions` (last 12 months + current), `Rows` (`ObservableCollection<AttendanceMatrixRow>`; one row today, but designed for many), `DayHeaders` (1..N with weekday initial), `IsLoading`, `Error`, and summary counts (P/A/H/L/Off/Unmarked) for the month.
  - Commands: `PrevMonth`, `NextMonth` (next is disabled past the current month), `Refresh`.
  - Classification uses the shared `Helpers/AttendanceDayCodes.cs`: status → code, label and brush key.
    - present=P, absent=A, half_day=H, leave=L, holiday=HO, week_off=WO, unmarked=– (past day without a record), not_joined=· (before joining), future=blank.
    - The same mapping is used by the 5a chips; keep a single source.
- New `Views/Staff/StaffAttendanceMonthWindow.xaml(.cs)`:
  - Header: staff name, code, store, and the month picker with ◀ ▶.
  - The matrix is a DataGrid whose columns are generated in code-behind when `DayHeaders` changes. Column 0 is "Staff" (name, frozen). Columns 1..N are 28 to 31 by month, ~30 px wide each. Header text is rotated: `LayoutTransform RotateTransform -90`, showing `dd ddd`, e.g. "05 Fri".
  - Cells: a centred code on a coloured background from `AttendanceDayResources.xaml`. Tooltip: full date + label + in/out times when present.
  - A legend strip and a counts summary below. Esc closes.
- `StaffAttendanceView.xaml` Actions column (144-154): add a "📅" button (ToolTip "Monthly attendance") bound to `DataContext.OpenMonthViewCommand` with `CommandParameter={Binding}` (the record row; the VM resolves the `Staff` by `StaffRef.Id` from its staff list). Visible to users with attendance READ. The server limits non-managers to their own records anyway.
- `StaffAttendanceViewModel` raises `event Action<StaffAttendanceMonthViewModel> MonthViewRequested`, and the view code-behind opens the window owned by the main window.

### 5.3 Files
WP-D (server):
- `modules/staff/staff-payroll.engine.ts`
- `modules/staff/staff.service.ts` (computeSalary + new method only)
- `modules/staff/staff-attendance.model.ts` (guard)
- new `modules/staff/staff-attendance.constants.ts`
- `core/queue/workers/staff-attendance.worker.ts`
- new `scripts/backfill-absent-attendance.ts`
- `package.json` (owner of this file; WP-H appends its script line afterwards)
- tests `tests/unit/modules/staff/{build-day-statuses,mark-missing-absent}.test.ts`

WP-E (desktop):
- `Models/StaffModels.cs`
- `Views/Staff/StaffSalaryView.xaml`
- new `Views/Staff/AttendanceDayResources.xaml`
- new `Helpers/AttendanceDayCodes.cs`
- new `Models/AttendanceMatrix.cs` (`AttendanceDayCell`, `AttendanceMatrixRow`)
- new `ViewModels/StaffAttendanceMonthViewModel.cs`
- new `Views/Staff/StaffAttendanceMonthWindow.xaml(.cs)`
- `Views/Staff/StaffAttendanceView.xaml(.cs)`
- `ViewModels/StaffAttendanceViewModel.cs`
- tests `POS.Client.Tests/Staff/AttendanceDayCodesTests.cs`

### 5.4 Edge cases
- Staff joined mid-month: days before joining show `·` and are never auto-absented.
- Inactive or terminated staff: not auto-absented. Their historic rows still show in the matrix.
- Server restarted at 00:10: the job still fires at 00:15, and the lookback also covers missed days.
- Running twice: 0 created the second time.
- Timezone: all dates go through `istDateOnly`/`istYmd`. On the desktop, compare on the `yyyy-MM-dd` prefix of `date`, never local DateTime conversion.
- A month with 28/29/30/31 days: the column count follows `DateTime.DaysInMonth`.
- Salary impact: auto-absent rows are deducted by the existing engine (absent counts). This is intended ("no mark = absent").

### 5.5 Acceptance
- The preview shows per-day chips matching the counts. The unmarked count equals the number of `–` chips.
- After 00:15 IST, every active staff with no row for yesterday has an `absent` row with the auto note. Present/leave/holiday rows are untouched. A rerun creates nothing.
- The 📅 button opens the month matrix. Switching months reloads. Headers are vertical. Cells are colour-coded P/A/H/L/HO/WO.

---

## 6. Audit log readability

### 6.1 Current state
- Desktop grid `Views/Reports/AuditLogView.xaml` 111-145. Columns have fixed narrow widths: Action 120, Ref No 95, Category 85, Summary `*`, all `DataGridTextColumn` with no trimming or tooltip. The raw `Action` enum (e.g. `USER_ROLE_CHANGED`) is shown.
- The detail pane is column width 380 (99-103):
  - Changes DataGrid: Field 95, Before/After `*`, RowHeight 26, no wrapping (227-258).
  - Metadata ItemsControl: `{Binding Value}` of `Dictionary<string, object>` (JsonElement ToString, raw JSON) (261-285).
  - Header shows the raw `SelectedDetail.Action` (194).
- `Models/AuditLog.cs` `AuditChange.FormatValue` (49-65) returns `GetRawText()` for objects and arrays.
- **Server root cause of the `{ _id: new ObjectId('6ae0...') ... }` text:**
  - `modules/users/user.service.ts` 120 and 127-129 build changes with `idKey(user.roleId)`. `idKey` (`modules/audit-logs/audit-admin-hooks.ts` 135) is `String(v)`.
  - `user.roleId` (and `storeId`) is a POPULATED mongoose document there. `String(doc)` gives the util.inspect text, which is stored as the before value.
  - The same bug makes the comparison populated-vs-unpopulated always differ, so `USER_ROLE_CHANGED` is logged even when the role did not change.
  - `buildFieldChanges` in `audit-hooks.ts` 166 has the same `String(v)` on objects.
- Server already exposes action labels: `GET` audit meta returns `actions[{value,label,category}]` (desktop `AuditMetaResponse`, loaded in `AuditLogViewModel` 130). The `auditActionLabel` humanizer is in `audit-log.service.ts`.

### 6.2 Design
Server (WP-F-server):
- `audit-admin-hooks.ts`: `idKey(v)` returns `String(v._id)` when `v` is an object with `_id` (a populated doc or lean object), else the current behaviour. Add `refDisplay(v): { id: string; name: string } | null`, which reads `_id` plus the first of `name | label | billNo | username`.
- `user.service.ts` updateUser:
  - Compare with `idKey` (now id-based).
  - Log before/after as `{ id, name }`. The before name comes from the populated `user.roleId.name` / `user.storeId.name`. The after name: populate on `updated` if the repository supports it, else one `RoleModel.findById(...).select('name').lean()` / `StoreModel` lookup, only when the id changed.
  - `sanitizeAuditValue` will JSON-stringify the object, e.g. `{"id":"6ae0…","name":"Manager"}`.
- `audit-hooks.ts` `buildFieldChanges.norm`: for objects with `_id`, use `refDisplay`; for other plain objects, `JSON.stringify(toPlainDoc(v))`. Never `String(obj)`.
- Tests: extend `tests/unit/modules/audit-logs/audit-admin-hooks.test.ts` and `audit-hooks.test.ts` (populated doc → id key; refDisplay; no "new ObjectId(" in output).
- No schema change. Existing bad rows are rendered by the desktop legacy parser below.

Desktop (WP-F-desktop):
- New `Helpers/AuditValueFormatter.cs` (pure, unit-tested): `string Format(object? value)`. Rules, in order:
  - null or empty → "—".
  - A string that parses as JSON: an object with `name`/`label`/`billNo`/`username` → that text (plus `refNo` if present). Other objects → indented `key: value` lines (recursive, depth 3). Arrays → one `• item` per line.
  - A legacy util.inspect string (contains `new ObjectId('`): regex out `name: '([^']*)'` → name, else `ObjectId('([0-9a-f]{24})')` → `…` + last 6 hex.
  - A bare 24-hex id → `…` + last 6 (full id in tooltip).
  - An ISO datetime string → local `dd-MM-yyyy hh:mm tt`.
  - true/false → Yes/No. Numbers → as is.
  - Also `FormatMeta(Dictionary<string, object>?) → IReadOnlyList<KeyValuePair<string,string>>`, with keys humanized (camelCase → "Camel case").
- `Models/AuditLog.cs`:
  - `AuditChange.BeforeDisplay/AfterDisplay` delegate to `AuditValueFormatter`. Add `FieldLabel` (humanized field, e.g. `roleId` → "Role", `storeId` → "Store"; map in `Constants/AuditFieldLabels.cs`).
  - `AuditLogListItem` gets a settable `[JsonIgnore] string ActionLabel`.
  - `AuditLogDetail` gets `[JsonIgnore] string ActionLabel` and `[JsonIgnore] IReadOnlyList<KeyValuePair<string,string>> MetaDisplay`.
- `AuditLogViewModel`: after loading rows and detail, set `ActionLabel` from the `_meta.Actions` value→label map. The fallback humanizes the enum (`USER_ROLE_CHANGED` → "User role changed"), using a shared `Helpers/TextHumanizer.cs`.
- `AuditLogView.xaml`:
  - Grid columns become Time 130, User 110, Role 90, Store 120, Category 90, Action (`ActionLabel`) 160, Entity 90, Ref No 120, Summary `*` MinWidth 220, Amount 95.
  - Every text column gets an ElementStyle with `TextTrimming=CharacterEllipsis` and `ToolTip={Binding <same>}`. Summary uses a template column with `TextWrapping=Wrap` and MaxHeight 36 (2 lines), RowHeight auto with MinRowHeight 28, and a full-text tooltip.
  - Detail pane default width 460 (MinWidth 320, still resizable by the splitter). Header shows `ActionLabel`.
  - Changes grid uses template columns with wrapping TextBlocks: Field (`FieldLabel`, 110), Before `*`, After `*`. Rows auto-height, `ToolTip` with the raw value, `IsReadOnly`. The before cell is struck-through grey when modified.
  - Metadata: ItemsControl over `MetaDisplay`, key column 130, value wrapping, `TextBlock` selectable via read-only TextBox styled as text so users can copy.
  - Source line wraps.

### 6.3 Files
WP-F-server:
- `modules/audit-logs/audit-admin-hooks.ts`
- `modules/audit-logs/audit-hooks.ts`
- `modules/users/user.service.ts` (updateUser audit block only)
- the 2 test files above

WP-F-desktop:
- new `Helpers/AuditValueFormatter.cs`, `Helpers/TextHumanizer.cs`, `Constants/AuditFieldLabels.cs`
- `Models/AuditLog.cs`
- `ViewModels/Reports/AuditLogViewModel.cs`
- `Views/Reports/AuditLogView.xaml`
- tests `POS.Client.Tests/Audit/AuditValueFormatterTests.cs`

### 6.4 Acceptance
- No visible "new ObjectId(" or raw `{"_id":...}` anywhere in the audit screen, for old rows (legacy parser) and new rows.
- A role change shows `Role: Cashier → Manager`.
- Action column reads "User role changed". Long Ref No and Summary are ellipsized with full tooltips. Nothing is clipped in the detail pane; text wraps.
- Saving a user without changing role or store no longer writes a `USER_ROLE_CHANGED` entry.

---

## 7. No duplicate auto-created "Cash in Hand" accounts

### 7.1 Current state and root causes
- The single auto-create path is `CashBankPostingService.ensureCashAccount` (`modules/cash-bank/cash-bank.posting.service.ts` 58-91). Callers:
  - `resolveAccountForMethod` (108), used by `postPaymentLeg` and all sale/purchase/return/expense/salary/advance postings (16 call sites);
  - `CashSessionService.resolveSessionAccount` (`modules/cash-sessions/cash-session.service.ts` 237).
- Lookup order: `findSystemCashAccount` (`cash-bank.repository.ts` 50-57; `{businessId, storeId, isSystem:true}`, ignores isActive), then `findActiveCashAccountForScope` (65-73, oldest active CASH in exact scope), then `createAccount` with `isSystem:true`, and on error a re-query.
- Schema `account.model.ts` 72-76 already declares a partial unique index `{businessId, storeId, isSystem}` where `isSystem:true`. Scope: accounts have only `storeId`. Warehouse, central and company all map to `storeId: null` (one business-level drawer).
- No other auto-creator exists:
  - `developer.service.ts` `isSystem:true` lines are Roles;
  - `seed-erp.ts` 371-395 creates only bank/UPI via `CashBankService.createAccount` (isSystem false);
  - the e-commerce server creates no accounts;
  - store creation (`modules/stores/store.service.ts` 18-26) creates none;
  - the desktop never auto-creates (`Views/Cash/AccountWindow` is manual).
- Why duplicates appear:
  1. **The index is probably missing in prod.** `autoIndex` is off, so unless `sync:indexes` ran after the index was added, nothing stops two concurrent first-postings for a store (e.g. a session open plus the first sale, or two counters) from both missing the find and both inserting.
  2. **Transactions.** When called with the caller's `session`, the find runs on the transaction snapshot and cannot see a concurrent uncommitted insert. With the index present the loser gets E11000, which aborts the transaction, so the catch's re-query on the aborted session throws and the sale fails instead of reusing the account.
  3. **Scope key mismatch.** If any caller passes `storeId` as `undefined`, Mongoose strips it from the filter. `findOne({businessId, isSystem:true})` then matches ANY store's drawer (wrong drawer), while create stores `null`. Also, string vs ObjectId ids must be normalized.
  4. **Name variants / manual duplicates.** `CashBankService.createAccount` (`cash-bank.service.ts` 68-110) lets a user create another CASH account named "Cash in Hand" (or "cash in hand ") in the same scope. It is not system, so it looks like a duplicate.

### 7.2 Design
- `ensureCashAccount(businessId, storeId, createdBy, session?)`:
  - Normalize first: `const scopeStoreId = storeId ? new Types.ObjectId(String(storeId)) : null;`. Use it in every query.
  - Step 1: `findSystemCashAccount` (unchanged semantics, normalized key).
  - Step 2: active user drawer (unchanged).
  - Step 3: atomic upsert instead of create: `AccountModel.findOneAndUpdate({ businessId, storeId: scopeStoreId, isSystem: true }, { $setOnInsert: { type: CASH, name: CASH_IN_HAND_ACCOUNT_NAME, openingBalance: 0, openingDate: now, currentBalance: 0, isActive: true, createdBy } }, { upsert: true, new: true, session })`. Add a repository method `upsertSystemCashAccount`.
  - On E11000 (`code === 11000`) with no session, re-find and return. With a session, rethrow, so the caller's transaction retry or the user retry finds the now-existing account.
- **Eager creation so the lazy path almost never runs inside a transaction:**
  - `StoreService.createStore(businessId, input, createdBy?)` calls `CashBankPostingService.ensureCashAccount(businessId, store._id, createdBy)` after the store is created, with no session and best-effort (log on failure). The controller passes `req.user.userId`. Update `store.controller.ts` accordingly.
  - The detection script's `--ensure-missing` flag creates the system drawer for every active store and for the central scope where missing.
- Name guard in `CashBankService.createAccount`: if `type === CASH`, and the normalized name (trim, collapse spaces, lower-case) equals the normalized `CASH_IN_HAND_ACCOUNT_NAME`, and an active CASH account with that normalized name or a system account already exists in the same scope, throw `AppError.conflict('A Cash in Hand account already exists for this store', ERROR_CODES.CASH_BANK_DUPLICATE_CASH_ACCOUNT)` (new code in `core/errors`). Other cash drawer names stay allowed.
- Boot-time guard: new `modules/cash-bank/cash-bank.index-check.ts` exports `verifyCashAccountIndexes()`. It calls `AccountModel.listIndexes()` and logs ERROR "Account system-cash unique index missing: run check:cash-account-dupes then sync:indexes" if the partial unique index is absent. It is called once from `server.ts` after the DB connects, and is non-fatal.
- Add the guard `mongoose.models.Account || model(...)` to `account.model.ts`.
- One-off script `src/scripts/check-cash-account-dupes.ts` (package.json `"check:cash-account-dupes": "tsx src/scripts/check-cash-account-dupes.ts"`). Connect pattern from `check-cash-session-dupes.ts`.
  - **Report (default, read-only).** Group `type: 'cash'` accounts by `(businessId, storeId ?? null)` where `isSystem:true` OR normalized name equals "cash in hand". Print each group with count > 1: id, name, isSystem, isActive, currentBalance, createdAt, and the referencing txn count. Also list scopes with more than one `isSystem:true` row; these block the unique index build. Exit code 0.
  - **`--apply` (merge).** For each group, one transaction per group:
    1. Keeper = the oldest by `createdAt`.
    2. Re-point every reference from each extra to the keeper with `updateMany`:
       - `AccountTransaction.accountId`
       - `AccountTransaction.counterAccountId`
       - `CashSession.accountId`
       - `CashAdvance.accountId`
       - `ExpenseSettlement.cashBankAccountId`
       - `OtherIncome.accountId`
       - `PaymentOrder.accountId`
       - `Return.settlement.accountId`
       - `Return.settlement.collectSplits.$[].accountId` (arrayFilters)

       Before running, the implementer re-greps `ref: 'Account'` and `accountId` in `src/modules/**/*.model.ts` and adds any new field.
    3. Recompute the keeper's ledger: sort all keeper transactions by `(date, createdAt, _id)`, rewrite `balanceAfter` as a running sum of `received - paid`, and set `keeper.currentBalance` to the final running value. Log a warning if it differs from the sum of the pre-merge balances by more than 0.01.
    4. Soft-delete the extras: `isActive:false`, `isSystem:false`, `notes += ' [merged into <keeperId> on <date> by check-cash-account-dupes]'`, `currentBalance: 0`.
    5. If any extra was `isSystem` and the keeper was not, set `keeper.isSystem = true` after step 4, so the partial unique index stays valid.
  - **`--ensure-missing`** (optional, combinable with `--apply`): eager-create missing system drawers via `ensureCashAccount`.
  - Prints a summary. Without `--apply` it never writes.
- Deploy order (write into the PR description):
  1. `npm run check:cash-account-dupes` (review)
  2. `npm run check:cash-account-dupes -- --apply`
  3. `npm run sync:indexes`
  4. Confirm the boot log shows no index warning.

### 7.3 Files (WP-H, server only)
Modify:
- `modules/cash-bank/cash-bank.posting.service.ts` (ensureCashAccount)
- `modules/cash-bank/cash-bank.repository.ts`
- `modules/cash-bank/cash-bank.service.ts` (createAccount guard)
- `modules/cash-bank/account.model.ts` (guard)
- `modules/stores/store.service.ts`, `modules/stores/store.controller.ts`
- `core/errors` (error code file)
- `server.ts` (one call)
- `package.json` (append one script line AFTER WP-D)

Create:
- `modules/cash-bank/cash-bank.index-check.ts`
- `scripts/check-cash-account-dupes.ts`
- tests `tests/unit/modules/cash-bank/{ensure-cash-account,cash-account-name-guard}.test.ts`

The desktop needs no change.

### 7.4 Acceptance
- 20 parallel `ensureCashAccount` calls for a fresh store (test with an in-memory or mocked repository and a unique-violation simulation) return the same account id.
- Creating a manual "cash in hand" in a scope that has one returns 409.
- The script's report mode lists duplicates and writes nothing. Apply mode leaves one active drawer per scope, with the summed balance and a consistent statement.
- After sync:indexes, the boot check is silent.

---

## 8. Single reusable scope picker (replace Scope + Store pair)

### 8.1 Current state
- The pair lives in ONE place:
  - `ViewModels/Reports/ReportListViewModel.cs`: `ScopeOptions` 102-109 = Entire Company `company`, Warehouse `warehouse`, All Stores `all_stores`, Franchise Stores `franchise`, Individual Store `store`; `SelectedScope` 110; store list `Stores`/`SelectedStore` 93-96; `OnSelectedScopeChanged` 116-121; `LoadStoreScopeAsync` 422-457; `EffectiveStoreId` 460-463; `BuildQuery` 466-481 (`Scope`, `StoreId`); export and share 289-366; `ClearFiltersAsync` 545-546.
  - `Views/Reports/ReportFilterBar.xaml` 57-86 holds the "Scope" combo, the "Store" combo and the "Store (scoped)" locked badge.
- Screens using it with `SupportsScope => true` (scope + store pair):
  - `DayBookReportViewModel` 51
  - `ProfitReportViewModel` 38
  - `InventoryReportViewModel` 49
  - `ProductSalesReportViewModel` 21
  - `ProductPurchaseReportViewModel` 21
  - `TransferReportViewModel` 21
  - `FranchiseAnalyticsReportViewModel` 21
  - `WhatsAppUsageViewModel` 30
- Other `ReportFilterBar` users (Sales, Purchase, Franchise, Sale Return, Salesperson, Reorder, GST Recon, Audit reports) have `SupportsScope=false`: only the "All Stores + each store" Store combo or the locked badge.
- Not affected (they have a single store combo already, no scope pair):
  - `ScopedPagedListViewModel` (Other Income, Inventory Loss, Stock Audit, Branch Requests)
  - `CashBankViewModel`
  - `DashboardViewModel`
  - `GstReportViewModel` (its own GSTIN scope choice)
  - `SaleReturnModuleViewModel` (billing scope)
- Latent bug: picking Individual Store, then switching scope to Warehouse, leaves `SelectedStore` set. `EffectiveStoreId` then still sends that storeId.
- Server: `modules/reports/report-scope.util.ts` 9 has `ReportScope = 'warehouse' | 'store' | 'franchise' | 'all_stores' | 'company'`; `franchise` (101-106) filters `storeType:'franchise'`. Validations (e.g. `sale-return-report.validation.ts` 29) accept `franchise`. **Leave all server support as is.**
- The desktop persists no scope choice (no saved selection to migrate). Defaults are `ScopeOptions.FirstOrDefault()` = company.

### 8.2 Design
- New `Models/ScopePickerOption.cs`:
  ```
  public enum ScopePickerKind { Company, Warehouse, AllStores, Header, Store }
  public sealed class ScopePickerOption {
    ScopePickerKind Kind; string Label; string ScopeValue; string? StoreId; bool IsSelectable => Kind != Header;
  }
  ```
- New `Constants/ReportScopes.cs`:
  - `Company="company"`, `Warehouse="warehouse"`, `AllStores="all_stores"`, `Store="store"`, `Franchise="franchise"`. The Franchise constant is kept for server compatibility only and is not offered in the UI.
  - `static string Normalize(string? v)`: `franchise` → `all_stores`, null → `company`.
- New pure builder `Helpers/ScopePickerOptionsBuilder.cs`: `Build(IEnumerable<StoreOption> stores, bool includeAggregateScopes)`.
  - Scope-aware (super admin): Entire Company, Warehouse, All Stores, then a header "— Stores —", then one option per store (`Kind=Store`, `ScopeValue="store"`, `StoreId=id`, label = store name).
  - Non-scope list reports (super admin): All Stores + each store (no company/warehouse). This keeps today's semantics of the legacy Store combo while using the same control.
- `ReportListViewModel` changes, keeping the VM-facing output unchanged:
  - Add `ObservableCollection<ScopePickerOption> ScopePickerOptions` and `[ObservableProperty] ScopePickerOption? _selectedScopePick`.
  - `OnSelectedScopePickChanged(v)`: ignore headers (revert to the previous selection). Set `SelectedScope = ScopeOptions.First(o => o.Value == ReportScopes.Normalize(v.ScopeValue))`. Set `SelectedStore = v.Kind == Store ? Stores.First(s => s.Id == v.StoreId) : Stores[0] /* "All Stores" = empty id */`. This fixes the latent bug.
  - `ScopeOptions` stays (internal source of truth for `SelectedScope`) but drops "Franchise Stores" and "Individual Store" from the visible list. Keep `store` as a value so `SelectedScope?.Value == "store"` logic in export and share still works. `SelectedScope`, `SelectedStore`, `EffectiveStoreId`, `BuildQuery`, export labels and share payload are unchanged.
  - `LoadStoreScopeAsync` builds `ScopePickerOptions` after stores load and selects the first option.
  - `ShowScopeFilter` → rename to the computed `ShowScopePicker = Permissions.IsSuperAdmin && ScopePickerOptions.Count > 1`. `ShowStoreFilter` is retired from XAML; keep the property only if other code reads it (grep: only ReportListViewModel and ReportFilterBar). Locked badge visibility = `!ShowScopePicker`.
  - `ClearFiltersAsync` → `SelectedScopePick = ScopePickerOptions.First(o => o.IsSelectable)`.
  - Any code path that sets `SelectedScope` to `franchise` (none today) goes through `Normalize`.
- `Views/Reports/ReportFilterBar.xaml`:
  - Replace the three StackPanels (57-86) with ONE "Scope" ComboBox: `ItemsSource=ScopePickerOptions`, `SelectedItem=SelectedScopePick`, Width 200.
  - Its ItemContainerStyle is a DataTrigger on `Kind=Header` → `IsEnabled=False`, bold grey text, top border (a separator look). Store options get a left indent.
  - Plus the existing locked badge (label "Store") for scoped users.
  - Optionally move the combo into a tiny reusable `Views/Reports/ScopePickerControl.xaml` UserControl (DataContext-inherited, no own VM) so non-report screens can adopt it later. The filter bar hosts it.
- RBAC:
  - A store-scoped user gets no picker, only the locked badge with their store (server enforces scope as today).
  - A super admin sees all options.
  - If only one selectable option exists, hide the picker and show the badge.

### 8.3 Files (WP-G, desktop)
- Create: `Models/ScopePickerOption.cs`, `Constants/ReportScopes.cs`, `Helpers/ScopePickerOptionsBuilder.cs`, optional `Views/Reports/ScopePickerControl.xaml(.cs)`, tests `POS.Client.Tests/Reports/ScopePickerOptionsBuilderTests.cs`.
- Modify: `ViewModels/Reports/ReportListViewModel.cs`, `Views/Reports/ReportFilterBar.xaml(.cs)`.
- No report subclass, query builder or server file changes. If a subclass references `ShowStoreFilter` or `ScopeOptions` (grep found none), adapt it minimally.

### 8.4 Acceptance
- Every report with the filter bar shows one Scope combo: Entire Company, Warehouse, All Stores, "— Stores —", then each store.
- Choosing a store sends `scope=store&storeId=<id>`. Choosing Warehouse sends `scope=warehouse` with NO storeId, even after a store was picked earlier.
- "Franchise Stores" no longer appears. Server endpoints still accept `franchise`.
- Store users see only the locked store badge.
- Export and WhatsApp share labels read the same as before.

---

## 9. Work packages, file ownership, order

| WP | Repo | Scope | Exclusive files (summary; full lists in each section) | Depends on |
|---|---|---|---|---|
| **WP-D** | server | §5a engine + preview list, §5b cron + backfill script | `modules/staff/*` (engine, service, attendance model, new constants), `core/queue/workers/staff-attendance.worker.ts`, `scripts/backfill-absent-attendance.ts`, **`package.json` (owner)** | none |
| **WP-H** | server | §7 cash-account dedupe | `modules/cash-bank/*` (posting service, repository, service, account model, new index-check), `modules/stores/store.service.ts` + controller, `core/errors` code file, **`server.ts` (owner)**, `scripts/check-cash-account-dupes.ts`; appends to `package.json` after WP-D | after WP-D for package.json only |
| **WP-F1** | server | §6 audit value fix | `modules/audit-logs/audit-admin-hooks.ts`, `audit-hooks.ts`, `modules/users/user.service.ts`, audit tests | none |
| **WP-A** | desktop | §1 read-only bills | BillDetail window, models, mappers, BillLifecycle, converter; the 5 today-panel views and code-behinds; LoadSale/LoadPurchase/ViewReturn regions in 5 VMs | none |
| **WP-B** | desktop | §2 firm memory, §3 deposit gaps, §4 offline cache | LocalJsonFileStore, preference stores, BillingLookupCache, service overloads, PaymentSplitDialog, RefundAccountDialog, SaleSettlementViewModel, SaleReturnViewModel, store/scope/save regions of SalesViewModel / FranchiseSalesViewModel / SaleReturnModuleViewModel, SalesView.xaml.cs, SaleReturnView.xaml(.cs), **`App.xaml.cs` (sole owner)**, ModuleRegistrationTests | **after WP-A** (shares SalesViewModel, FranchiseSalesViewModel, SaleReturnModuleViewModel, SalesView.xaml.cs, SaleReturnView.xaml(.cs)) |
| **WP-E** | desktop | §5a chips, §5c month matrix | StaffModels.cs, StaffSalaryView.xaml, attendance resources, codes, matrix VM and window, StaffAttendanceView, StaffAttendanceViewModel | API contract from WP-D (`days.list`); can be coded in parallel against §5.2 |
| **WP-F2** | desktop | §6 audit UI | AuditValueFormatter, TextHumanizer, AuditFieldLabels, `Models/AuditLog.cs`, `AuditLogViewModel.cs`, `AuditLogView.xaml` | none (legacy parser covers old rows) |
| **WP-G** | desktop | §8 single scope picker | `ReportListViewModel.cs`, `ReportFilterBar.xaml(.cs)`, new ScopePicker model, constants, builder, control | none. Disjoint from WP-F2: AuditLogViewModel derives from ReportListViewModel but WP-F2 does not edit the base or the filter bar. |

Shared-file rules:
- `App.xaml.cs` is owned by WP-B only. WP-A/E/F2/G add no DI registrations; new VMs and windows are constructed with existing injected services.
- `package.json` (server): WP-D first, then WP-H appends.
- `server.ts`: WP-H only. WP-D needs no change; the worker is already started.
- `POS.Client.csproj`: SDK-style globbing, so no edits are expected. If a package edits it, coordinate.

Recommended order:
1. In parallel: WP-D, WP-H, WP-F1 (server); WP-A, WP-E, WP-F2, WP-G (desktop).
2. Then WP-B, after WP-A merges, because they share files.
3. Then `dotnet build` the solution plus `dotnet test POS.Client.Tests`; server `npm run build`, `npm run lint`, `npm test`.
4. `graphify update .` from the workspace root.
5. winapp smoke: today panels ×5, firm memory, offline cache (disable the network adapter), salary preview chips, month matrix, audit screen, a report scope picker.
6. Opus final review.

Deploy notes:
- WP-H: `check:cash-account-dupes` (report), then `--apply`, then **`npm run sync:indexes`**.
- WP-D: no index change. Optionally run `backfill:absent-attendance --from <payroll start> --to <yesterday>` (dry run first) if historic unmarked days should become absent.
- WP-F1/WP-G: none.

## 10. Defaults chosen (non-blocking; change only if the owner objects)
1. Weekly off and holidays: the schema has none, so the cron marks every unmarked past day of an active staff as absent, including Sundays. Existing `week_off/holiday/leave` rows are kept. A per-staff weekly-off field would be a separate feature.
2. The cron does not touch history before deploy except the 3-day lookback. Older gaps need the backfill script, run deliberately.
3. The eye on a saved Sale Invoice no longer loads it into the editor as a "fresh copy". That copy-bill shortcut goes away, as the requirement asks.
4. "Saved" = any status other than `draft`. Returns in `pending/approved` are treated as saved (trash hidden).
5. The offline cache uses a 4 s live timeout and accepts cache entries up to 30 days old.
6. The dedupe keeper is the oldest account (per the requirement), even if a newer one is the system account. The system flag is transferred to the keeper.
