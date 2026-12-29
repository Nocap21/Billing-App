# Practice Tickets

---

## BUG-1: Sales Report Grand Total card shows subtotal instead of tax-inclusive total

- **Ticket ID:** BUG-1
- **Module:** Reports (Sales Report)
- **Role Affected:** Admin, Billing Staff
- **Priority:** Medium

**Steps to Reproduce:**
1. Log in as Admin or Billing Staff.
2. Ensure at least one finalized invoice exists with GST applied (for example, Subtotal 100.00 and GST 18.00, Grand Total 118.00).
3. Open **Reports → Sales Report** and apply a date range that includes the invoice.
4. Compare the **Grand Total** summary card at the top of the page with the **Grand Total** column in the table below and the **Subtotal** summary card.

**Expected Result:**
The **Grand Total** summary card should display the sum of finalized invoice grand totals including GST (for example, 118.00).

**Actual Result:**
The **Grand Total** summary card displays the same amount as the **Subtotal** card (100.00), omitting GST even though the table rows and Excel export show the full grand total.

---

## FEAT-1: Add Movement Type filter to Stock Ledger

- **Ticket ID:** FEAT-1
- **Module:** Inventory / Stock Ledger
- **Role Affected:** Admin, Billing Staff
- **Priority:** Low

**Description:**
Add a **Movement Type** filter to the Stock Ledger page and its backing API endpoint (`GET /api/stock-ledger`) so users can filter stock movements by type (`All`, `PurchaseIn`, `PurchaseCancel`, `SaleOut`, `SaleCancel`).

**Acceptance Criteria:**
- `GET /api/stock-ledger` accepts an optional `movementType` query parameter.
- Filtering by a valid movement type returns only matching ledger entries with an accurate `totalCount` for pagination.
- The Stock Ledger UI includes a **Movement Type** dropdown in the filter bar alongside Item, From Date, and To Date.
- Clicking **Reset** clears the Movement Type filter back to "All".
- Add integration tests covering filtered results and pagination count.

---

## BUG-2: Billing Staff gets Forbidden when exporting Sales Report to Excel

- **Ticket ID:** BUG-2
- **Module:** Reports (Sales Report Export)
- **Role Affected:** Billing Staff
- **Priority:** High

**Steps to Reproduce:**
1. Log in as a **Billing Staff** user.
2. Open **Reports → Sales Report**.
3. Click **Export to Excel**.

**Expected Result:**
The Sales Report Excel file (`.xlsx`) downloads successfully, matching the permissions for viewing the Sales Report and exporting other reports (such as Stock Report and Outstanding Report).

**Actual Result:**
The export fails with an authorization error (HTTP 403 Forbidden), whereas logging in as **Admin** allows the export to download.

---

## BUG-3: Items form allows saving a negative Reorder Level

- **Ticket ID:** BUG-3
- **Module:** Masters (Items)
- **Role Affected:** Admin
- **Priority:** Medium

**Steps to Reproduce:**
1. Log in as **Admin**.
2. Open **Masters → Items** and click **Add Item** (or edit an existing item).
3. Fill in valid values for Code, Name, Category, Tax Rate, Purchase Price, and Sale Price.
4. Enter `-5` in the **Reorder Level** field and click **Save**.

**Expected Result:**
The form and API should reject negative reorder levels with a validation error, requiring a value of `0` or greater.

**Actual Result:**
The item is saved with a negative reorder level (`-5`) without any client-side or server-side validation error.

---

## FEAT-2: Add Estimated Restock Cost column to Low Stock Report and Excel export

- **Ticket ID:** FEAT-2
- **Module:** Reports (Low Stock Report)
- **Role Affected:** Admin, Billing Staff
- **Priority:** Low

**Description:**
Add an **Estimated Restock Cost** column (`Shortfall * PurchasePrice`) to the Low Stock Report UI, its API response (`GET /api/reports/low-stock`), and its Excel export (`GET /api/reports/low-stock/export`).

**Acceptance Criteria:**
- `LowStockReportRowDto` includes `PurchasePrice` and `EstimatedRestockCost` (`Shortfall * PurchasePrice`, rounded to 2 decimal places).
- The Low Stock Report table displays the **Est. Restock Cost** column formatted to 2 decimal places.
- The Low Stock Excel export includes an **Est. Restock Cost** column formatted as currency and sums the column in the totals row.
- Add integration tests verifying the calculated values in both the JSON report and the Excel export.

---

## BUG-4: Customers search box does not match by phone number

- **Ticket ID:** BUG-4
- **Module:** Masters (Customers)
- **Role Affected:** Admin, Billing Staff
- **Priority:** Medium

**Steps to Reproduce:**
1. Log in as **Admin** or **Billing Staff**.
2. Open **Masters → Customers** and ensure at least one customer has a phone number saved (for example, `9876543210`).
3. Type part or all of that phone number (for example, `98765`) into the search box (which states *"Search customers by name, phone, or GSTIN..."*).

**Expected Result:**
Customers whose phone number contains the search term should appear in the filtered list.

**Actual Result:**
No matching customers are returned when searching by phone number; only name and GSTIN matches appear.

---

## FEAT-3: Add optional Description field to Category master (with migration)

- **Ticket ID:** FEAT-3
- **Module:** Masters (Categories)
- **Role Affected:** Admin (create/edit), Billing Staff (view)
- **Priority:** Low

> **Note:** This ticket includes an EF Core database migration. In a real team workflow, migration changes require senior developer review before merging.

**Description:**
Add an optional **Description** text field (maximum 250 characters) to Categories so admins can record brief notes about each category.

**Acceptance Criteria:**
- `Category` entity has a nullable `Description` property (`nvarchar(250)`), added via a new EF Core migration.
- `CreateCategoryDto`, `UpdateCategoryDto`, and `CategoryDto` include `Description`.
- Whitespace-only values are normalized to `null`; values exceeding 250 characters are rejected with HTTP 400.
- The Categories form includes an optional **Description** input with `maxLength(250)` validation, and the Categories table displays the description (or `-` when empty).
- Add integration tests covering create, update, whitespace trimming, and max-length validation.

---

## BUG-5: Low Stock Excel export shows wrong Shortfall total in footer row

- **Ticket ID:** BUG-5
- **Module:** Reports (Low Stock Export)
- **Role Affected:** Admin, Billing Staff
- **Priority:** Medium

**Steps to Reproduce:**
1. Log in as **Admin** or **Billing Staff**.
2. Ensure at least one active item is at or below its reorder level with non-zero stock (for example, Current Stock `2`, Reorder Level `10`, Shortfall `8`).
3. Open **Reports → Low Stock Report** and click **Export to Excel**.
4. Open the downloaded `.xlsx` file and inspect the **Shortfall** column in the **Total** row at the bottom.

**Expected Result:**
The **Total** row under the **Shortfall** column should equal the sum of the individual item shortfalls above it (for example, `8`).

**Actual Result:**
The **Total** row under **Shortfall** displays a higher number equal to the sum of the **Reorder Level** column (`10`) rather than the sum of the **Shortfall** column (`8`).
