# 12 — Fixed readers & laundry (future track)

Everything in this file is **[FUTURE]** — requirements §12 explicitly defers fixed readers to post-v1, and the laundry plugin depends on them. The seam to keep alive in v1 is `Scanner.ParentItemId` (a fixed reader sits inside a container, so its location is known) — that's item I-03's territory. These items are sequenced so the API/hardware work can start as soon as the decision is made, without blocking anything else.

**Current state:** `Scanner` model already has `ParentItemId` (unused by any UI). No batch-scan endpoint. No laundry logic.

---

- [ ] **H-01 — [FUTURE] Batch-scan endpoint**
  - **Deps:** R-01 (REST plumbing), S-01 (device identity — a batch carries one `scannerDeviceId`)
  - **Context:** §12: v2 batch-scan endpoint — a laundry load = many tags in one burst from a fixed reader; pushing them one-by-one over individual REST calls is wasteful and breaks atomicity.
  - **Task:**
    1. `POST /api/v1/scans/batch` — body: `{ scannerDeviceId, items: [{ identifier | labelId, latitude?, longitude? }] }` (cap the batch, e.g. 500; reject with 413 beyond).
    2. Implementation: one DB transaction; each entry goes through the same resolution path as `LabelService.Scan` (shared `LabelResolver` from C-01); response: `{ results: [{ identifier, status: "ok" | "unknown-label" | "error", scanId?, itemId? }] }` — **per-item results, the batch never fails atomically on one unknown label** (only on infrastructure errors).
    3. Unit/integration test: batch with a mix of known/unknown identifiers → correct per-item statuses, scans persisted, one transaction.
  - **Files:** `BlazorInventory/BlazorInventory/Api/V1/ScansController.cs` (or a `BatchScansController`), `Services/LabelService.cs` (expose the shared scan-creation path), test project.
  - **Acceptance:** a 100-entry batch of real identifiers lands as 100 scans in one request with correct per-item results; unknown labels don't block the rest.
  - **Verify:** `dotnet build`; run tests; deploy; curl a generated batch.

- [ ] **H-02 — [FUTURE] Fixed-reader hardware integration**
  - **Deps:** H-01
  - **Context:** §12: fixed readers are hardware (e.g. an RFID portal/panel at a location) with a small companion process that pushes scan batches to the API with a fixed `ScannerId`/`scannerDeviceId`; `Scanner.ParentItemId` pins the reader to a location, so scans from it carry implied location (the item's *where*) without GPS.
  - **Task (when hardware/companion is chosen):**
    1. Register the reader as a `Scanner` row (S-04) with `ParentItemId` = the container it's mounted in and a stable `DeviceId` (S-01).
    2. Companion app (out of repo or a small service in this repo — decide at implementation): read the local reader, debounce/dedupe bursts (same tag repeated within N seconds = one scan), push via H-01 with retry + backoff, queue locally when the API is down.
    3. Scans from a fixed reader: `Scanner.Latitude/Longitude` (static coordinates, S-02) are used as the scan's geo; the scan's item-location semantics: a scan by a reader whose `ParentItemId` is set is strong evidence the item is *at* that container — **do not auto-move items** (plain scans never change parent, §5); instead surface it in the UI (scan history) and let the inventory flow (C-04) act on it.
    4. Auth: the companion authenticates as a service (R-07 client credentials) — this is what R-07 is for.
  - **Acceptance:** a reader at a container produces a clean batch of scans (no duplicates from tag flutter); items scanned there show the reader's location in history; an API outage + recovery loses no scans.
  - **Verify:** build the companion (or test with a simulated reader script); deploy; run a real load through the reader.

- [ ] **H-03 — [FUTURE] Laundry plugin**
  - **Deps:** H-01, H-02, P-01 (plugin foundation)
  - **Context:** §9: laundry — batch RFID load → wash program + problematic items; tags `laundry:program` (JSON) + `laundry:flags`; long-term consumer of the fixed-reader batch flow.
  - **Task:**
    1. `Plugins/LaundryPlugin.cs` (P-01 pattern), `TagNamespace = "laundry"`:
       - `laundry:program` (JSON value, T-01) per garment/item: e.g. `{ "maxTempC": 40, "spin": 800, "delicate": true }`.
       - `laundry:flags` (JSON array): e.g. `["stain", "separate", "dry-clean-only"]` — problematic items.
    2. **Load report** (the core): when a batch scan from the laundry reader (H-02) completes — or on demand from a "Laundry" page — the plugin produces: the items in the load, each with its flags, and the **recommended program = the strictest compatible combination** (min temp, min spin, any `delicate`/`dry-clean-only` flag wins → if any item is dry-clean-only, the recommendation is "do not machine wash").
    3. UI: a "Laundry" page (or a section on the reader's container item page): the current load (items scanned at that reader since the last empty scan), flag warnings highlighted, recommended program, "clear load" action.
    4. Event subscriber: on batch/scan events at the laundry reader, emit notifications for flagged items ("{item} has a dry-clean-only flag — remove before washing").
    5. Tags are editable via the T-02 tag editor (program JSON edited as raw JSON in v1 — a structured form is a nice-to-have, note it).
  - **Acceptance:** a simulated laundry load of mixed items (one delicate, one dry-clean-only, rest normal) → report recommends "do not machine wash" and lists the dry-clean item; removing that item (or scanning it elsewhere) changes the recommendation to the strictest remaining program; flags surface as notifications.
  - **Verify:** `dotnet build`; unit test the program-combination logic (pure function — table of program sets → expected recommendation); deploy; simulate a load via H-01 with the laundry reader's scanner.
