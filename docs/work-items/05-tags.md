# 05 — Tags

Restructure tags from "key only" to **namespaced key + value** (requirements
§2, §9). Tags are the data substrate for the plugin system (file 10), the
product-code flow (file 09), and the REST API (R-05).

**Current state:** `ItemTag` is **not** a `BaseModel` — composite primary key
`(ItemId, Tag(128))` with **no value**. `TagService` (a direct `DbServiceBase`,
not `CRUDService`) upserts by composite key, stores `"itemId"` in
`Operation.Items` for invalidation. `ItemTagView` has `ItemId` + `Tag` only.
`Widgets/TagsWidget.razor` renders read-only chips — no add/edit/remove.

## Items

- [ ] **T-01 — Tag schema: namespaced key + value**

  **Deps:** F-01

  **Context:** §2/§9 [D]: a tag is a **namespaced key + value** (JSON or plain
  string), e.g. `product:expiry-date` = `2026-12-31`, `monitoring:log-id` =
  `…`. The namespace is the plugin scope (file 10). The `Tag` column stays the
  **key**; a `Value` is added. (No hard key-format validation in v1 — the UI
  suggests the `namespace:field` shape.)

  **Task:**
  1. `ItemTag`: add `string? Value` (text). Keep the composite key
     `(ItemId, Tag)`. + migration.
  2. `ItemTagView`: add `Value`.
  3. `TagService`: the upsert (`Update`) stores `Value`; `Delete` unchanged.
     Verify the existing invalidation still reads `Operation.Items["itemId"]`
     (per the contract) and invalidates the item's tag computes.
  4. Existing rows: `Value = null` — fine (a key-only tag remains displayable).

  **Files:** `BlazorInventory/BlazorInventory/Data/Models/ItemTag.cs` (+
  migration), `BlazorInventory.Abstractions/ViewModels/ItemTagView.cs`,
  `BlazorInventory/BlazorInventory/Services/TagService.cs`

  **Acceptance:**
  - A tag carries key + value; upsert by key replaces the value.
  - Pre-existing key-only rows are intact and still listed.
  - Build + migration apply cleanly in the test environment.

  **Verify:** `psql: \d itemtags;` shows `value`; set a tag via psql
  (`monitoring:log-id` = `abc123`) and confirm it survives an app restart.

- [ ] **T-02 — Tag editor in the item UI**

  **Deps:** T-01

  **Context:** `Widgets/TagsWidget.razor` is read-only chips with no way to add,
  edit, or remove tags.

  **Task:**
  1. Add an editor: **Add tag** form (key input with placeholder
     `namespace:field`, value input — value may be JSON; a plain text input is
     fine for v1) → `Commander.Call` of the tag upsert command (verify the
     command type used by `TagService.Update` — likely
     `UpdateCommand<ItemTagView>`).
  2. Per-chip **edit** (pre-filled key/value) and **remove** (delete command,
     confirm).
  3. Display: group chips by namespace (the prefix before `:`); show
     `key = value` (keys without values show bare).

  **Files:** `BlazorInventory/BlazorInventory.Client/Widgets/TagsWidget.razor`
  (+ `.cs`)

  **Acceptance:**
  - Tags can be added/edited/removed from the item-details page; changes reflect
    without refresh (invalidation from T-01's service).
  - Namespaces are visually grouped.
  - Removing a tag deletes the row (not just the value).

  **Verify:** In the test environment: add `product:expiry-date` =
  `2026-12-31` and `monitoring:log-id` = `abc123`, edit one, delete one.
