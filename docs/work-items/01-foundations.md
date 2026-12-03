# 01 — Foundations

Must-fix items before new features (requirements §15). Everything else in the
plan builds on these.

## Items

- [X] **F-01 — Generate a GUID on create (the ID bug)**

  **Deps:** none

  **Context:** `BaseModel.Id` is marked `[DatabaseGenerated(DatabaseGeneratedOption.Identity)]`,
  which is inert on PostgreSQL, and no code in the repo ever calls `Guid.NewGuid()`.
  The create branch of `CRUDService.Update` (`BlazorInventory/BlazorInventory/Services/CRUDService.cs`,
  the `command.Obj.Id == null` path, ~line 117) builds the entity with
  `typeof(TModel).CreateInstance()`, so every created row gets `Id = Guid.Empty`.
  Confirmed in the live DB: rows exist with the empty GUID as primary key.

  **Task:**
  1. In the create branch of `CRUDService.Update`, set `item.Id = Guid.NewGuid();`
     before `DbSet(dbContext).Add(item)`.
  2. Do **not** change the update branch, `Delete`, or the invalidation logic —
     the existing `context.Operation.Items.KeylessSet(item.Id)` after
     `SaveChangesAsync` will then store the real id (fixing the broken
     invalidation `KeylessGet` that was one of the 1291ec9 suspects).
  3. Optionally delete the rows that currently carry `Guid.Empty` in the test DB
     (`DELETE FROM items WHERE id = '00000000-0000-0000-0000-000000000000';` etc.) —
     do this manually in the test environment, not in code.

  **Files:** `BlazorInventory/BlazorInventory/Services/CRUDService.cs`

  **Acceptance:**
  - Creating an item, label, scan, or any other entity produces a row with a
    non-empty random GUID.
  - The returned view model carries the new non-empty `Id`.
  - No new row is ever created with the empty GUID.

  **Verify:** Deploy, create an item in the UI, then
  `psql: select id, created from items order by created desc limit 1;` — the id is a
  real GUID. Also create a label from the item-create flow and check
  `itemlabels.id`.

- [X] **F-02 — Confirm the empty-lists-on-first-load fix, remove TEMP DIAGNOSTIC code**

  **Deps:** none (the suspected fixes landed in commit `1291ec9` and are deployed;
  this item is the confirmation + cleanup)

  **Context:** After a server restart, the first load of any Fusion-computed list
  (items, labels, scans, dashboard) showed "No items found"; a refresh or any write
  made the data appear. `1291ec9` addressed: circuit-scoped session/`CircuitHub`
  initialization (restored in `Components/Routes.razor.cs`), `CRUDService.Update`
  never `KeylessSet`-ing the row id, `LabelService.Scan` invalidation reading from
  the wrong items bag, and a duplicate `AddOperationReprocessor()` registration.
  Temporary diagnostic logging is still in place, marked `TEMP DIAGNOSTIC`.

  **Task:**
  1. In the deployed test environment: deploy a fresh build, restart the app, then
     load `/`, `/Item/`, `/Scan/{...}` (or any list) and the dashboard **without
     refreshing** — the data must appear on first paint. Repeat after a second
     restart to be sure it is stable.
  2. If first load is still empty, stop here and debug (this item is not done);
     otherwise remove **all** `TEMP DIAGNOSTIC` code:
     - `BlazorInventory/BlazorInventory/Services/CRUDService.cs` — four `Log.LogWarning`
       blocks and the `GetDiagnosticSessionId()` helper
     - `BlazorInventory/BlazorInventory/Services/LabelService.cs` (~line 54)
     - `BlazorInventory/BlazorInventory/Components/Routes.razor.cs` (~line 21)
     - `BlazorInventory/BlazorInventory/Components/Account/ExternalLogin.razor` (~line 111)
  3. Leave `BlazorInventory/BlazorInventory/Components/DebugRoutes.razor` (has a
     `DIAG` log without the TEMP marker) and any non-TEMP logging untouched.

  **Files:** the four files above

  **Acceptance:**
  - First page load after a restart shows data on every list page (no refresh needed).
  - `grep -r "TEMP DIAGNOSTIC" --include='*.cs' --include='*.razor'` returns nothing.
  - Build green.

  **Verify:** Restart the test environment, hard-refresh, and load each list page
  once. Also confirm `1291ec9`'s circuit fix still behaves: no console errors on
  first load in the browser devtools.

- [ ] **F-03 — Add a test project with first unit tests**

  **Deps:** none (do after F-01 so the first tests can pin that fix)

  **Context:** No test project exists. `BlazorInventory.Abstractions` (repo root)
  holds pure types (commands, view models, `LabelType`, `ScanLabelResult`) that are
  easy to test; the server project needs EF + a database for service tests
  (PostgreSQL is unavailable locally — service tests can use EF Core InMemory or
  SQLite in-memory where semantics are sufficient).

  **Task:**
  1. Create `BlazorInventory.Tests/BlazorInventory.Tests.csproj` (xUnit, net10.0),
     referencing `BlazorInventory.Abstractions` and (as needed) the server project.
     Add it to `inventory-sharp.sln`.
  2. First tests:
     - `LabelType` flag values (QR=1, UHF=2, RFID=4, GS1=8) and combinations
       (`QR | GS1`).
     - `UpdateCommand<T>` semantics: `Obj` required, `Obj.Id == null` means create.
     - `BaseViewModel`/view model shape sanity (e.g. `ItemView` has `Id`, `ParentId`).
  3. Keep the suite fast and dependency-free (no network, no real DB).

  **Files:** new `BlazorInventory.Tests/` project; `inventory-sharp.sln`

  **Acceptance:**
  - `dotnet test` passes with ≥ 3 meaningful tests.
  - The project is in the solution and does not affect the main build/CI (CI
    still builds the server csproj; adding a `dotnet test` step to the workflow is
    optional follow-up).

  **Verify:** `dotnet build inventory-sharp.sln && dotnet test` locally; push and
  confirm CI is green.

- [X] **F-04 — `Updated` timestamp on all entity models**

  **Deps:** F-01 (so created rows have real ids)

  **Context:** Requirements §15.3: every entity model needs an `Updated` timestamp
  — it enables incremental sync for the WASM/offline work (§14 / file 11) and
  future change feeds. Currently models only have `Created`/`Scanned`/`Uploaded`.

  **Task:**
  1. Add `DateTimeOffset Updated` to `BlazorInventory/BlazorInventory/Data/Models/BaseModel.cs`
     (covers `Item`, `ItemLabel`, `ItemPhoto`, `LabelScan`, `Scanner`).
  2. `ItemTag` does **not** derive from `BaseModel` — add `Updated` to it directly
     (`BlazorInventory/BlazorInventory/Data/Models/ItemTag.cs`).
  3. Set it on write:
     - `CRUDService.Update` — both create and update branches: `item.Updated = DateTimeOffset.UtcNow;`
       before `SaveChangesAsync`.
     - `LabelService.Scan` — set on the new `LabelScan` row.
     - `TagService` — set on upsert.
  4. Add a migration (new file in `BlazorInventory/BlazorInventory/Data/Migrations`):
     `updated` column on `items`, `itemlabels`, `itemphotos`, `labelscans`,
     `scanners`, `itemtags`.
  5. View models: add `Updated` to
     `BlazorInventory.Abstractions/ViewModels/BaseViewModel.cs` (propagates to
     `ItemView`, `ItemLabelView`, `LabelScanView`, `ItemPhotoView`, `ScannerView`,
     `ForeignServerView` by name matching) and to `ItemTagView` (it does not
     derive from `BaseViewModel`).

  **Files:** the models above, `CRUDService.cs`, `LabelService.cs`, `TagService.cs`,
  `BaseViewModel.cs`, `ItemTagView.cs`, new migration

  **Acceptance:**
  - Every inventory table has a non-null `updated` column after migration.
  - Creating or editing a row updates it; `updated >= created`.
  - The value appears in the corresponding view models (Mapster name matching
    picks it up — verify in one list page).

  **Verify:** `psql: \d items; \d itemlabels; \d itemtags;` show `updated`. In the
  test environment, create an item, then edit it; confirm `updated` moved past
  `created`.

- [ ] **F-05 — UI cleanup: demo menu, placeholder search, demo footer**

  **Deps:** none (the full multi-field search lands later as I-04)

  **Context:** `BlazorInventory/BlazorInventory.Client/Layout/MainLayout.razor`
  contains demo content: the menu only has "Items" as a real entry (plus a
  "Parent" submenu with "Submenu 1"/"Submenu 2" and an "Item 3" entry), the
  header search input has **no handler**, and the footer has dummy
  Products/Solutions/Company/Legal links. The dashboard
  (`BlazorInventory/BlazorInventory.Client/Pages/Index.razor`) has four dead
  placeholder buttons. `/Item/`'s empty-state "Create Now" has no click handler.
  The item-details Delete button has no confirmation.

  **Task:**
  1. Menu: replace the demo items with real navigation: **Items** (`/Item/`),
     **Labels** (`/Label/` — the list page lands in L-03; until then link it and
     accept a 404, or leave it out and add it in L-03), **Scans** (link to
     `/Item/` filter? keep it simple: add **Scans** only once L-03/S-03 give it a
     home — for now add Items only, plus whatever is live).
  2. Search: wire the header input to navigate to `/Item/?q=<term>`; implement a
     basic `Task<ICollection<ItemView>> Search(string q, ...)` compute in
     `ItemService` matching `Name`/`Description` (ILIKE); the items page reads the
     `q` query param and shows matching results (clear link to remove the
     filter). I-04 extends this to label codes and tags.
  3. Footer: remove the dummy link columns; keep only the version line (or remove
     the footer entirely).
  4. `/Item/` empty state: "Create Now" → navigate to `/Item/Create`.
  5. Item-details Delete: wrap in an AntDesign `Popconfirm`/modal.
  6. Leave the dashboard's four buttons as-is for now — each is wired by its own
     feature item (Look Up Item → L-01, Move Item → I-03, Reconcile Location →
     C-02, Print Labels → L-06).

  **Files:** `Layout/MainLayout.razor` (+ `.cs` if needed), `Pages/Index.razor`,
  `Pages/Item/Index.razor` (+ `.cs`), `Pages/Item/Details.razor`,
  `BlazorInventory.Abstractions/Service/IItemService.cs`,
  `BlazorInventory/BlazorInventory/Services/ItemService.cs`

  **Acceptance:**
  - No demo menu items, no dead footer links, no dead "Create Now".
  - Header search filters the items list by name/description and can be cleared.
  - Deleting an item requires confirmation.
  - Build green; CI green.

  **Verify:** In the test environment: use the header search with a known item
  name; confirm the demo menu/footer are gone; try deleting an item and confirm
  the confirmation dialog.
