# Perfect Wholesaler POS — User Guide
**Version 2.3.0**

---

## 1. Logging In

1. Launch **Perfect Wholesaler POS**.
2. Enter your **username** and **password**, press **Enter**.
3. On success the main window opens on the **Dashboard**.

The session uses JWT access + refresh tokens. If the session expires, the login window reappears automatically — saved documents are never affected.

The top bar shows the logged-in user and a live server connectivity indicator (colour + latency in milliseconds).

---

## 2. Navigation Map

The top menu bar exposes every module. Items you are not permitted to use are hidden.

| Menu | Contents |
|------|----------|
| **Dashboard** | Sales and purchase totals for the day, receivables, low-stock alerts, recent activity |
| **Menu** | Sale · Purchase · Sale Return · Purchase Return · Franchise Sale · Items List · Stock · Barcode Print · Bulk Barcode · Parties (list / new) |
| **Staff Management** | Staff List · Attendance · Salary & Payroll · Incentives |
| **Cash Management** | Cash & Bank · Cash Tally · Cash ↔ Online · Cash Advances |
| **Reports** | Day Book · Sales List · Purchase List · Franchise Sale List · Profit Report · Product-wise Sales · Product-wise Purchase · Transfer Report · Franchise Report · Inventory / Stock Report |
| **Settings** | Business Settings · Warehouse · Stores · Users · Roles & Permissions · Financial Years |
| **Dead Stock** | Physical dead-stock register (damaged goods, unsellable returns) |
| **Expenses** | Expense accounts, entries and settlements |

---

## 3. Sale Invoice

**Menu → Sale**

1. **Customer** — type the English name; press `Enter` to walk through Marathi name → Address → Mobile → Aadhar → GSTIN → Barcode. An existing customer is matched on mobile number.
2. **Bill type** — Cash or Credit.
3. **Items** — scan the barcode (or search by name / code) and press `Enter`. The product is added with its selling rate, tax rate and available batch.
4. **Edit a line** — select the row and press:
   - `*` (numpad multiply) — edit quantity
   - `+` (numpad plus) — edit rate
   - `Delete` — remove the line
   - `Alt + D` — jump to the line discount field
5. **Salesman** — `F6` focuses the salesman code box, which drives incentive attribution.
6. **Totals** — CGST + SGST applies within state, IGST outside state, derived from the party GSTIN state code.
7. **Save** — `F2` saves, `F3` saves and prints, `F4` holds the bill, `Esc` resets the bill.
8. **Payment** — for split payments choose the cash / bank / UPI accounts in the payment dialog.

After a successful save the server dispatches a WhatsApp PDF receipt when the customer has a mobile number on file.

---

## 4. Purchase Invoice

**Menu → Purchase**

1. Select the **supplier**, then enter the supplier invoice number and date.
2. Add items — purchase rate, quantity, free quantity, tax and MRP.
3. Purchase rates propagate to the product price master; selling rates set here are reused on future sales.
4. Margin and landed cost are shown per line.
5. `F2` saves, `F3` saves and prints.
6. A **credit** purchase automatically raises the supplier payable in the party ledger.

---

## 5. Returns

- **Sale Return** — *Menu → Sale Return*. Pick the original invoice, select the lines being returned, choose **Refund** or **Exchange**, then `F2` / `F3`.
- **Purchase Return** — *Menu → Purchase Return*. Same flow against a purchase invoice.

Stock, ledgers and cash / bank accounts are adjusted by the server in a single transaction.

---

## 6. Franchise Sale

**Menu → Franchise Sale** — warehouse-to-store billing at the wholesale rate. The receiving store books that wholesale rate as its purchase rate. The screen mirrors the Sale Invoice, including printing.

---

## 7. Products, Stock and Barcodes

- **Items List** — product master: name, code, HSN, tax rate, MRP, purchase and selling rates.
- **Stock** (`F9`) — live quantity per product per location, with negative-stock highlighting.
- **Barcode Print** — labels for a single product.
- **Bulk Barcode** — label runs for many products at once.
- **Transfer Stock** — move stock between warehouse and stores; visible in the Transfer Report.

---

## 8. Parties

**Menu → Parties** — customers and suppliers with a derived live balance. Supplier payable and customer receivable are computed from invoices, payments and returns, so the ledger cannot drift away from the documents.

---

## 9. Cash Management

| Screen | Purpose |
|--------|---------|
| **Cash & Bank** | Cash, bank and UPI accounts; adjustments, transfers, account statements |
| **Cash Tally** | Open and close the daily cash session with denomination counting |
| **Cash ↔ Online** | Record cash-to-online and online-to-cash exchanges |
| **Cash Advances** | Staff cash advances, recovered through payroll |

> **Session close rule:** store users may close a cash session only after **19:00 IST**. Super Admin is exempt.

---

## 10. Expenses

**Expenses** — payable-account model: create an expense account, post entries against it, then settle them (FIFO allocation). Cash / bank / UPI / cheque settlements post to Cash & Bank; exchange settlements post against a sale invoice.

---

## 11. Staff and Payroll

- **Staff List** — staff master, scoped by store.
- **Attendance** — daily attendance, overtime, penalties.
- **Salary & Payroll** — monthly salary run with incentive fold-in, auto-overtime, partial payment, penalties and period locking. Salary slips print from the same screen.
- **Incentives** — target versus achievement per salesman, sourced from sale attribution.

---

## 12. Reports

Every report shares the same filter bar (date range, store, financial year, search), pagination and export.

| Report | Shows |
|--------|-------|
| **Day Book** | Daily snapshot: sales split, gross to net profit, cash / bank ledger, collections and payments |
| **Sales List / Purchase List** | Document-level lists with drill-down to the original invoice |
| **Franchise Sale List / Franchise Report** | Warehouse-to-store billing |
| **Profit Report** | Batch-cost / FIFO profit, net of GST and returns, by summary and by product |
| **Product-wise Sales / Purchase** | Quantity and value per product |
| **Transfer Report** | Stock movement between locations |
| **Inventory / Stock Report** | Current stock from batches, movements, damage and adjustments |

Use the **Export** button on any grid for Excel / CSV output.

---

## 13. Settings

Available to Super Admin and to users holding the relevant module rights.

- **Business Settings** — firm name, GSTIN, address, and the print template per module (Thermal 80 mm / A5 / A5 KOT).
- **Warehouse / Stores** — locations and their scope.
- **Users** — user accounts, store assignment, role. A super admin can also reset any other user's password from the **🔑 Password** action; the reset signs that user out of all devices. See [Roles and Permissions](05-ROLES-AND-PERMISSIONS.md).
- **Roles & Permissions** — module-wise permission matrix.
- **Financial Years** — create and select the active financial year; reports are scoped by the selected year.

---

## 14. Printing

| Template | Typical use |
|----------|-------------|
| Thermal 80 mm | Counter billing on a thermal roll printer |
| A5 Portrait | Standard invoice / return copy |
| A5 KOT | Picking / packing slip |
| A4 | Purchase invoice copy |

The default template per module is set in **Business Settings**; the print dialog allows a per-document override.

---

## 15. Daily Working Routine

1. Open the cash session in **Cash Tally** at the start of the day.
2. Bill through **Sale** (`F2` / `F3`).
3. Book incoming stock through **Purchase**.
4. Record returns as they occur.
5. Settle expenses and record collections.
6. Review the **Day Book** at end of day.
7. Close the cash session after 19:00 IST with the denomination count.
