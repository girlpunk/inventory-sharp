# 06 — Container inventory (§6)

The core workflow: physically go through a container, scan everything inside, and get a live "found / not yet found / unexpected" report. A run is persisted (resumable across sessions), every scan is a normal `LabelScan` linked to the run, unexpected items can be re-homed, and missing items get flagged with a follow-up alert when they're later scanned.

**Current state:** `Item/{id}/reconcile` (a broken stub: double-injected `IItemService`, no scan integration) is the placeholder. No `InventoryRun` model, no missing-item concept, no `Item.Missing`.

---

- [ ] **C-01 — InventoryRun + InventoryRunItem models, migration, commands, and service**
  - **Deps:** F-01
  - **Context:** §6: start an `InventoryRun` for a container; expected contents = **direct children only** (nested containers appear as expected items, their contents are not checked); every scan during the run is a normal `LabelScan` linked to the run; run persisted and resumable across sessions.
  - **Task:**
    1. Models (`Data/Models/`): `InventoryRun : BaseModel` — `Guid ContainerItemId` (required), `DateTimeOffset Started`, `DateTimeOffset? Finished`, `string? SummaryNotes`, nav `Items` (run items), nav `Scans`. `InventoryRunItem : BaseModel` — `Guid InventoryRunId` + nav run, `Guid ItemId` + nav item, `string Status` (Found / Missing / Unexpected / Extra), `DateTimeOffset? ResolvedAt`, `Guid? ResolvedByScannerId?` (omit if not needed), nav `Label` (the label it was matched by, nullable).
       Keep `Status` as a string column with a `RunItemStatus` enum in Abstractions (same style as `LabelType`); add index on `(InventoryRunId, ItemId)` unique per run (an item can't be both found and unexpected in one run).
    2. Migration (EF Core): the two tables; **also add `Guid? InventoryRunId` to `LabelScan`** + nav `InventoryRun` (nullable; plain scans have none) — one migration covering all §6 schema.
    3. ViewModels (`Abstractions/ViewModels/`): `InventoryRunView` (Id, ContainerItemId, ContainerName?, Started, Finished, Status: Open/Finished, FoundCount, MissingCount, UnexpectedCount — counts computed in service, not stored), `InventoryRunItemView` (Id, InventoryRunId, ItemId, ItemName?, Status, ResolvedAt, LabelId?).
    4. Commands (`Abstractions/Command/`): `StartInventoryRunCommand` (ContainerItemId), `RecordInventoryScanCommand` (InventoryRunId, Identifier?/LabelId? — same shape as `ScanLabelCommand`, plus geo/scanner fields), `ResolveUnexpectedItemCommand` (InventoryRunItemId, Action: MoveToRunContainer | MoveToParent | RecordOnly, NewParentId?), `MarkItemMissingCommand` (InventoryRunItemId), `FinishInventoryRunCommand` (InventoryRunId, Notes?). All `[MemoryPackable]`.
    5. `IInventoryRunService` in Abstractions `Service/` (ICRUDService-like: `Count`/`List`/`Get`/`GetOpen(itemId)` computes; the five command handlers) and `InventoryRunService` in server `Services/`:
       - `Start`: create run; snapshot expected items = `items.Where(i => i.ParentId == containerItemId)` → one `InventoryRunItem` per expected item with Status = Missing (i.e. "not yet found") — direct children only.
       - `RecordInventoryScan`: resolve label (reuse the resolution logic from `LabelService.Scan` — extract a shared `LabelResolver` static/internal helper used by both services), create a normal `LabelScan` with `InventoryRunId` set (reuse the scan-creation code path, e.g. make `LabelService.Scan` accept the run id or call the shared helper), then update the run item: expected+found → Status Found (ResolvedAt); not expected → create/merge InventoryRunItem Status Unexpected (don't duplicate if the same item is already unexpected).
       - Invalidation: run List/Count/Get + the item's computes (extend the pattern in `TagService`).
  - **Files:** `BlazorInventory/BlazorInventory/Data/Models/{InventoryRun,InventoryRunItem}.cs`, `LabelScan.cs` (+InventoryRunId), `BlazorInventory.Abstractions/ViewModels/`, `BlazorInventory.Abstractions/Command/`, `BlazorInventory.Abstractions/Service/IInventoryRunService.cs`, `BlazorInventory/BlazorInventory/Services/{InventoryRunService,LabelService}.cs`, new migration, `Program.cs` (register service).
  - **Acceptance:** starting a run for a container with N direct children produces a persisted run with N "not yet found" entries; scanning an expected item marks it found; scanning an unknown item adds it as unexpected; a scan created during a run shows up in the normal scans list **and** is linked to the run; all of this is resumable after a page reload/server restart.
  - **Verify:** `dotnet build`; unit tests: start → expected snapshot correct (direct children only — a nested container is one expected item, its own children are not listed); record-scan transitions. Deploy: run a full inventory in the test env.

- [ ] **C-02 — Inventory UI: live report, run pages, scan scoped to the run**
  - **Deps:** C-01
  - **Context:** §6: live report with three lists (found / not yet found / unexpected) + final summary; run persisted/resumable. The dashboard's "Reconcile Location" button and `/Item/{id}/reconcile` are the broken placeholders to replace.
  - **Task:**
    1. `Pages/Inventory/Index.razor` — list of runs (open first, then finished, newest first): container name, status, started, found/total progress.
    2. `Pages/Inventory/Start.razor` (`/Inventory/Start/{containerId:guid}`) — confirm container, show expected count, Start button → C-01 start command.
    3. `Pages/Inventory/Details.razor` (`/Inventory/{id:guid}`) — the live report: three AntDesign `List`s side by side (Found / Not yet found / Unexpected), each row = item name + (found: when + which label). **Live**: recomputes after every scan because the scan command invalidates the run computes (C-01) — verify the compute refreshes without a manual page reload.
    4. Scan integration: when a run is open, scanning in the `WebScan` modal (header) offers "record into run {container}" — or simpler: the Details page embeds the scan UI directly (manual identifier input + camera), calling `RecordInventoryScanCommand`. Pick the simpler one at implementation; both must keep the normal "no run" scan path working.
    5. Wire dashboard "Reconcile Location" → `/Inventory/Start/{id}` for the currently relevant container (needs a container picker — a simple `a-select` of items with children suffices); delete `Pages/Item/Reconcile.razor` (the stub) and its route.
    6. Nav: add "Inventory" to the real menu (F-05).
  - **Files:** `BlazorInventory.Client/Pages/Inventory/{Index,Start,Details}.razor` (+ `.cs`), delete `Pages/Item/Reconcile.razor`, `Pages/Index.razor`, `Layout/MainLayout.razor`.
  - **Acceptance:** full loop in the test env: start run → scan some items → three lists update live → finish → summary visible; refreshing the page mid-run resumes the same run; the broken Reconcile page is gone.
  - **Verify:** `dotnet build`; deploy + walk through a real inventory with a real container in the test env (the acceptance list is the manual test).

- [ ] **C-03 — Unexpected-item actions (move here / move elsewhere / just record)**
  - **Deps:** C-02, I-03
  - **Context:** §6: for an unexpected item in the report: move it into the container (set parent), move it elsewhere (parent picker), or just record it.
  - **Task:**
    1. In the Unexpected list (Inventory Details page), per row: three actions — "Move here" (sets parent = run's container), "Move elsewhere…" (modal with the parent picker component from I-03), "Just record" (marks ResolvedAt, no move).
    2. All three call `ResolveUnexpectedItemCommand` (C-01); "Move here" / "Move elsewhere" execute the parent change via the I-03 `SetItemParentCommand` inside the run's command handler (one transaction).
    3. Resolved rows move to a small "Resolved" section (or collapse into Found/Unexpected with a resolved badge).
  - **Files:** `BlazorInventory.Client/Pages/Inventory/Details.razor(.cs)`, `BlazorInventory/BlazorInventory/Services/InventoryRunService.cs` (ResolveUnexpectedItemCommand implementation).
  - **Acceptance:** unexpected item moved into the container appears under it in the tree (I-02) and in the run as resolved; "move elsewhere" works with any valid parent; "just record" leaves the item where it is; the item's scan history shows the scan that surfaced it.
  - **Verify:** `dotnet build`; unit test for the Resolve command (each action → correct parent/DB state); deploy + test all three actions.

- [ ] **C-04 — Missing items: flag, follow-up alert, clear-on-find**
  - **Deps:** C-01
  - **Context:** §6: items never found in a run get marked missing (`Item.Missing` + `MissingSince` + expected container); **scanning a missing item later shows an alert** ("expected in {container} since {date}") and prompts to set its new parent from the current scan context (the inventory container or the scanner's `ParentItemId`); confirming clears the flag.
  - **Task:**
    1. Migration: `Item` + `bool Missing` (default false), `DateTimeOffset? MissingSince`, `Guid? MissingExpectedContainerId` (the container it was expected in when marked missing) + indexes on `Missing`.
    2. `MarkItemMissingCommand` (C-01): called from the run UI — each "not yet found" row gets a "Mark missing" action (confirm dialog). Sets the three fields; run item Status → Missing; invalidates the item's computes.
    3. **Missing-item alert in `WebScan`**: after a successful scan, if the scanned item has `Missing == true` → show a prominent alert (AntDesign `Alert` type=error) above the results: "This item was marked missing on {date} (expected in {container name})." Two buttons: "Set new parent: {suggested}" (suggestion = the active inventory run's container if scanning during a run, else the scanner's `ParentItemId` if set, else none → fall back to "Record only") and "Record scan only". Confirming: `SetItemParentCommand` (I-03) + clear `Missing`/`MissingSince`/`MissingExpectedContainerId` (new command or extend the scan command — decide at implementation; one transaction), invalidates item computes + any open run's computes.
    4. Item details page: show the missing state (red tag "Missing since {date}, expected in {container}") when set.
    5. Item list: add an optional "Missing only" filter toggle.
  - **Files:** `BlazorInventory/BlazorInventory/Data/Models/Item.cs` + migration, `Abstractions/Command/` (mark-missing + clear), `BlazorInventory.Abstractions/Service/` (extend IItemService or IInventoryRunService), `BlazorInventory/BlazorInventory/Services/{ItemService,InventoryRunService,LabelService}.cs`, `BlazorInventory.Client/WebScan.razor(.cs)`, `Pages/Item/{Details,Index}.razor`.
  - **Acceptance:** finishing a run with items unfound → "mark missing" works; scanning one of them later shows the alert with correct date/container; confirming sets the parent (visible in the tree) and clears the flag; the item page no longer shows missing state.
  - **Verify:** `dotnet build`; unit test the flag transitions (mark → alert condition → clear); deploy + full missing-item loop in the test env.

- [ ] **C-05 — Run summary + JSON/CSV export**
  - **Deps:** C-02
  - **Context:** §6: run summary in-app + export JSON/CSV.
  - **Task:**
    1. `FinishInventoryRunCommand` (C-01): sets `Finished`, computes final counts. Details page shows a summary block when finished: totals + per-status item lists + duration.
    2. Export buttons on the Details page (finished or open): "Export JSON" / "Export CSV" — built client-side from the run's compute result (the `InventoryRunView` + item rows): JSON = the raw rows; CSV = `item_id,item_name,status,scanned_at,label_identifier,latitude,longitude` (unexpected/missing rows have blank scan columns). Trigger a browser download via JS interop (`URL.createObjectURL` + anchor click — a tiny `DownloadJs` helper in `Client/wwwroot/js/`).
  - **Files:** `BlazorInventory.Client/Pages/Inventory/Details.razor(.cs)`, `BlazorInventory.Client/wwwroot/js/download.js`, `BlazorInventory/BlazorInventory/Services/InventoryRunService.cs`.
  - **Acceptance:** finished run shows summary; both exports download and parse (CSV opens in a spreadsheet with one row per run item; JSON round-trips).
  - **Verify:** `dotnet build`; deploy; export a real run, check both files.
