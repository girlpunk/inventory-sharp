# 02 — Items & location

Single-parent containment tree, browsing, search, move, root items (requirements
§2, §3).

**Current state:** items are a flat list (`Pages/Item/Index.razor`); details
(`Pages/Item/Details.razor`) show the parent as a raw `<pre>` GUID; the Create
page's parent picker is commented out; `/Item/{Id:guid}/Edit.razor` is an empty
stub; `ItemService` has a `ListChildren(id)` compute but no ancestors compute;
there is no tree view, no root-item seeding, and no photo upload UI
(`ImagesWidget` is an empty stub, `IPhotoService` is unimplemented).

## Items

- [ ] **I-01 — Item details: clickable breadcrumb containment path**

  **Deps:** F-01

  **Context:** §3: the item details page shows the full containment path as
  clickable breadcrumbs (`World / House / Kitchen cupboard / Shelf 2 / Bag /
  Camera / SD card`), each crumb navigating to that container. Today the parent
  is a raw GUID in a `<pre>`.

  **Task:**
  1. Add a `Task<ICollection<ItemView>> GetAncestors(Guid id, CancellationToken)`
     compute to `IItemService`/`ItemService`: walk `ParentId` up to `null`,
     return root → leaf order. Implement with a single recursive CTE (or a
     bounded loop, max ~50 hops) to protect against data cycles.
  2. On `Pages/Item/Details.razor`, replace the raw GUID with an AntDesign
     `Breadcrumb` of ancestor names linking to `/Item/{ancestorId}`; append the
     current item's name as the last (non-clickable) crumb.

  **Files:** `BlazorInventory.Abstractions/Service/IItemService.cs`,
  `BlazorInventory/BlazorInventory/Services/ItemService.cs`,
  `BlazorInventory/BlazorInventory.Client/Pages/Item/Details.razor` (+ `.cs`)

  **Acceptance:**
  - An item at depth N shows N+1 crumbs; clicking any crumb opens that
    container's details.
  - A root item (no parent) shows a single crumb.
  - A circular parent chain (if seeded manually) does not hang the page (capped
    walk).

  **Verify:** In the test environment, open a deeply nested item (seed a few
  levels if needed via the create page), check crumbs and navigation.

- [ ] **I-02 — Hierarchical tree browsing (folder view)**

  **Deps:** I-01

  **Context:** §3: folder-style hierarchical tree browsing **in addition to** the
  flat list. `ItemService` already has `ListChildren(id)`; a "list roots"
  compute is needed to seed the tree.

  **Task:**
  1. Add a `ListRoots()` compute to `ItemService` (items where `ParentId is
     null`).
  2. On the items page, add a view switch (AntDesign `Segmented`/`Tabs`):
     **List** (existing table) and **Tree**.
  3. Tree: AntDesign `Tree` with lazy loading — load roots on open; expanding a
     node calls `ListChildren(id)`; leaf nodes (no children) show no expand
     arrow (call `ListChildren` on expand to know). Selecting a node navigates
     to `/Item/{id}`.
  4. Keep the flat table fully functional (it stays the default view).

  **Files:** `BlazorInventory.Abstractions/Service/IItemService.cs`,
  `BlazorInventory/BlazorInventory/Services/ItemService.cs`,
  `BlazorInventory/BlazorInventory.Client/Pages/Item/Index.razor` (+ `.cs`)

  **Acceptance:**
  - The tree renders the containment hierarchy; expanding shows direct children
    only; selecting a node opens the item details.
  - The flat list still works; both views reflect the same data (both invalidate
    on the same commands).

  **Verify:** In the test environment, expand the tree down a few levels and
  compare against known data.

- [ ] **I-03 — Move item (explicit parent-set edit)**

  **Deps:** I-01 (parent picker reuse), F-01

  **Context:** §3: move = explicit parent-set edit. `SetItemParentCommand`
  exists in Abstractions but **no `[CommandHandler]` exists anywhere** — this is a
  latent bug: `LabelService.Scan` calls `Commander.Call(SetItemParentCommand)`
  when a scanner has `ParentItemId` set, and it would fail at scan time. There is
  no UI to change an item's parent (the Create page's parent picker is commented
  out).

  **Task:**
  1. Add a `[CommandHandler]` for `SetItemParentCommand` in `ItemService`:
     - Validate: parent exists (or `null` = move to root); target is not the item
       itself or one of its descendants (cycle check via the I-01 ancestor walk).
     - Write: set `item.ParentId = command.ParentId`.
     - Invalidation contract: store the item id keyless, plus the old and new
       parent ids (e.g. `Operation.Items.Set("oldParent", id)` / `Set("newParent",
       id)`); the invalidation branch invalidates `Get(itemId)`,
       `ListChildren(oldParentId)` and `ListChildren(newParentId)` (when
       non-null), `ListRoots()` (when old or new parent is null), and `List()`.
  2. UI: add a **Move** action on the item-details page: a parent picker
     (AntDesign `TreeSelect` fed by I-02's tree data, or an item search box) +
     confirm → `Commander.Call(SetItemParentCommand)`.
  3. Enable the Create page's parent picker (uncomment + same picker) so new
     items can start in a container.
  4. Wire the dashboard's **Move Item** button to the items page (or remove it —
     the move action lives on the item page; picking one is a UI call, prefer
     linking to `/Item/`).

  **Files:** `BlazorInventory.Abstractions/Command/SetItemParentCommand.cs` (shape
  already exists — verify fields), `BlazorInventory/BlazorInventory/Services/ItemService.cs`,
  `BlazorInventory/BlazorInventory.Client/Pages/Item/Details.razor` (+ `.cs`),
  `BlazorInventory/BlazorInventory.Client/Pages/Item/Create.razor` (+ `.cs`),
  `Pages/Index.razor`

  **Acceptance:**
  - Moving an item updates its parent; breadcrumbs (I-01) and both containers'
    tree views update without refresh.
  - Moving to a descendant is rejected with a clear error.
  - The latent bug is fixed: a `Scanner` with `ParentItemId` set no longer breaks
    `LabelService.Scan` (set one via psql and scan, or via S-04's scanner page).

  **Verify:** In the test environment: move an item between two containers; check
  tree + breadcrumbs; set a scanner's `parent_item_id` in psql and perform a scan
  — the scan must succeed (and per §5, a plain scan does **not** change the
  parent — the fixed-reader association only applies when the scanner is a fixed
  reader; for the browser scanner leave `parent_item_id` null).

- [ ] **I-04 — Header search: name, description, label code, tags**

  **Deps:** F-05 (basic search scaffold), L-01 (HumanReadableCode), T-01 (tag values)

  **Context:** §3: the header search finds by **name, description,
  human-readable label code, tag** (key or value). F-05 implemented the
  name/description part; this item completes it.

  **Task:**
  1. Extend `ItemService.Search(q)` to also match `ItemLabel.HumanReadableCode`
     (case-insensitive) and tag keys/values (`ItemTag.Tag` / `ItemTag.Value`) via
     joins. Keep one compute returning `ICollection<ItemView>`; deduplicate
     results.
  2. UX: debounce the header input (~300 ms); show the result count; "clear"
     affordance (from F-05).

  **Files:** `BlazorInventory/BlazorInventory/Services/ItemService.cs`,
  `BlazorInventory/BlazorInventory.Client/Layout/MainLayout.razor` (+ `.cs`),
  `BlazorInventory/BlazorInventory.Client/Pages/Item/Index.razor` (+ `.cs`)

  **Acceptance:**
  - Typing a query finds items by name, description, human-readable code, or tag
    key/value; results are clickable and deduplicated.
  - Performance is acceptable at test-env scale (no full-scan table locks; use
    indexed ILIKE where possible — consider a `to_tsvector` index later, out of
    scope here).

  **Verify:** In the test environment, search for a known human-readable code, a
  known tag value (e.g. `monitoring:log-id`'s value), and a description fragment.

- [ ] **I-05 — Seed root items (World convention)**

  **Deps:** I-02 (so the seed is visible/verifiable in the tree)

  **Context:** §2: root items are a **convention** (World / country / region /
  building) and are **seeded once**. v1 scope: seed the `World` root; deeper
  defaults are deployment-specific (note: country/building roots can be created
  manually in the UI once I-02 lands — no extra code needed).

  **Task:**
  1. Add a one-shot seed (new class, e.g. `BlazorInventory/BlazorInventory/Data/SeedRootItems.cs`):
     after migrations, if no root item named `World` (ParentId null, name
     `World`) exists, create one (with a real GUID per F-01 and `Updated` per
     F-04). Idempotent — safe to run on every startup.
  2. Invoke it from `Program.cs` after `MigrateAsync` (same pattern as the
     existing startup DB work).

  **Files:** new `Data/SeedRootItems.cs`, `BlazorInventory/BlazorInventory/Program.cs`

  **Acceptance:**
  - After a fresh deployment, exactly one `World` root item exists.
  - Restarting the app does not create duplicates.
  - `World` appears as a top-level node in the tree.

  **Verify:** In the test environment: `psql: select name from items where
  parent_id is null;` shows `World` once after multiple app restarts.

- [ ] **I-06 — Item edit form**

  **Deps:** F-01, I-03 (keep move separate; don't duplicate the parent picker here)

  **Context:** `BlazorInventory/BlazorInventory.Client/Pages/Item/Edit.razor` is
  an empty stub (`@page` only). Items can be created but not edited (name /
  description).

  **Task:**
  1. Implement `/Item/{Id:guid}/Edit`: load the item, form with Name +
     Description (reuse the Create page's field patterns), submit →
     `Commander.Call(UpdateCommand<ItemView>)` (keep `Id`, `ParentId` as-is),
     navigate back to the details page.
  2. Add an **Edit** button to the details page.
  3. Parent changes stay on the Move action (I-03) — the edit form does not
     include the parent picker.

  **Files:** `BlazorInventory/BlazorInventory.Client/Pages/Item/Edit.razor`
  (+ `.cs`), `BlazorInventory/BlazorInventory.Client/Pages/Item/Details.razor`

  **Acceptance:**
  - Editing name/description updates the row and the list without refresh.
  - The edit route is no longer a stub; validation matches the create form
    (name required/length).

  **Verify:** In the test environment, edit an item's name, confirm the list and
  details reflect it.

- [ ] **I-07 — Photo upload + display (Images widget)**

  **Deps:** F-01

  **Context:** `ItemPhoto` model and `ItemPhotoView` exist; `IPhotoService`
  (Abstractions) is declared but **not implemented or registered**; the
  `Widgets/ImagesWidget.razor` on the item-details page is an empty stub.
  Requirements §11 also lists photos (upload/list) in the REST v1 scope — this
  item provides the service + UI the REST item (R-06) builds on. Photo bytes are
  stored as `byte[]` in Postgres (fine for v1 per requirements §17).

  **Task:**
  1. Implement `PhotoService : CRUDService<ItemPhoto, ItemPhotoView>` with
     `List(Guid itemId)` compute (existing interface shape) and register it in
     `ConfigureFusionServices` (`Program.cs`).
  2. `Widgets/ImagesWidget.razor`: AntDesign `Upload` (custom request →
     `Commander.Call(UpdateCommand<ItemPhotoView>)` with base64/byte payload),
     thumbnail grid (`<img src="data:...;base64,">` from `List(itemId)`),
     per-photo title edit optional, delete with confirm. Enforce a sane size
     limit (e.g. 5 MB) client-side.
  3. `ItemView.Photos` stays unused (the widget uses `IPhotoService.List`
     directly) — do not try to populate `ItemView` collections in this item.

  **Files:** new `BlazorInventory/BlazorInventory/Services/PhotoService.cs`,
  `BlazorInventory/BlazorInventory/Program.cs`,
  `BlazorInventory/BlazorInventory.Client/Widgets/ImagesWidget.razor` (+ `.cs`)

  **Acceptance:**
  - Uploading a photo to an item shows it on the details page (survives reload).
  - Deleting a photo removes it.
  - A photo created here is visible to R-06 (same service).

  **Verify:** In the test environment: upload a photo, reload the page (photo
  persists), delete it.
