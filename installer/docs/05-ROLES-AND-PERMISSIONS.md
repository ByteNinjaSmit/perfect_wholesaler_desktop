# Perfect Wholesaler POS — Roles and Permissions
**Version 2.2.0**

Access control is module-wise RBAC. The server returns the permission matrix at login; the desktop client uses it to show or hide menu entries, dashboard tiles and row actions, and to block direct navigation to a screen the user may not open.

---

## 1. Permission Actions

Each module can be granted any combination of:

| Action | Meaning |
|--------|---------|
| `Create` | Add new records |
| `Read` | View lists, detail screens and reports |
| `Update` | Edit existing records |
| `Delete` | Remove or cancel records |
| `Export` | Download the grid as Excel / CSV |

`Export` also needs a server-side export registry entry. Today that exists for **Sales** and **Inventory**; other modules ignore the flag until their registry entry ships.

---

## 2. Modules

| Key | Label |
|-----|-------|
| `users` | Users |
| `roles` | Roles & Permissions |
| `business` | Business Settings |
| `warehouse` | Warehouse |
| `stores` | Stores |
| `products` | Products |
| `inventory` | Inventory |
| `pricing` | Pricing |
| `parties` | Parties |
| `purchases` | Purchases |
| `sales` | Sales |
| `franchise_sales` | Franchise Sales |
| `transfers` | Transfers |
| `returns` | Returns |
| `expenses` | Expenses |
| `payments` | Payments |
| `cash_sessions` | Cash Sessions |
| `cash_advances` | Cash Advances |
| `cash_exchanges` | Cash Exchanges |
| `cash_bank` | Cash & Bank |
| `staff` | Staff |
| `staff_attendance` | Staff Attendance |
| `staff_salary` | Staff Salary |
| `staff_incentive` | Staff Incentive |
| `dead_stock` | Dead Stock |
| `other_income` | Other Income |

---

## 3. Store Scope

- **Super Admin** (`super_admin`) bypasses all module checks and sees every store and warehouse.
- Every other user is bound to their assigned store. Lists, reports and dashboard figures are filtered to that store.
- Warehouse-only operations (purchase entry, franchise sale, stock transfer out) are granted deliberately and are normally withheld from store users.

---

## 4. Built-in Role Presets

Selecting a preset in **Settings → Roles & Permissions** pre-fills the matrix; it can be edited before saving.

### Cashier
Create/read/update on Sales, Returns, Payments, Cash Sessions. Read-only on Parties, Products, Inventory, Cash & Bank.

### Sales Executive
Create/read/update on Sales, Returns, Parties. Read-only on Products and Inventory.

### Inventory Staff
Create/read/update on Products, Inventory, Transfers. Read-only on Purchases and Dead Stock.

### Accountant
Full control of Cash & Bank. Create/read/update on Payments, Expenses, Other Income. Read-only on Sales, Purchases, Parties, Returns.

### Store Manager
Scoped to a single store.
- Full control of Sales (sell and cancel own-store bills).
- Create/read/update on Returns (sale returns), Payments, Expenses.
- Read + update on Inventory (adjust own-store stock, no create or delete).
- Read-only on Products, Stores, Users, Cash & Bank.
- Read-only on Transfers and Franchise Sales — reports only, cannot raise transfers or franchise invoices.
- No Purchases module, so purchase entry, purchase returns and purchase reports stay hidden.
- No Parties module, since sale customers are typed inline on the bill.

### Read-Only / Auditor
Read-only across Sales, Purchases, Parties, Products, Inventory, Transfers, Returns, Payments, Expenses, Cash & Bank, Other Income and Dead Stock.

### Custom
Empty matrix — tick exactly what the role needs.

---

## 5. Creating a Role

1. **Settings → Roles & Permissions → New Role**.
2. Enter the role name.
3. Pick a preset, or start from **Custom**.
4. Tick Create / Read / Update / Delete / Export per module.
5. Save. Users assigned to the role pick up the change at their next login.

---

## 6. Assigning a User

1. **Settings → Users → New User**.
2. Enter name, email and password.
3. Select the **role** and the **store** the user belongs to.
4. Save, then hand the credentials to the user.

Leave the store empty only for Super Admin accounts, which are intentionally unscoped.

---

## 7. Operational Rules Enforced in the Client

- A store user may close a cash session only after **19:00 IST**; Super Admin is exempt.
- Buttons and menu entries for modules a user lacks are hidden rather than disabled.
- Navigation is guarded — a screen cannot be reached without the matching `Read` grant.
