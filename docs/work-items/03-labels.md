# 03 — Labels

Label management, QR URLs with the public found-it flow, unknown-label handling
(requirements §2, §4, §10).

**Current state:** `ItemLabel` has `Identifier` + `LabelType` + optional
`ForeignServerId`; no `HumanReadableCode`. Labels are created only as a side
effect of the item-create form; the only label page is a read-only
`Pages/Label/Details.razor`. No QR generation (ZXingBlazor is decode-only;
ZXing.Net's encoder is available in the same package). No public `/l/...` page.
WebScan's "not found" branch offers two identical buttons (both navigate to
`/Item/Create`).

## Items

- [ ] **L-01 — Human-readable code on labels + typed lookup**

  **Deps:** F-01

  **Context:** §4: labels are storage-method agnostic, and a **human-readable
  code** is the typed-lookup fallback (no scanner needed). Today there is no way
  to find an item by typing anything other than the raw identifier.

  **Task:**
  1. `ItemLabel.HumanReadableCode` (`string?`) + migration; `ItemLabelView` gets
     the field (Mapster name matching).
  2. `ILabelService`/`LabelService`: add a `Lookup(string code, CancellationToken)`
     compute — match `HumanReadableCode` first (case-insensitive), then raw
     `Identifier`; return the label(s) + their item(s).
  3. UI: a "Look up" input (dashboard's dead **Look Up Item** button and/or a
     search box on the labels page): type a code → show the label(s) and
     clickable item link(s).

  **Files:** `BlazorInventory/BlazorInventory/Data/Models/ItemLabel.cs` (+
  migration), `BlazorInventory.Abstractions/ViewModels/ItemLabelView.cs`,
  `BlazorInventory.Abstractions/Service/ILabelService.cs`,
  `BlazorInventory/BlazorInventory/Services/LabelService.cs`,
  `BlazorInventory/BlazorInventory.Client/Pages/Index.razor` (button), labels
  page (L-03) or a small lookup modal

  **Acceptance:**
  - An item with a label carrying a human-readable code is found by typing that
    code (and still by raw identifier).
  - Multiple labels per item: each is findable.

  **Verify:** In the test environment, set an HR code (via L-03's edit form once
  it lands; until then via psql), look it up from the dashboard.

- [ ] **L-02 — QR URL for items (`UrlCode`) + QR generation**

  **Deps:** F-01

  **Context:** §4 [D]: QR codes carry usable URLs. §2: `Item` gets a short
  `UrlCode`; for QR labels, `Identifier` holds the **full URL**
  (`https://<host><base_path>/l/{urlcode}`), scannable by any phone. No QR
  generation exists today (the dashboard's "Print Labels" is dead).

  **Task:**
  1. `Item.UrlCode` (`string`, short — e.g. 8 chars from a URL-safe alphabet,
     generated at create in `ItemService` — override `CRUDService.Update` so that
     after a create the row gets a `UrlCode` if empty) + unique index migration.
     `ItemView` gets the field.
  2. QR content: `https://{host}{base_path}/l/{urlcode}` — host from the current
     request (client-side: `navigation.ToAbsoluteUri`/`document.location`),
     `base_path` from the existing `base_path` config key (already used by
     `App.razor`'s `<base href>` — expose it to the client via a cascading
     parameter or a small config endpoint).
  3. Render the QR: ZXing.Net is already in the client project (via ZXingBlazor)
     — use `QRCodeWriter` + `SVGWriter` in C# to produce an SVG string; display it
     on the label-details page (for QR-type labels) and in a "Public link"
     section of the item-details page (URL text + QR).
  4. Item-create form: when the label type is QR, set the label `Identifier` to
     the full public URL (replace the `//TODO: Generate Identifier` spot) — the
     URL is only final once the item has its `UrlCode`, so generate the
     identifier at submit time (the create flow already creates the item first).

  **Files:** `BlazorInventory/BlazorInventory/Data/Models/Item.cs` (+ migration),
  `BlazorInventory.Abstractions/ViewModels/ItemView.cs`,
  `BlazorInventory/BlazorInventory/Services/ItemService.cs`,
  `BlazorInventory/BlazorInventory.Client/Pages/Label/Details.razor` (+ `.cs`),
  `BlazorInventory/BlazorInventory.Client/Pages/Item/Details.razor` (+ `.cs`),
  `BlazorInventory/BlazorInventory.Client/Pages/Item/Create.razor` (+ `.cs`)

  **Acceptance:**
  - Every item has a unique short `UrlCode`.
  - A QR label's `Identifier` is the full public URL.
  - A rendered QR on the label/item page is scannable by a phone and points at
    `…/l/{urlcode}` (the page itself lands in L-04; until then the URL 404s —
    expected).

  **Verify:** In the test environment: create an item with a QR label; confirm
  `itemlabels.identifier` is a full URL; scan the rendered QR with a phone camera
  (URL opens once L-04 is deployed).

- [ ] **L-03 — Label management pages (list, create, edit, delete)**

  **Deps:** L-01 (HR code field), F-01

  **Context:** There is no label list, no label create, no label edit, no delete
  (the only label page is read-only details). Multiple labels per item must be
  manageable. `LabelService` already inherits full CRUD from
  `CRUDService<ItemLabel, ItemLabelView>`, so this is mostly UI.

  **Task:**
  1. `/Label/` list (`Pages/Label/Index.razor`): table with identifier, type,
     human-readable code, item (link), created; filter by item (query param).
  2. `/Label/Create`: pick an **existing** item (search box or I-02's tree),
     identifier, label type, human-readable code. Enforce the existing
     `(ForeignServerId, Identifier)` uniqueness — surface the DB error as a
     friendly message.
  3. `/Label/{Id:guid}/Edit`: identifier, type, HR code, foreign server
     (foreign-server picker from X-01's page; until then a select of existing
     servers or raw input).
  4. Delete with confirm on details + list.
  5. Nav item (added in F-05 if not already) points here.

  **Files:** new `Pages/Label/Index.razor`, `Pages/Label/Create.razor` (+ `.cs`),
  `Pages/Label/Edit.razor` (+ `.cs`), `Pages/Label/Details.razor`,
  `Layout/MainLayout.razor`

  **Acceptance:**
  - Full label lifecycle in the UI: list, create (attached to an existing item),
    edit, delete.
  - An item can carry several labels; all show under the item (Labels widget)
    and in the label list.
  - Duplicate identifier (same foreign server scope) is rejected with a clear
    message.

  **Verify:** In the test environment: add two labels to one item, edit one's HR
  code, delete one; confirm the item's label list updates.

- [ ] **L-04 — Public found-it page (`/l/{urlcode}`, auth-aware)**

  **Deps:** L-02 (the URLs), F-05 (its own layout; no `[Authorize]`)

  **Context:** §10 [D]: one URL per item; logged in → the normal item page;
  anonymous → a minimal "found it" card with **item name + a single globally
  configured "if found" message**; no location/inventory/emails; works without
  auth/cookies; leaks nothing beyond name + message. No photo in v1 (open item,
  see L-07).

  **Task:**
  1. New public page, route `/l/{urlcode}` — **without** `[Authorize]` and without
     the interactive render mode (static SSR is fine: it's a single query). Use a
     minimal standalone layout (no MainLayout nav/footer).
  2. Behavior: look up the item by `UrlCode` (new `ItemService.GetByUrlCode(string)`
     compute); if the user is authenticated → redirect to `/Item/{id}`; if
     anonymous → render the card: item name + global message.
  3. Config: `appsettings.json` key `FoundIt:Message` (single global text, empty
     default → card shows only the name).
  4. Unknown `urlcode` → friendly 404 card.
  5. Security check: the anonymous HTML contains **only** the name + message (no
     description, no parent path, no tags, no photos).

  **Files:** new page + layout under
  `BlazorInventory/BlazorInventory.Client/Pages/Public/` (or the server
  `Components/` — pick the client project to reuse existing routing; ensure the
  page is excluded from interactive routing),
  `BlazorInventory.Abstractions/Service/IItemService.cs`,
  `BlazorInventory/BlazorInventory/Services/ItemService.cs`,
  `BlazorInventory/BlazorInventory/appsettings.json`

  **Acceptance:**
  - Opening `/l/{urlcode}` in a private/incognito window (no cookies) shows the
    card with name + global message only.
  - Opening it while logged in redirects to the normal item page.
  - Unknown code → 404 card; no other item data leaks in the anonymous HTML
    (inspect the source).

  **Verify:** In the test environment: incognito visit of a known item's URL;
  view-source and grep for description/parent; then visit logged in.

- [ ] **L-05 — Unknown local label scan: create / link / store unassigned**

  **Deps:** L-03 (label list hosts the unassigned labels), F-01

  **Context:** §4: scanning an unknown **local** label prompts to **create an
  item** or **store it unassigned** (both allowed; the UI decides). Today
  WebScan's "not found" branch shows "Create New Item" and "Link Existing item"
  — both do the same thing (navigate to `/Item/Create`), and there is no
  unassigned path: `ItemLabel.ItemId` is a required FK.

  **Task:**
  1. Make `ItemLabel.ItemId` nullable (+ migration) — an unassigned label.
  2. New command `AttachLabelCommand { Identifier, LabelType, ItemId,
     ForeignServerId?, HumanReadableCode? }` in Abstractions + a
     `[CommandHandler]` in `LabelService`: creates the label directly on the item
     (reusing the existing identifier-resolution + uniqueness rules).
  3. WebScan "not found" UI — three options:
     - **Create item** → existing flow (`/Item/Create` with query params).
     - **Link to existing item** → item picker (search) → `AttachLabelCommand`.
     - **Store as unassigned** → create `ItemLabel` with `ItemId = null` (new
       command or `AttachLabelCommand` with null item — keep one command).
  4. Labels list (L-03): filter for unassigned labels + a **Link** action per
     row (item picker → `AttachLabelCommand`).

  **Files:** `BlazorInventory/BlazorInventory/Data/Models/ItemLabel.cs` (+
  migration), `BlazorInventory.Abstractions/Command/AttachLabelCommand.cs` (new),
  `BlazorInventory/BlazorInventory/Services/LabelService.cs`,
  `BlazorInventory/BlazorInventory.Client/WebScan.razor` (+ `.cs`),
  `BlazorInventory/BlazorInventory.Client/Pages/Label/Index.razor`

  **Acceptance:**
  - Scanning an unknown local label offers all three paths.
  - Unassigned labels are visible in the label list and can later be linked to an
    item (the item's label list then shows it).
  - Linking an already-assigned label is impossible (no such UI) and re-linking
    the same identifier is rejected (uniqueness).

  **Verify:** In the test environment: scan a random identifier; exercise each of
  the three paths; link the unassigned one later.

- [ ] **L-06 — Label printing**

  **Deps:** L-02 (QR)

  **Context:** §4: printing a label generates the QR URL. The dashboard's
  **Print Labels** button is dead. v1: browser printing (no print-service
  integration).

  **Task:**
  1. A print view: per label, a printable block with the QR (L-02), the
     identifier (machine code), the human-readable code, and the item name. For
     non-QR types (UHF/RFID/GS1) print the machine code as text (plus the QR of
     the public URL — QR is still useful for the lost-item flow).
  2. Entry points: **Print** button on label details; on the labels list, select
     labels + **Print selected** (one per page). Wire the dashboard's
     **Print Labels** button to the labels list.
  3. Print CSS (`@media print` in `wwwroot`): hide app chrome, one label per
     page, sensible margins.

  **Files:** `Pages/Label/Details.razor`, `Pages/Label/Index.razor` (+ `.cs`),
  new print-template component, `BlazorInventory/BlazorInventory.Client/wwwroot/`
  (print css) or the server `wwwroot`

  **Acceptance:**
  - Printing a label (browser print → PDF) yields a clean page: QR + codes +
    item name, nothing else.
  - The QR in the printout is scannable.

  **Verify:** In the test environment: print one label and a batch; scan a
  printed QR with a phone.

- [ ] **L-07 — [FUTURE] Photo on the public found-it card**

  **Deps:** L-04, I-07 (photo upload)

  **Context:** §10 / §17: the public card could show a generic photo — **default
  NO for v1** (a photo can reveal location/context). Revisit when needed.

  **Task:** Config flag `FoundIt:ShowPhoto` (default false); when enabled, show
  the item's first photo on the card. Decide the privacy rule (first photo vs a
  dedicated "generic" photo field) at implementation time.

  **Files:** the public page (L-04), `appsettings.json`

  **Acceptance:** When disabled (default), no image element exists in the
  anonymous HTML; when enabled, exactly one photo shows.

  **Verify:** Test environment with the flag on/off; inspect the anonymous HTML.

- [ ] **L-08 — [FUTURE] "Leave your details" form on the found-it card**

  **Deps:** L-04

  **Context:** §10 (future): anonymous contact capture — a finder leaves
  name/phone/email so the owner can be reached. No auth, no per-item emails.

  **Task:**
  1. New `FoundReport` entity (item, name, phone?, email?, note?, created) +
     migration + a small service.
  2. Form on the public card (name + contact + optional note) → creates a report.
     Basic rate limiting (e.g. per-IP per-hour cap) to avoid abuse.
  3. Owner view: reports for an item on the item-details page (new section).

  **Files:** new model/service/pages (public card + item details)

  **Acceptance:**
  - A report can be submitted anonymously and is visible to the logged-in owner
    on the item page.
  - The anonymous HTML still leaks no other item data.

  **Verify:** Test environment: submit from incognito, view as logged-in user.
