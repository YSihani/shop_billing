# Counter: Shopkeeper Billing and Inventory (Blazor, .NET 10)
 
An all-in-one billing and stock app for a single shop. One set of screens, **no separate admin module and no roles**: whoever uses the counter terminal can bill, manage stock, book purchases and read reports.
 
Status: **proof of concept**. It covers the core counter workflow end to end but is not production-hardened (see [Known limitations](#known-limitations)).
 
---
 
## Features
 
| Area | What it does |
|---|---|
| **Billing** | Build a bill by scanning a barcode or searching by name. Edit quantity and selling price per line, add a bill-level discount and an optional customer name or phone. |
| **GST** | Per-product GST slab (0, 5, 12, 18, 28%). Prices are GST-inclusive; the bill shows taxable value, CGST and SGST. |
| **Hold / Save** | Hold a half-built bill and resume it later (held bills are stored in the database). Saving a bill gives it a number (`INV-yyyyMMdd-NNNN`) and deducts stock. |
| **Payments** | Split a bill across cash, UPI and card. Leave all blank for full cash. Any unpaid balance is recorded as credit (due). |
| **Barcode scanner** | Camera scan through the browser, or a USB/Bluetooth scanner typing into the search box. Unknown barcode opens the Add product form with the code filled in. |
| **Inventory** | In-store product list with barcode, selling price, cost, GST %, stock and a low-stock alert level. Add, edit, delete. |
| **Purchase bill** | Add stock from a supplier's bill by scanning items or pasting lines. Saving raises stock and updates cost price. |
| **All bills** | Searchable list of saved bills. Open one for the full tax-invoice breakdown and payment split. |
| **Daily report** | Pick a date: sales, bill count, GST collected, discounts, purchases booked, totals by payment mode, credit due, top sellers and low-stock items. |
 
---
 
## Tech stack
 
- **.NET 10** (LTS), ASP.NET Core **Blazor Web App**, interactive **server** render mode (prerendering off)
- **EF Core 10** with **SQLite** (file `shop.db`, created on first run)
- Plain CSS (light and dark mode via `prefers-color-scheme`) and one small JavaScript file for camera scanning
- No external UI libraries
 
---
 
## Run it
 
Requirements: .NET 10 SDK.
 
```bash
dotnet run
```
 
Open the `https://localhost:xxxx` URL printed in the console. On first run the database is created and seeded with five sample products.
 
Camera scanning needs **HTTPS or localhost** and a browser with the `BarcodeDetector` API (Chrome or Edge). USB and Bluetooth scanners work in any browser because they just type the code and press Enter.
 
---
 
## Project structure
 
```
ShopBilling/
├── Program.cs                      Service registration, DB creation and seed, middleware
├── Data/
│   └── Models.cs                   Entities, AppDb (DbContext), Seed data
├── Services/
│   └── BillingService.cs           All business logic + CartState + Fmt helper
├── Components/
│   ├── App.razor                   HTML shell, render mode, scripts
│   ├── Routes.razor                Router
│   ├── Layout/MainLayout.razor     Header and navigation
│   └── Pages/
│       ├── Billing.razor           "/"          counter screen
│       ├── Inventory.razor         "/inventory" product list and form
│       ├── Purchase.razor          "/purchase"  stock in from supplier bill
│       ├── Bills.razor             "/bills" and "/bills/{id}"
│       └── Report.razor            "/report"    daily report
└── wwwroot/
    ├── app.css                     Styles
    └── scanner.js                  Camera barcode scan (JS interop)
```
 
### How the pieces fit
 
- **Pages** hold only UI state and call `BillingService`.
- **`BillingService`** owns every rule and database write. It uses `IDbContextFactory<AppDb>` (the recommended pattern for Blazor Server) and creates a short-lived context per operation.
- **`CartState`** is the bill currently on the counter. It is registered **scoped**, so it lives per browser circuit. It is not persisted: refreshing the page loses an unsaved cart (use **Hold** to keep it).
- **`scanner.js`** exposes `shopScan.scan()`, called from Razor pages via `IJSRuntime`. It returns the scanned code, `null` if cancelled, or `ERR:unsupported` / `ERR:denied`.
 
---
 
## Data model
 
| Entity | Purpose | Key fields |
|---|---|---|
| `Product` | Item master and live stock | Barcode, Name, Price (MRP, GST-inclusive), Cost, Gst, Stock, MinStock |
| `Bill` | Saved sale | No, CreatedAt, Customer, SubTotal, Discount, Taxable, GstAmount, Total, Cash, Upi, Card, Due |
| `BillLine` | Line on a saved bill (snapshot of name, GST, MRP and price at sale time) | ProductId, Name, Gst, Qty, Mrp, Price |
| `HeldBill` | Parked bill | Customer, Discount, Items, Total, CartJson |
| `PurchaseBill` | Supplier stock-in | Supplier, InvoiceNo, CreatedAt, Total |
| `PurchaseLine` | Line on a purchase | ProductId, Qty, Cost |
 
`BillLine` and `PurchaseLine` store `ProductId` without a foreign key to `Product`, so deleting a product never breaks old bills.
 
---
 
## Business rules
 
**GST (prices are inclusive)**
1. Subtotal = sum of qty x price for each line.
2. Bill discount is capped at the subtotal. The discounted total is spread across lines in proportion.
3. For each line: `taxable = amount / (1 + gst/100)` and `gst = amount - taxable`.
4. CGST and SGST are each half of the GST amount (intra-state sales only).
 
**Selling price limits** (per line): the price cannot go above the product's list price or below its cost.
 
**Stock**
- Adding to a bill or raising a quantity is blocked beyond available stock.
- Saving a bill re-checks stock and deducts it, inside one database transaction.
- Saving a purchase adds stock and updates the product's cost price, in one transaction.
 
**Payments**
- All three fields blank means full cash.
- Cash entered above the total is treated as change returned.
- UPI plus card above the total is rejected.
- Whatever is unpaid is stored in `Due` and shown as credit on the bill and the daily report.
 
**Purchase paste import**: one item per line as `barcode-or-exact-name, qty, cost`. Commas or tabs work. Items not in the product list are reported so you can add them first.
 
---
 
## Known limitations
 
This is a POC. Before real use, address at least the first four.
 
1. **No authentication.** Fine on a trusted local machine; **not safe on the internet**. Add a login before deploying.
2. **SQLite and `EnsureCreated`.** Switch to SQL Server and EF Core migrations for production.
3. **Never compiled or tested in the authoring environment.** Expect small fixes on first build. There are no automated tests yet.
4. **Single-terminal assumption.** Bill numbers come from a per-day count, so two terminals saving at the same instant could collide. Use a database sequence or counter table for multi-terminal use.
5. No returns or credit notes, no IGST (inter-state), no HSN codes, no round-off line.
6. Credit dues are recorded on the bill but there is no customer ledger or "receive payment" screen.
7. No printing, PDF or sharing of invoices.
8. Purchase bills are entered by scanning or pasting; there is no OCR of a photographed bill.
9. Products must exist before they can be sold or purchased; no bulk product import.
 
---
 
## Deployment notes
 
- **.NET 8 and 9 are out of support (since 10 Nov 2026)**; this project targets .NET 10.
- **Azure App Service (Linux) plus Azure SQL** suits multi-device use. Enable **Web sockets** on the app (Blazor Server needs them), keep one instance or enable session affinity, and store the connection string as `ConnectionStrings__Default` in app settings.
- **Shop PC** deployment keeps working offline. The camera then works only on that PC (localhost) unless you install a certificate for HTTPS on the shop network.
- Keep secrets (connection strings, tokens) out of the repository: user-secrets locally, app settings in the cloud.
 
---
 
## Using this as a POC for the StoreMate billing system
 
The billing module here is deliberately self-contained, so most of it can be lifted into StoreMate.
 
**Directly reusable**
- The rules in `BillingService` and `CartState`: GST calculation, proportional discount, split payments and credit, price limits, stock checks, transactional save, purchase stock-in and the daily report aggregation.
- The entity model for bills, lines, held bills and purchases.
- The scanner flow (scan, look up, add, or create when unknown).
 
**What changes when moving into StoreMate**
- Replace the single-project layout with StoreMate's own layers. `BillingService` would split into application services and repositories, with the rules unchanged.
- Move `CartState` from per-session memory to wherever StoreMate holds a basket (client state or an API-backed draft).
- Replace the "no admin module" assumption with StoreMate's roles and permissions. Here every screen is open to the terminal user; in StoreMate you would gate Inventory edits, purchases and reports by role.
- Add what a production billing system needs: authentication, audit trail of stock changes, returns and credit notes, IGST, HSN codes, invoice printing and a customer ledger for credit.
 
**Suggested next steps for the POC**
1. Add a single shop login and move to SQL Server with migrations.
2. Add unit tests around `CartState.Calc` and `SaveBillAsync` (GST, discounts, payment edge cases, stock).
3. Add returns, invoice PDF or print view, and a customer credit ledger.
4. Decide the StoreMate target shape (Blazor Server as-is, or Web API plus Blazor WebAssembly or mobile client) and move the service layer behind an API.
 
