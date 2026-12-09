# Warehouse Selling (Warehouse Sale) – Technical Spec

Status: architect spec, 2026-12-09. Scope: `perfect_wholesaler_desktop/POS.Client` (WPF) and `perfect_wholesaler_server` (its backend only). The ERP web client and the e-commerce repos are out of scope.

---

## 1. Decision summary

### 1.1 What the code already does (evidence)

The Sale document already models a warehouse wholesale sale from start to finish. The only missing piece is a screen that uses it.

| Concern | Already supported | Evidence |
|---|---|---|
| Location fields | `storeId` and `warehouseId` are both nullable; `isWholesale` and `isOnline` flags exist | server `sales/sale.model.ts:31,48,103-104,125` |
| Stock and cost | For `isWholesale`, `createSale` takes stock from **WarehouseBatch** (one batch or FIFO). It saves `costPriceUsed`, `wholesaleRate` and `purchaseRate` for each line, then calls `InventoryService.wholesaleSale(warehouseId…)`. | `sale.service.ts:445-507` |
| Edit and cancel | `updateSale` and `cancelSale` undo the warehouse moves (aggregate and batches) | `sale.service.ts:641-669, 1152-1189` |
| Held bills | A draft sale with `warehouseId` set is a normal hold. The 06:00 purge keys it as `warehouse:<id>`. | `hold-bills/hold-bill.constants.ts:11,17-23`, `hold-bill-purge.util.ts:47-49` |
| Cash & Bank | Payment legs post after the commit. With `storeId=null` the cash leg goes to the company (HO) cash account and UPI/bank go to company accounts. | `sale.service.ts:71-119, 535-548`, `cash-bank/cash-bank.posting.service.ts:101-123` |
| Receive payment | `POST /sales/:id/settle` accepts split legs with an account on each leg, appends `paymentSplits{kind:'settlement',paidAt,receivedBy}`, includes any exchange due (`saleReceivableTotal`) and posts to Cash & Bank | `sale.service.ts:952-1074`, `sale.validation.ts:134-155` |
| WhatsApp receipt | Every confirmed invoice that has a mobile number is queued. With no store, the PDF seller block falls back to the business name and address. | `sale.service.ts:43-63, 550-558`, `invoices/invoice.service.ts:101-128` |
| Returns and exchange | Sale Return already offers a "🏬 Warehouse (Wholesale)" scope (super admin) with refund and exchange. That scope is exempt from the cash-session gate. | desktop `SaleReturnModuleViewModel.cs:291-298, 350-355` |
| Reports | Profit, inventory, sale-return and day-book scope helpers already put `isWholesale/warehouseId` sales in the **warehouse** location | `reports/report-scope.util.ts:136-147`, `reports/profit-report.service.ts:184-213` |
| GST | GST source reads every Sale, including `isWholesale` ones | `gst-reports/source.repository.ts:256,336` |
| Goods-for-dues exchange | Expense and staff settlements find a sale by bill number across the whole Sale collection | `sales/exchange-goods.util.ts:13-30` |
| Rate math (desktop) | `SalesViewModel` already chooses `WholesaleRate` when `IsWholesale` is set, and loads **warehouse** batches (`storeId=null`) | `SalesViewModel.cs:574-576, 722-729, 862, 877` |

**Latent bug found.** The Sale Invoice "Wholesale" checkbox (`SalesView.xaml:307`) cannot work:

- The desktop sends `isWholesale=true` with `storeId` and no `warehouseId`. `CreateSaleRequest` has no `warehouseId` property (`Models/SaleInvoice.cs:228-231`, `SalesViewModel.cs:1373,1391`).
- The server then raises `400 "Warehouse ID required for wholesale/online sale"` (`sale.service.ts:495-496`) after it has already started taking warehouse batches. The transaction aborts.
- So wholesale billing is effectively unreachable today.

**Security gap found (pre-existing).**

- Code: `updateSale`, `settleSale` and `cancelSale` guard with `user.storeId && existing.storeId && !equals` (`sale.service.ts:605, 993, 1130`).
- Effect: a store-scoped user is **not** blocked on a bill whose `storeId` is null (warehouse or online bills). With `/sales` permissions they can edit, settle or cancel such a bill by id.
- Reads are safe (`canAccessStore`, `sale.controller.ts:20`).

### 1.2 Decisions

| # | Decision | Why |
|---|---|---|
| D1 | **Reuse the Sale model and `SaleService`**: a warehouse sale is a `Sale` with `isWholesale=true, isOnline=false, storeId=null, warehouseId=<the business warehouse>`. **No new collection, no copied franchise-style module.** | Every downstream path already exists and is tested: stock, FIFO cost, profit, day book, GST, returns and exchange, held bills and purge, Cash & Bank, settle, WhatsApp, party ledger, credit report, payment reminders, goods-for-dues. A copied module (like `franchise-sales`, about 830 lines) would duplicate all of it and would have to be added to every report. Reuse has the lowest risk of regressions. |
| D2 | **New thin facade module `src/modules/warehouse-sales/`** (routes, controller, validation, a small service) mounted at `/warehouse-sales` and gated by a **new RBAC module `warehouse_sales`**. The service only enforces scope, forces the warehouse fields and calls `SaleService`. | We should not grant `Module.SALES` to warehouse users. A null-store user with SALES is company-wide on `/sales` (`store-scope.util.ts:11-17`), so they would see and edit every store's bills. A separate module also lets a store role never see the screen. |
| D3 | **Shared bill-number series** (the existing `SaleCounter`, plain numbers such as "124"). | `billNo` is unique per (business, FY) (`sale.model.ts:167`). Using one series keeps GST numbering unique without an index migration, and keeps goods-for-dues lookup by bill number unambiguous. A separate "W" series would need a `series` field, a change to the unique index and a data migration. That is listed as Open Question Q1. |
| D4 | **Warehouse user = existing "central" user**: `storeId = null` (already offered as "— Central (no store) —" in Settings › Users, `UserSettingsViewModel.cs:110`) plus a role holding `warehouse_sales`. **No user-model change and no migration.** | `AuthUser.storeId: null` already means admin/warehouse level (`shared/interfaces/request.interface.ts:11`). The Warehouse Manager preset already relies on this (`role-presets.ts:270-288`). |
| D5 | **New preset role "Warehouse Operator"** (`warehouse_operator`), and also extend **Warehouse Manager** with `warehouse_sales`. Desktop editor templates get a matching "Warehouse Operator" entry. Accounts are created in the existing Settings › Users screen. No seed script: presets are applied from Roles › "Add preset roles" (insert-only, `roles/role-preset.planner.ts:33-68`). | This matches how roles are already handed out. super_admin picks up the new module automatically (`rbac.middleware.ts:48-58`). |
| D6 | **Central-scope rule enforced on both sides.** Server: a new reusable middleware `requireCentralScope` (rejects `req.user.storeId != null` with 403) on every `/warehouse-sales` route. Desktop: a new `IPermissionService.IsCentralUser`, and the module gates for the screen and report are `CanX(WarehouseSales) && IsCentralUser`. super_admin bypasses everything. | The rule is "store users must never see or reach it". It is centralised, not repeated in each view. |
| D7 | **Desktop: one Sale Invoice screen, parameterised by a `SaleBillingProfile`** (options record plus two small strategies). Warehouse mode is the same `SalesView` and `SalesViewModel` built with the warehouse profile through a `SalesViewFactory`. **No copied XAML or VM.** | The user wants it to look and behave exactly like Sale Invoice (F2/F3/F4/F6, Esc, scanning, held bills, payment dialog, Today's panel, reprint, view). Parameterising keeps a single source of truth. FranchiseSalesViewModel is the counter-example: a 1,333-line near-copy. |
| D8 | **Warehouse Sale List** report reuses `ReportListViewModel`. It follows the Franchise Sale List pattern: stats strip, Bills / Customer Accounts tabs, per-bill payments strip from Cash & Bank `paymentLegs`, Receive Payment through `SaleSettlementViewModel`'s generic constructor, print and export. The payment-leg util is **generalised** out of `franchise-sales` and reused, not copied. | Same UX the owner already approved for franchise. |
| D9 | **Printing and WhatsApp unchanged**: the same `SalesInvoicePrintWindow` (thermal 80 mm or A4 through PrintTemplateSettings, PrintOutput PDF fallback, DirectPrint) and the same server WhatsApp job. Title stays **"TAX INVOICE"**. Firm line = warehouse name. | The user asked for printing identical to Sale Invoice, and it is a GST tax invoice. |
| D10 | Retail Sale Invoice: **hide the broken "Wholesale" checkbox** (profile option `AllowWholesaleToggle=false` for retail). Fix the cross-store guard gap in `SaleService`. | It cannot work today. Warehouse selling now has its own screen. The guard fix is a one-line-each security fix that this feature makes more visible. |

---

## 2. Server tasks (ordered)

> Rules: thin controllers, logic in services, Zod at the edge, constants centralised. Run `graphify update .` from the workspace root after the changes, then `npm run sync:indexes`.

### S1. RBAC module key
- `src/shared/constants/modules.ts`: add `WAREHOUSE_SALES = 'warehouse_sales'` after `FRANCHISE_SALES`.
  - super_admin auto-heals (`rbac.middleware.ts:48-58`).
  - Custom roles do not change until someone edits them.

### S2. Preset roles (`src/shared/constants/role-presets.ts`)
- Add `RolePresetKey.WAREHOUSE_OPERATOR = 'warehouse_operator'`. Name "Warehouse Operator". Description: "Head-office warehouse billing and stock: warehouse sales at wholesale rate, receive warehouse credit, purchases, stock, transfers, franchise sales. Assign NO store (Central). No store sales, returns, cash sessions or staff."
- Permissions:
  - `perm(WAREHOUSE_SALES,'crux')`. Update = edit held bill and receive payment. Delete (cancel) is **not** granted (manager only, same as the Cashier pattern at `role-presets.ts:212-213`).
  - `PURCHASES 'cru'`, `INVENTORY 'crux'`, `TRANSFERS 'cru'`, `FRANCHISE_SALES 'cru'`, `PRODUCTS 'cr'`, `PRICING 'r'`, `PARTIES 'cru'`, `BRANCH_REQUESTS 'cru'`, `DEAD_STOCK 'cr'`.
  - `CASH_BANK 'r'` (deposit-account pickers and settlement account list).
  - `WAREHOUSE 'r'`, `STORES 'r'`.
  - `BUSINESS 'r'` (the FY picker on reports).
- **Warehouse Manager** preset: add `perm(WAREHOUSE_SALES,'crudx')`, `perm(CASH_BANK,'r')`, `perm(BUSINESS,'r')`.
- Leave `staff-notifications` `CENTRAL_MANAGER_ROLE_PRESETS` unchanged. The operator is not a manager.

### S3. Reusable scope guard
- `src/shared/middlewares/centralScope.middleware.ts`: `requireCentralScope` throws `AppError.forbidden('Warehouse operations are head-office only', ERROR_CODES.STORE_SCOPE_FORBIDDEN /* add if missing */)` when `req.user.storeId` is set. Export it from `shared/middlewares/index.ts`.
- Optional follow-up: replace the inline check in `franchise-sale.service.ts:673` with it. Not required.

### S4. Fix the cross-store guard gap (security, `src/modules/sales/sale.service.ts`)
- Replace each `if (user.storeId && existing.storeId && !user.storeId.equals(existing.storeId))` at **:605, :993, :1130** with `if (!isInStoreScope(storeScopeOf(user), existing.storeId)) throw AppError.forbidden('Cross-store access denied')`. The helpers come from `shared/utils/store-scope.util.ts:40-50`.
- Effect: store users can no longer touch null-store (warehouse or online) bills through `/sales`. Central users and super admin are unchanged.

### S5. Query support (`sale.service.ts` `_buildSaleQuery`, :1483-1520)
- Add `if (filters.warehouseId) query.warehouseId = new Types.ObjectId(filters.warehouseId as string);`.
- Add `if (filters.isOnline !== undefined) query.isOnline = filters.isOnline === 'true';` for symmetry with `isWholesale` (:1500).
- No behaviour change for existing callers (the fields are only read when present).

### S6. Shared payment-leg util (generalise, do not copy)
- Move the pure functions `buildBillPaymentLegs`, `methodToAccountType`, `round2`, `MONEY_EPSILON` and the types from `franchise-sales/franchise-sale-accounts.util.ts:35-176` into `src/modules/cash-bank/bill-payment-legs.util.ts`.
  - Add a parameter `options: { isSettlement(receipt): boolean }` so each caller decides how a settlement is recognised. Franchise passes `note === FRANCHISE_SETTLEMENT_NOTE`.
  - Re-export from the franchise util so its imports and tests keep working.
- **Bug fix inside the move.** Settlements store bank legs as `method:'cash'` in `paymentSplits` (`sale.service.ts:1020-1022`, `franchise-sale.service.ts:712-718`). A settlement to a **bank** account therefore makes `splitByType[CASH]` larger than the posted cash. The function then adds a synthetic "Cash (default)" leg on top of the real bank leg, so money is double counted.
  - Fix: cap synthetic legs so that Σ(legs) never exceeds `paid`. Fill gaps per type only up to `paid − Σposted`.
  - Add a regression test.
- Generalise `buildFranchiseAccountsReport` → `buildBillAccountsReport(bills: {id, groupId, groupName, billDate, total, paid, splits}[], …)`. Franchise maps `storeId/storeName` to `groupId/groupName` through a thin adapter, and its response shape is unchanged.

### S7. Sale settlement ledger note
- `sale.service.ts`: give `postSalePaymentsToAccounts` (:71-119) an optional `note`, passed through to `safePost` (`PostMovementInput.note` exists, `cash-bank.posting.service.ts:35`).
- `settleSale` passes `SALE_SETTLEMENT_NOTE = 'Sale credit settlement'`. Put this constant in `src/modules/sales/sale.constants.ts`, a new file.
- Legacy settlement rows have no note. The warehouse leg loader classifies a receipt as settlement when `note === SALE_SETTLEMENT_NOTE` **or** its IST day is later than the bill's IST day.

### S8. Validation (`src/shared/validation/`)
- In `indian-formats.ts` add `requiredMobile`: trim, then `normalizeMobile`, then it must match `INDIAN_MOBILE_PATTERN`, with message `INDIAN_MOBILE_MESSAGE`.
- New `person-name.ts` exports `ENGLISH_NAME_REGEX`, `ENGLISH_NAME_MESSAGE` and `requiredEnglishName`:
  - Trim and collapse whitespace.
  - Length 2-100.
  - Latin script only: `^[A-Za-z][A-Za-z0-9 .&'()/-]*$`, with at least 2 letters.
  - Reject "Walk-in" (any case or spacing).
  - Exact charset: see Q3.
- `src/modules/warehouse-sales/warehouse-sale.validation.ts`:
  - `warehouseSaleCreateSchema = createSaleSchema.omit({ storeId, warehouseId, isWholesale, isOnline })`. Then `.superRefine`: when `status !== 'draft'`, `customer.name` must pass `requiredEnglishName` and `customer.mobile` must pass `requiredMobile`. Drafts (held bills) are exempt; estimates are not.
  - Add an item refine `rate > 0`: wholesale lines must be priced. Message: "Line N has no rate (wholesale rate not set)".
  - `warehouseSaleUpdateSchema` is the same idea built on `updateSaleSchema`.
  - Reuse `settleSaleSchema` and `saleIdParamSchema` unchanged.

### S9. Warehouse-sale facade (`src/modules/warehouse-sales/`)
- `warehouse-sale.constants.ts`:
  - `WAREHOUSE_SALE_MATCH = { isWholesale: true, isOnline: false, storeId: null }`.
  - `WAREHOUSE_SALE_FILTERS = { isWholesale: 'true', isOnline: 'false' }`.
  - Messages.
- `warehouse-sale.service.ts`: static class with no new persistence.
  - `resolveWarehouse(businessId)` → `WarehouseService.getWarehouse` (one warehouse per business, `warehouse.service.ts:19-38`). Cache it per request.
  - `assertWarehouseSale(sale)`: 404 "Warehouse sale not found" unless `isWholesale && !isOnline && !storeId`. This stops `/warehouse-sales/:id` being used to act on store bills.
  - `assertCompanyAccounts(businessId, legs)`: every leg `accountId` must be an active company-level account (`AccountModel.storeId === null`, `account.model.ts:16,46`), otherwise 400. Warehouse money never lands in a store drawer.
  - `create(user, fyId, body)`: force `{ storeId: undefined, warehouseId: wh._id, isWholesale: true, isOnline: false }`, assert accounts, then `SaleService.createSale`.
  - `update(user, id, body)`: load the bill, assert it is a warehouse sale, force the same fields, then `SaleService.updateSale`.
  - `getById(id)`: call `SaleService.getSaleById`, assert, `populate('warehouseId','name')`, and add `paymentLegs` from the ledger (`AccountTransactionModel.find({ sourceType:'sale', sourceId, received>0 })`) through the S6 util with the S7 classifier. Reuse the batched `_loadReceipts` pattern from `franchise-sale.service.ts:582-601`, but as a shared helper next to the util, not a copy.
  - `list / summary`: `SaleService.getSales` / `getSalesSummary` with `{...query, ...WAREHOUSE_SALE_FILTERS, warehouseId}`. Remove any `storeId` the caller sent.
  - `accounts(query)`: confirmed invoices only, grouped by customer (`groupId = customer.mobile || customerId`, `groupName = customer.name`) through `buildBillAccountsReport`. Returns `{ totals:{bills,sales,received,outstanding,cashReceived,bankReceived,upiReceived}, groups[] }`.
  - `settle(user, id, body)`: assert, assert accounts, then `SaleService.settleSale`.
  - `cancel(user, id)`: assert, then `SaleService.cancelSale`.
  - `context(businessId, fyId)`: returns `{ warehouse:{id,name}, nextBillNo }` (`SaleService.peekNextBillNo`). With this, the screen does not need `warehouse` READ.
  - `customerLookup(mobile)` delegates to `SaleService.lookupCustomerByMobile`.
- `warehouse-sale.controller.ts`: thin; same style as `franchise-sale.controller.ts`.
- `warehouse-sale.routes.ts`: `router.use(authMiddleware, requireCentralScope)`, then:

| Method and path | Permission |
|---|---|
| `POST /` | `WAREHOUSE_SALES.CREATE` + `validate(warehouseSaleCreateSchema)` |
| `PUT /:id` | UPDATE |
| `GET /context` | READ |
| `GET /next-billno` | READ |
| `GET /customer-lookup` | READ |
| `GET /summary` | READ |
| `GET /accounts` | READ |
| `GET /` | READ |
| `GET /:id` | READ |
| `POST /:id/settle` | UPDATE + `settleSaleSchema` |
| `POST /:id/cancel` | DELETE |

- `src/routes.ts`: `router.use('/warehouse-sales', warehouseSaleRoutes)` after `/franchise-sales` (:68).

### S10. Index (`sale.model.ts`)
- Add `saleSchema.index({ businessId: 1, warehouseId: 1, billDate: -1 }, { partialFilterExpression: { isWholesale: true } })`. It serves the list, today's panel and the accounts query.
- **Run `npm run sync:indexes`** (autoIndex is off in prod).

### S11. Audit and observability
- No new audit actions. `SaleService` already records SALE_* with `storeId=null`.
- Log `{ channel: 'warehouse' }` in the facade.

### S12. Server tests (vitest), all in `tests/unit/modules/warehouse-sales/` unless noted
- `warehouse-sale.validation.test.ts`:
  - Name required for confirmed bills and estimates, exempt for drafts.
  - Rejects Devanagari, digits-only and "Walk-in".
  - Mobile: 10 digits starting 6-9; `+91` gets normalised.
  - `rate > 0`.
  - storeId/isWholesale are stripped.
- `warehouse-sale.service.test.ts` (mock `SaleService` and repos):
  - Forced fields.
  - `assertWarehouseSale` returns 404 for a store bill and for an online bill.
  - A store-drawer account gives 400.
  - The list query always carries the warehouse filters and never `storeId`.
- `centralScope.middleware.test.ts`: storeId set gives 403; null passes.
- `tests/unit/modules/cash-bank/bill-payment-legs.util.test.ts`:
  - Port the existing franchise util tests.
  - Add the bank-settlement no-double-count regression.
  - Settlement classification by note and by date.
- `tests/unit/modules/sales/sale-scope-guard.test.ts`: a store user is forbidden on null-store bills for update, settle and cancel (S4).
- Extend `sale-summary-query.test.ts`: the `warehouseId` and `isOnline` filters.
- Extend `role-preset.planner.test.ts` and any preset invariants test:
  - `warehouse_operator` has no SALES, RETURNS or CASH_SESSIONS.
  - It has no writes on `PRESET_PROTECTED_MODULES`.
  - The flag letters are valid.

---

## 3. Desktop tasks (ordered, `perfect_wholesaler_desktop/POS.Client`)

> Do not change the retail Sale Invoice behaviour except to hide the Wholesale checkbox (D10). Run `graphify update .` afterwards.

### W1. Constants
- `Constants/AppModules.cs`: `WarehouseSales = "warehouse_sales"`.
- `Constants/ModuleCatalog.cs`: `new(AppModules.WarehouseSales, "Warehouse Sales")` after Franchise Sales.
- `Constants/FirmSelectionScreens.cs`: `WarehouseSale = "warehouse-sale"`. Reserved; the warehouse is fixed, so no firm memory is needed now.
- New `Constants/SaleBillingModes.cs`:
  - `Retail` and `Warehouse` keys.
  - Nav keys `"Sales"` and `"WarehouseSale"`.
  - Titles "Sale Invoice" and "Warehouse Sale".
  - Bill-number fallback prefixes `SALE` and `WHS`.
  - Accent colours: reuse the existing `SaleTitleBox` brush for retail; add a `WarehouseTitleBox` brush to the view resources.
- `Constants/RolePresets.cs`: add a "Warehouse Operator" template that mirrors S2. Use RW (c, r, u) for WarehouseSales, Purchases, Transfers, FranchiseSales, Parties and BranchRequests; Full for Inventory; RO for Products, Pricing, CashBank, Warehouse, Stores and Business.

### W2. Central permissions (`Services/PermissionService.cs` and `IPermissionService`)
- `bool IsCentralUser => IsSuperAdmin || string.IsNullOrEmpty(_auth.CurrentUser?.StoreId);`
- `bool CanUseWarehouseModule(string module, PermissionAction action) => IsCentralUser && Can(module, action);`. This is the single helper used by the gates below.

### W3. Billing profile (strategy seam)
New files under `ViewModels/Sales/Billing/` (feature folder):
- `SaleBillingProfile` (record): `Mode`, `Title`, `NavKey`, `ModuleKey`, `UsesCashSessionGate`, `RatePolicy` (`Retail` | `Wholesale`), `RequiresNamedCustomer`, `AllowWholesaleToggle`, `RejectZeroRate`, `BillNoFallbackPrefix`, `AccountFilter` (`Func<Account,bool>?`), and the two strategies below.
- `ISaleBillingApi`, a narrow interface (ISP) with only what the billing screen calls:
  - `CreateAsync(req)`, `UpdateAsync(id, req)`, `GetDetailAsync(id)`, `CancelAsync(id)`
  - `GetNextBillNoAsync()`, `LookupCustomerByMobileAsync(mobile)`, `LookupSalesmanAsync(code, storeId)`
  - `GetTodayListAsync(locationId)`
  - `SalesService` implements it (routes `sales/...`, unchanged). A new `WarehouseSalesService` (W5) implements it against `warehouse-sales/...`.
- `IBillingLocationSource`:
  - `Task<BillingLocations> LoadAsync()` returns the list, the selected item, whether it is editable, and whether it is offline.
  - `Task<StoreProductLookup?> FindByBarcodeAsync(code)` and `Task<List<StoreProductLookup>> SearchAsync(q, limit, ct)`.
  - `string? BatchStoreId` (null means warehouse batches).
  - `StoreLocationSource` moves today's logic out of `SalesViewModel.LoadStoresAsync`, `PickRemembered…` and `PickDefault…` (`SalesViewModel.cs:328-405`), together with the store search calls (`:526, 539, 651, 703`).
  - `WarehouseLocationSource` loads `GET warehouse-sales/context` (a single, non-editable "🏬 <warehouse>" entry). Its search reuses `ProductScanResolver.FindWarehouseItemByBarcodeAsync` and `IInventoryService.GetInventoryAsync(warehouse:true…)`, the same calls as `FranchiseSalesViewModel.cs:326-336`. It maps `InventoryItem` → `StoreProductLookup` through a new `Helpers/InventoryLookupMapper.cs`, so the XAML dropdown template does not change.
- `SaleBillingProfiles` factory with `Retail(sp)` and `Warehouse(sp)`:
  - Retail: cash gate on, retail rate, customer optional, toggle hidden (D10), `AccountFilter=null`.
  - Warehouse: no cash gate, wholesale rate, customer required, zero rate rejected, `AccountFilter = a => string.IsNullOrEmpty(a.ScopeStoreId)`.

### W4. `SalesViewModel` refactor (`ViewModels/SalesViewModel.cs`, minimal and behaviour-preserving)
- Constructor: replace `ISalesService _salesService` with the profile's `ISaleBillingApi` for billing calls. Keep `ISalesService` only if something non-billing still needs it; returns go through `SaleReturnViewModel`, which is separate.
- Add `SaleBillingProfile Profile { get; }` and expose `Title`, `IsWarehouseMode` and `ShowWholesaleToggle` for XAML.
- `InitAsync` (:201-222):
  - Call `Profile.Location.LoadAsync()`.
  - `if (Profile.UsesCashSessionGate && !await EnforceCashSessionGateAsync()) return;`.
  - Use `Profile.BillNoFallbackPrefix` for the fallback bill number.
- `IsWholesale`: in warehouse mode set it to `true` at init and keep it true in `ResetBillAsync` (:1484 currently forces false: use `IsWholesale = Profile.RatePolicy == Wholesale`). Rate pick (:574-576, :877) stays as it is, driven by `IsWholesale`.
- Search and scan (:501-558, :640-669, :692-719): call `Profile.Location.FindByBarcodeAsync/SearchAsync`. `PrefetchBatches` and `RequestBatchSelect` (:722-729, :862) use `Profile.Location.BatchStoreId` when `IsWholesale`; null means warehouse batches.
- `AddProduct` (:900): when `Profile.RejectZeroRate && EntryRateWithGst <= 0`, show the status "Wholesale rate not set for this product – enter a rate." and return.
- `PostSaleAsync` (:1216-1292):
  - Replace the `SelectedStore` check with `Profile.Location.HasLocation`.
  - When `Profile.RequiresNamedCustomer && !asDraft`, run `WarehouseCustomerRules.Validate(CustomerEnglishName, CustomerMobile)` (W6). On failure show a warning, raise a new `FocusCustomerRequested` event, and return.
  - Cash-gate backstop only when `Profile.UsesCashSessionGate`.
  - Firm memory only in retail.
- `BuildCreateRequest` (:1332-1439):
  - Warehouse: `StoreId = null`. The server forces `warehouseId`, and the desktop also sends it.
  - Add `WarehouseId` to `CreateSaleRequest` (`Models/SaleInvoice.cs:228`, `[JsonPropertyName("warehouseId")]`, null when omitted under WhenWritingNull).
- `BuildPrintData` (:1294-1330) and the detail mappers: `FirmName = Profile.Location.DisplayName`.
- `LoadTodaySalesAsync` (:227-244): `Profile.Api.GetTodayListAsync(Profile.Location.FilterId)`.
- `OpenSaleReturn` (:1729): only when `Permissions.HasModule(Returns)`. Bind visibility through a new `CanOpenSaleReturn`. Warehouse operators do not have it (see Q2).

### W5. Warehouse API client
- `Services/Interfaces/IWarehouseSalesService.cs` extends `ISaleBillingApi` and adds the report calls:
  - `GetReportAsync(ReportQuery)`, `GetSummaryAsync(ReportQuery)`, `GetAccountsAsync(ReportQuery)`
  - `SettleAsync(id, SettleSaleRequest)`, `GetContextAsync()`
- `Services/WarehouseSalesService.cs`. **Do not copy `SalesService` code.** Extract the HTTP bodies of the shared billing calls from `SalesService.cs:30-205` into an internal `SaleBillingHttpClient(HttpClient http, string basePath)`, used by both services (`"sales"` and `"warehouse-sales"`).
- `Models/WarehouseSaleAccounts.cs`: totals and groups. Reuse `FranchiseAccountTotals` and the `FranchisePaymentLeg` shape (`SaleDetail.PaymentLegs` already exists, `Models/SaleDetail.cs:68`).
- Register in `App.xaml.cs` next to `IFranchiseSalesService` (:179).

### W6. Customer rule helper
- `Helpers/WarehouseCustomerRules.cs`: `Validate(name, mobile) → (bool Ok, string Message, CustomerField Field)`.
  - Reuse `CreditCustomerRules.IsWalkInName` and `IndianFormats.NormalizeMobile`/regex (`Helpers/CreditCustomerRules.cs:11-25`, `Helpers/IndianFormats.cs:14-37`).
  - Add `IndianFormats.EnglishNameRegex` with the same pattern as the server (S8).
- Mobile auto-fill (`SalesViewModel.cs:753-782`) already works through `ISaleBillingApi.LookupCustomerByMobileAsync`, mapped to `warehouse-sales/customer-lookup`.

### W7. View (`Views/Sales/SalesView.xaml` and `.xaml.cs`), same file for both modes
- Title box (:206-207): `Text="{Binding Title}"`. Background accent from a converter on `IsWarehouseMode`.
- Firm combo (:211-218): unchanged binding; warehouse source supplies one disabled item.
- Customer labels (:288, :294): add a red `*` when `IsWarehouseMode` (DataTrigger).
- Wholesale checkbox (:307): `Visibility="{Binding ShowWholesaleToggle…}"`. Hidden in both modes (D10).
- Sale Return button (:920): bind visibility to `CanOpenSaleReturn`.
- Code-behind:
  - Payment dialog (:50-62): pass `viewModel.Profile.Location.AccountStoreId` (null in warehouse mode) and wrap the `accountLoader` with `Profile.AccountFilter`.
  - Subscribe `FocusCustomerRequested` → focus `CustomerEnglishBox` or `MobileBox`.
  - `CashSessionGateBlocked` (:71-75) is never raised in warehouse mode.
  - Hotkeys (:86-122) unchanged: F2 save, F3 save & print, F4 hold, F6 salesman, Esc reset, Alt+D.
- `SalesView` constructor: keep `SalesView(SalesViewModel vm, IProductService, IServiceProvider)`.
- New `Views/Sales/SalesViewFactory.cs`: `Create(SaleBillingProfile)` builds the VM with `ActivatorUtilities.CreateInstance<SalesViewModel>(sp, profile)`, then `new SalesView(vm, …)`. DI: the retail `SalesViewModel` registration (`App.xaml.cs:245`) becomes a factory lambda passing `SaleBillingProfiles.Retail(sp)`.

### W8. Navigation and RBAC
- `Views/MainWindow.xaml.cs`:
  - `ViewModuleMap` (:47-108): add `["WarehouseSale"] = AppModules.WarehouseSales` and `["WarehouseSaleReport"] = AppModules.WarehouseSales`.
  - `CreateGatedViews` (:179-183): add `"WarehouseSale"`.
  - New `CentralOnlyViews = { "WarehouseSale", "WarehouseSaleReport" }` checked in `IsNavigationAllowed` (:186-192) with `_permissions.IsCentralUser`.
  - `NavigateTo` switch (:208-272): `"WarehouseSale" => _serviceProvider.GetRequiredService<SalesViewFactory>().Create(SaleBillingProfiles.Warehouse(_serviceProvider))` and `"WarehouseSaleReport" => …Reports.WarehouseSaleReportView`.
  - The F2 global guard (:323) already excludes `SalesView`.
- `ViewModels/MainViewModel.cs` (:46-110):
  - `CanWarehouseSale => _permissions.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Create)`.
  - `CanWarehouseSaleReport => …(…, PermissionAction.Read)`.
  - Include them in `CanMenu` and `CanReportsMenu`.
  - Add `NavigateToWarehouseSale` and `NavigateToWarehouseSaleReport` commands.
- `Views/MainWindow.xaml`: Menu entry "🏬  Warehouse Sale" after Franchise Sale (:252-254). Reports entry "🏬  Warehouse Sale List" after Franchise Sale List (:359-361).
- `ViewModels/DashboardViewModel.cs` and `Views/Dashboard/DashboardView.xaml` (:591-593): a "Warehouse Sale" button next to Franchise Sale (`CanWarehouseSale`, `OpenWarehouseSaleCommand`).
- Help: add a `WarehouseSale` topic to `Resources/Help/help-content.json` (same shortcuts as Sale Invoice) and a key in `HelpContentKeys`.
- `Views/Settings` › Users: relabel "— Central (no store) —" as "— Central / Warehouse (no store) —" (`UserSettingsViewModel.cs:110`). If the chosen role is a warehouse preset and a store is picked, show a non-blocking hint: "Warehouse roles must have no store."

### W9. Warehouse Sale List report
- `ViewModels/Reports/WarehouseSaleReportViewModel.cs : ReportListViewModel`:
  - `ModuleKey = AppModules.WarehouseSales`.
  - `ShowPaymentStatusFilter = true`.
  - New base hook `protected virtual bool UsesStoreFilter => true` (in `ReportListViewModel`). Override it to false here. When false, skip `LoadStoreScopeAsync` store loading, keep `EffectiveStoreId = null`, set the badge to the warehouse name, and hide the store column (`ReportListViewModel.cs:249, 463-502`).
  - Rows: `SaleInvoice`. Header: `Summary` (`SalesReportSummary`) plus `AccountTotals` from `/accounts` for the cash/bank/UPI split, as in `FranchiseReportViewModel.cs:157-208`.
  - Tabs: Bills / Customer Accounts (groups). Selected-bill **payments strip** loaded lazily from `GetDetailAsync(id).PaymentLegs`, with cancellation (copy the *pattern* of `FranchiseReportViewModel.cs:217-252`).
  - Receive Payment: `new SaleSettlementViewModel(req => api.SettleAsync(id, req), cashBank, detail, accountStoreId: null, accountFilter: a => string.IsNullOrEmpty(a.ScopeStoreId)) { PrintEnabled = true }` (`SaleSettlementViewModel.cs:89-103`). F2 saves; F3 saves and prints.
  - View: `BillDetailWindow` through `SaleBillDetailMapper`.
  - Print: `SaleReceiptBuilder.FromDetail(detail, warehouseName)`, which includes `PaymentHistory` (credit money history).
  - Export: client-side Excel/PDF columns (Bill No, Date, Customer, Mobile, Type, Payment, Status, Taxable, GST, Grand Total, Paid, Due), the same as the Sales report columns minus Store.
  - Cancel: `CanCancel`.
  - `WhatsAppShareReportType`: null for now.
- `Views/Reports/WarehouseSaleReportView.xaml(.cs)`:
  - Start from the `FranchiseReportView.xaml` layout and bindings; adjust labels. Build the stats strip and payments strip as two **new shared** UserControls `Views/Reports/Controls/BillStatsStrip.xaml` and `BillPaymentsStrip.xaml`, and switch FranchiseReportView over to them in the same change.
  - Settlement window: `Common.SettlementWindow(settlement, "Receive Warehouse Payment")`. Print after `settlement.PrintRequested`, as in `CreditReportView.xaml.cs:57`.
- Register the VM and View in `App.xaml.cs`.

### W10. Desktop tests (xUnit, `POS.Client.Tests`)
- `ModuleRegistrationTests`: `WarehouseSales == "warehouse_sales"`; the catalogue contains it exactly once.
- `Roles/RolePresetTests`: the Warehouse Operator template has no Sales, Returns or CashSessions.
- `Billing/SaleBillingProfileTests`:
  - Retail: cash gate on, retail rate, toggle hidden.
  - Warehouse: no gate, wholesale rate, customer required, company-only account filter.
- `Billing/WarehouseCustomerRulesTests`: names (Latin OK, Devanagari rejected, "Walk-in" rejected, 1 char rejected) and mobiles (`+91` normalised, starts with 5 rejected).
- `Helpers/InventoryLookupMapperTests`: InventoryItem → StoreProductLookup (wholesale, retail, MRP and available quantity carried).
- `Auth/PermissionServiceTests`: `IsCentralUser` and `CanUseWarehouseModule` for super admin, a central user and a store user.
- `Billing/SaleBillingHttpClientTests` (fake handler): base path prefixes; `warehouseId` is serialised and `storeId` is omitted (WhenWritingNull).

---

## 4. Test plan

### 4.1 Automated
- Server: `npm run lint && npx tsc --noEmit && npx vitest run` (S12 suites). These are real pass/fail gates.
- Desktop: `dotnet build` (0 errors) and `dotnet test POS.Client.Tests` (W10 suites).

### 4.2 Deploy order
1. Deploy the server.
2. Run `npm run sync:indexes`.
3. Apply the "Warehouse Operator" preset in Roles › Add preset roles (or tick `Warehouse Sales` on existing roles).
4. Create a user in Settings › Users with "Central / Warehouse (no store)" and the Warehouse Operator role.
5. Ship the desktop release.

An older desktop on a newer server is safe: the endpoints are additive. A newer desktop on an older server gets 404 on the warehouse screens only.

### 4.3 winapp manual smoke (desktop app, erp-demo env)
1. **Super admin**:
   - Menu shows Warehouse Sale. The screen opens with no cash-session prompt, even when no store session is open.
   - The title reads "Warehouse Sale". The firm reads the warehouse name and is disabled. The Wholesale checkbox is hidden.
2. **Scan and rates**:
   - Scanning a warehouse-only barcode adds the item.
   - The batch dialog shows warehouse batches and the rate equals the batch **wholesale** rate.
   - Type-ahead search works.
   - A product with stock only in a store is not found. A product with wholesale rate 0 is blocked with the message.
3. **Mandatory customer**:
   - F2 with an empty name, a Marathi name, "Walk-in" or a 9-digit mobile is blocked and focus goes to the field.
   - Typing a known 10-digit mobile auto-fills name, address and GSTIN.
4. **F2 cash bill**:
   - The payment dialog lists **company-level** accounts only and pre-selects the remembered account.
   - Saving gives the next plain bill number.
   - The Today's panel updates.
   - The Cash & Bank HO cash account shows the inflow, and the warehouse stock goes down.
   - The WhatsApp receipt arrives, the PDF shows the business seller block, and the public link opens.
5. **F3 split bill** (Cash + UPI + Credit):
   - The 80 mm thermal print (or A4 per template) shows the "TAX INVOICE", firm = warehouse, and the tender split.
   - With no printer, the PDF lands in Documents\PerfectWholesaler\Prints.
   - DirectPrint off-screen works.
6. **F4 hold**:
   - A draft appears in Today's panel and does not count in totals. Open it, edit it, and F2 confirms it in place with the same number.
   - A hold with an empty customer is allowed; confirming it then requires the customer.
7. **Warehouse Sale List**:
   - The stats strip (bills, revenue, received, pending, cash/bank/UPI) matches the bills.
   - Filter Pending. Select a credit bill: the payments strip shows the at-bill legs.
   - **Receive Payment** split Cash + Bank: F2 saves; F3 saves and prints a bill with payment history.
   - The strip now shows the settlement legs **without a duplicated "Cash (default)" row**.
   - The Customer Accounts tab groups the bills by customer.
   - Excel and PDF export work.
8. **Warehouse Operator user** (central, no store):
   - Sees Warehouse Sale, Purchase, Stock, Transfer, Franchise and Warehouse Sale List.
   - Does **not** see Sale Invoice, Sale Return or Cash Tally.
   - Cancelling a bill is denied.
9. **Store user** (Store Manager, store A):
   - The Warehouse Sale menu, dashboard button and report are hidden, and navigation by key is denied.
   - API probes return 403: `POST /warehouse-sales`, and `POST /sales/<warehouseBillId>/settle` and `/cancel` (S4).
10. **Retail regression**:
    - The Sale Invoice still applies the cash gate and retail rate. F2, F3, F4, the held-bill flow and the payment dialog with store accounts are unchanged. The Wholesale checkbox is gone.
11. **Returns** (super admin): Sale Return › Warehouse (Wholesale) scope finds the warehouse bill. Refund and exchange-with-difference work, and the exchange due then shows in the Receive Payment due.
12. **Reports**:
    - Profit › Warehouse scope includes the bill and Day Book includes it.
    - The GST report includes it.
    - Sales List (super admin, all) still lists it as "Central / Online".

---

## 5. Risks and edge cases

| Edge | Handling |
|---|---|
| Held or draft bills | Draft rules are unchanged (no stock or money). The customer check is skipped on hold and enforced on confirm, both server (S8 superRefine) and desktop (W4). The 06:00 purge already covers `warehouse:` holds. |
| Returns of wholesale bills | Existing Sale Return warehouse scope (super admin). Store users are blocked by `canAccessStore` and S4. Warehouse operators get no returns in this phase (Q2). |
| F2 / F3 | Same handlers and the same `IsExclusiveRunning` double-submit guard (`SalesViewModel.cs:1161,1180`). |
| Cash-session gate | Skipped by profile. The server has no gate on sale create, so nothing changes there. Warehouse cash goes to the HO cash account, not a store drawer. |
| Insufficient stock | The desktop clamps to available quantity (`SalesViewModel.cs:912-935`). The server's warehouse batch consumption throws inside the transaction, so the sale is rolled back and the bill number is released (`sale.service.ts:561-564`). |
| Price 0 | Blocked on desktop (W4) and server (S8). |
| GST inclusive and rounding | Same inclusive math and `Math.Round` to the rupee as retail (`SalesViewModel.cs:951-998, 1121-1152`). Wholesale batch rates are GST-inclusive like retail. |
| Inter-state (IGST) buyer | Not supported anywhere in the ERP (CGST/SGST only). This is an existing limitation and out of scope. |
| Concurrent bill numbers | Shared counter with reconcile and release (`sale.service.ts:162-253`). The number shown on screen is a peek and may advance, as in retail today. |
| A store role is accidentally granted `warehouse_sales` | Hidden on desktop (W2/W8) and 403 on the server (`requireCentralScope`). |
| Central non-operator roles (Accountant) | They only see warehouse sales through existing SALES reports, which are unchanged. |
| Existing prod roles | Presets are insert-only. Admins must tick `Warehouse Sales` on existing Warehouse Manager roles. super_admin auto-heals. |
| Deposit-account memory | Warehouse and Franchise share the HO (`storeId=null`) memory slot. This is acceptable because both are head-office tills. |
| S6 shared-util move | Franchise imports are re-exported and the existing franchise tests must stay green. The double-count fix also corrects the Franchise Sale List strip for bank settlements. |

---

## 6. Open questions for the owner (with recommended defaults)

1. **Q1 Bill series.** Should warehouse bills have their own series (for example W1, W2…) or continue the shared sale numbering?
   - *Default: shared series (D3).* No migration, GST-safe, and bill-number lookups stay unique. A separate series needs a schema field and a unique-index migration.
2. **Q2 Warehouse returns and exchange by the Warehouse Operator.** Should the operator process returns and exchanges of warehouse bills, or only super admin?
   - *Default: super admin only for now*, using the existing Sale Return › Warehouse scope.
   - Allowing operators needs a follow-up: lock the Sale Return screen to the warehouse scope for central non-admin users, and add a server guard so they cannot return store bills.
3. **Q3 What counts as a valid "English name"?**
   - *Default:* Latin letters, with digits, spaces and `. & ' ( ) / -` allowed. At least 2 letters, at most 100 characters, and "Walk-in" is rejected. This allows business names such as "M/S Shree Traders & Co."
   - Marathi stays in the optional Marathi-name field.
4. **Q4 Retail Sale Invoice "Wholesale" checkbox.** It currently fails on save. OK to hide it now that Warehouse Sale exists?
   - *Default: hide.*
   - If stores need to sell from **store** stock at the wholesale rate, that is a separate small server change: allow `isWholesale` with `storeId` and store batches.
5. **Q5 Cancelling warehouse bills.** Should the Warehouse Operator be able to cancel unpaid warehouse bills?
   - *Default: no.* Only Warehouse Manager and super admin can cancel, mirroring the Cashier preset, which has no delete.
