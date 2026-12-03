# Work Items — Inventory System

Breakdown of [`docs/requirements.md`](../requirements.md) (and [`docs/wasm-offline.md`](../wasm-offline.md)) into small, independently completable work items.

- Each item targets **~one PR** (0.5–2 days of work).
- Items are written to be **completed one at a time**: each has its own context, task, files to touch, acceptance criteria, and dependencies.
- Files are numbered in the suggested work order (requirements §16).

## How to use

1. Work **top to bottom** within a file; work through files **in number order**.
   (Items marked `[FUTURE]` are outside v1 scope — do them only when their
   listed dependencies are done.)
2. An item is **complete** when all of the following hold:
   - its acceptance criteria are met,
   - `dotnet build BlazorInventory/BlazorInventory/BlazorInventory.csproj` passes,
   - the change is committed, CI (MegaLinter + `docker build`) is green, and the
     deployed test environment has been checked manually (the app cannot be run
     locally — see AGENTS.md "Verification workflow").
3. Check an item off as it lands. Item IDs are stable — do not renumber when
   adding items.
4. Every item ends with a **Verify** step: deploy, then check the stated
   acceptance criteria in the browser / via the API / via `psql` as noted.

## Item ID scheme

`<letter>-<nn>` where the letter is the file's area:

| Prefix | File | Area |
| --- | --- | --- |
| `F` | `01-foundations.md` | Foundations (must-fix before new features) |
| `I` | `02-items-and-location.md` | Items, single-parent tree, browsing, search |
| `L` | `03-labels.md` | Labels, QR URLs, public found-it card |
| `S` | `04-scans.md` | Scans, device identity, geolocation, history |
| `T` | `05-tags.md` | Namespaced tag restructure |
| `C` | `06-container-inventory.md` | `InventoryRun`, missing alerts, reports |
| `R` | `07-rest-api.md` | REST API v1 |
| `X` | `08-foreign-systems.md` | Foreign server adapters, materialization |
| `D` | `09-product-code-decoding.md` | Product code decoders, GS1 |
| `P` | `10-plugins.md` | Plugin system, v1 plugins, notifications |
| `W` | `11-wasm-offline.md` | WASM/offline phases (wasm-offline.md) |
| `H` | `12-fixed-readers-and-laundry.md` | Fixed readers, batch scan, laundry plugin |

## Cross-cutting conventions (apply to every item)

- **Build check:** `dotnet build BlazorInventory/BlazorInventory/BlazorInventory.csproj`
  (builds server + client + abstractions). No test project until `F-03` lands.
- **Verification:** no local run — commit, let CI build the Docker image, deploy
  to the test environment, and check behavior there.
- **Fusion invalidation contract:** the write path must store affected ids in
  `context.Operation.Items` (`KeylessSet(guid)` for the row's own id, or
  `Set("key", value)` for related ids); the invalidation branch (`Invalidation.IsActive`)
  reads them back from `context.Operation.Items` — never `context.Items` — and
  calls the compute methods whose results are stale. See AGENTS.md.
- **Migrations:** every schema change gets an EF Core migration in
  `BlazorInventory/BlazorInventory/Data/Migrations`.
- **View models:** `record`s with `Guid? Id` in Abstractions; DB models have
  `Guid Id` (`BaseModel`). List/get queries use Mapster `ProjectToType<TViewModel>()`.
- **UI:** AntDesign Blazor; follow the patterns of the existing pages
  (`ComputedStateComponent<T>`, `[ComputeMethod]` services, `Commander.Call`).
- **Secrets:** never commit new secrets (the committed dev appsettings is a
  known exception — internal dev env only).

## Status

| # | File | Scope | Done |
| --- | --- | --- | --- |
| 1 | [01-foundations](01-foundations.md) | ID bug, `Updated` timestamp, test project, UI cleanup, first-load verification | 0/5 |
| 2 | [02-items-and-location](02-items-and-location.md) | Breadcrumbs, tree browsing, search, move, root items | 0/7 |
| 3 | [03-labels](03-labels.md) | Human-readable code, QR URLs, public found-it card, unknown-label flow | 0/8 |
| 4 | [04-scans](04-scans.md) | Device identity, geolocation, scan history view | 0/5 |
| 5 | [05-tags](05-tags.md) | Namespaced key + value restructure | 0/2 |
| 6 | [06-container-inventory](06-container-inventory.md) | `InventoryRun`, live report, missing alerts, export | 0/5 |
| 7 | [07-rest-api](07-rest-api.md) | REST API v1 over Fusion services | 0/7 |
| 8 | [08-foreign-systems](08-foreign-systems.md) | Adapter interface, config, materialization | 0/4 |
| 9 | [09-product-code-decoding](09-product-code-decoding.md) | Decoder interface, GS1 decoder | 0/4 |
| 10 | [10-plugins](10-plugins.md) | Plugin foundation, external-reference plugin, food-expiry, notifications | 0/5 |
| 11 | [11-wasm-offline](11-wasm-offline.md) | WASM thin client, offline reads, offline writes, PWA | 0/8 |
| 12 | [12-fixed-readers-and-laundry](12-fixed-readers-and-laundry.md) | Fixed readers, batch-scan endpoint, laundry plugin | 0/3 |

**Total: 63 work items** (51 in v1 scope, 12 marked `[FUTURE]`).
