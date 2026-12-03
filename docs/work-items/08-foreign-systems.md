# 08 — Foreign inventory systems / adapters (§7)

Scanning a label from another inventory system (e.g. the "L" server) should bring the item into this app: fetch its details from the remote system once, create a full local item marked as foreign, and work offline afterwards. **v1 = adapter interface + per-server config + materialization logic; no concrete adapter yet** — the "L" API format is still unknown (requirements §17 open item), so X-04 is deliberately [FUTURE].

**Current state:** `ForeignServer` model (Namespace + Uri only, no auth/adapter), `ForeignServerService` (CRUD + `Find(domain)`), and the URL-identifier branch of `LabelService.Scan` (a label whose identifier is a URL on a known `ForeignServer.Namespace` resolves as foreign — but nothing is fetched or materialized). No foreign-server management UI.

---

- [ ] **X-01 — ForeignServer: adapter type + auth token + management UI**
  - **Deps:** F-01
  - **Context:** §7: each ForeignServer gets an auth token + an adapter-type reference.
  - **Task:**
    1. Migration: `ForeignServer` + `string AdapterType` (default `"none"` — means "no adapter, labels stay unassigned"), `string? AuthToken` (secret; **never** included in `ForeignServerView`).
    2. Abstractions: `ForeignServerView` + `AdapterType` (never the token; add a `bool HasAuthToken` flag instead so the UI can show "token configured").
    3. `ForeignServerService.Update`: accept the new fields on create/update; if `AuthToken` is empty/null in the update payload, keep the existing stored value (don't wipe it on partial updates).
    4. UI (new `Pages/ForeignServer/{Index,Create,Edit}.razor`): list of foreign servers (namespace, URI, adapter type, "token: set/unset"), create/edit form with an optional password-type token field (shown only on the edit page as "leave blank to keep"). Add "Foreign servers" to the real menu (F-05).
    5. Register a default: no seed — servers are user-created (the "L" entry will be created when X-04 lands or manually).
  - **Files:** `BlazorInventory/BlazorInventory/Data/Models/ForeignServer.cs` + migration, `Abstractions/ViewModels/ForeignServerView.cs`, `BlazorInventory.Abstractions/Service/IForeignServerService.cs` (if the update contract changes), `BlazorInventory/BlazorInventory/Services/ForeignServerService.cs`, `BlazorInventory.Client/Pages/ForeignServer/{Index,Create,Edit}.razor(.cs)`, `Layout/MainLayout.razor`.
  - **Acceptance:** can create a foreign server with namespace/URI/adapter type/token; token never appears in the view model or any list; editing other fields doesn't clear the token; page works in the test env.
  - **Verify:** `dotnet build`; deploy; create a test server with a token, edit its name, confirm token survived (via the `HasAuthToken` indicator).

- [ ] **X-02 — Adapter interface + registry**
  - **Deps:** X-01
  - **Context:** §7: pluggable `IForeignInventoryAdapter` keyed per ForeignServer (namespace + URI + auth): `Resolve(identifier) → ForeignItemInfo?` (name, description, photos, extra fields); `PushScan(scan) → Task` optional.
  - **Task:**
    1. New folder `BlazorInventory.Abstractions/Foreign/`:
       ```csharp
       [MemoryPackable] public record ForeignItemInfo(
           string? Name, string? Description,
           string? PhotoUrl,             // remote URL; materialization downloads it (see X-03)
           Dictionary<string, string>? ExtraFields);  // e.g. {"category": "...", "owner": "..."}
       public interface IForeignInventoryAdapter {
           string AdapterType { get; }   // matches ForeignServer.AdapterType
           Task<ForeignItemInfo?> ResolveAsync(ForeignServer server, string identifier, CancellationToken ct = default);
           Task PushScanAsync(ForeignServer server, LabelScan scan, CancellationToken ct = default);  // optional: default no-op via base class
       }
       public interface IForeignAdapterRegistry {
           IForeignInventoryAdapter? GetAdapter(string adapterType);
       }
       ```
    2. Server: `ForeignAdapterRegistry` that resolves `IEnumerable<IForeignInventoryAdapter>` from DI (register every adapter with `AddScoped`/`AddSingleton`). No adapters exist yet in v1 — the registry returns null for every type; that's the expected state.
    3. Unit tests (F-03): registry returns the right adapter for a type, null for unknown; a stub adapter's `ResolveAsync` is called with the right server/identifier.
  - **Files:** `BlazorInventory.Abstractions/Foreign/{ForeignItemInfo,IForeignInventoryAdapter,IForeignAdapterRegistry}.cs`, `BlazorInventory/BlazorInventory/Services/Foreign/{ForeignAdapterRegistry.cs,NullAdapter.cs?}`, `Program.cs` (registry registration), test project.
  - **Acceptance:** registry compiles and is wired in DI; tests pass; no behavior change yet (nothing calls the registry — X-03 does).
  - **Verify:** `dotnet build`; run tests.

- [ ] **X-03 — Materialization: foreign scan → local item (the §7 core flow)**
  - **Deps:** X-02, L-05 (unassigned/pending labels), T-01 (tags for extra fields)
  - **Context:** §7 [D]: first foreign scan → fetch details → create a **full local item** (marked foreign, "last fetched" stamp); works offline afterwards; re-fetch to refresh. Remote unreachable → store unassigned/pending label (retry on reconnect — "reconnect" here means the next scan attempt, there's no background sync in v1).
  - **Task:**
    1. Migration: `Item` + `Guid? ForeignServerId` + nav, `DateTimeOffset? ForeignFetchedAt`; (optionally `string? ForeignIdentifier` — the remote-side identifier — if not already covered by the local label's Identifier; decide at implementation, prefer reusing the label).
    2. `ItemView` + the two new nullable fields (exclude the server itself — use `ForeignServerId` + name).
    3. New `Services/Foreign/ForeignItemMaterializer.cs` (server, unit-testable with a stub adapter):
       - `Task<Item?> MaterializeAsync(ForeignServer server, string identifier, Guid? scannerId, ...geo)`:
         1. adapter = registry.GetAdapter(server.AdapterType); null or unreachable → return null (caller stores unassigned label per L-05).
         2. `info = await adapter.ResolveAsync(server, identifier)`; null → null.
         3. Create local item: `Name = info.Name ?? identifier`, `Description = info.Description`, `ForeignServerId = server.Id`, `ForeignFetchedAt = now`, parent = none (root-level; note this as a documented limitation).
         4. Create the local label (identifier = the remote identifier as-is, `LabelType` from the scan, `ForeignServerId = server.Id`).
         5. `info.PhotoUrl` → download (HttpClient, 10 MB cap) → create `ItemPhoto` (I-07's photo command/service if it exists, else direct EF).
         6. `info.ExtraFields` → one tag per entry under a `foreign:` namespace prefix (T-01).
         7. Optionally `adapter.PushScanAsync(...)` (fire-and-forget with try/catch — push failures never break the scan).
       - Idempotency: if a label with this identifier already exists → return its item (no duplicate).
       - **Re-fetch**: `RefreshItemAsync(item)`: re-resolve, update Name/Description/photo, bump `ForeignFetchedAt`, re-sync extra-field tags.
    4. `LabelService.Scan` foreign branch (the existing URL-identifier path): when the label belongs to a foreign namespace — if the label already has an item → normal scan. If not → call the materializer; success → scan proceeds against the new item; failure → create the unassigned/pending label (L-05) so the scan is recorded and the item can be linked/retried later.
    5. Item details page: for foreign items show "Foreign: {server namespace}, last fetched {date}" + a **Re-fetch** button (calls the refresh path via a new command, e.g. `RefreshForeignItemCommand`).
    6. Pending-label retry: on the label details page (L-03) for an unassigned label with a foreign identifier → "Retry fetch" button (same materializer).
    7. Unit tests: stub adapter success → item+label+tags created, correct fields; adapter null → unassigned label; already-materialized → no duplicate; re-fetch updates fields.
  - **Files:** `BlazorInventory/BlazorInventory/Data/Models/{Item,ItemLabel}.cs` + migration, `Abstractions/ViewModels/ItemView.cs`, `Abstractions/Command/` (refresh), `BlazorInventory/BlazorInventory/Services/Foreign/ForeignItemMaterializer.cs`, `BlazorInventory/BlazorInventory/Services/{LabelService,ItemService}.cs`, `BlazorInventory.Client/Pages/Item/Details.razor`, `Pages/Label/Details.razor`, test project.
  - **Acceptance:** (tested with the stub adapter registered under a test namespace in the dev/test env): scanning a foreign-namespace label for the first time creates a fully populated local item with label, tags, and photo; scanning again uses the existing item; remote down → unassigned label created, retry button recovers; re-fetch on the item page refreshes fields and timestamp.
  - **Verify:** `dotnet build`; run tests (the stub-adapter suite **is** the verification for the unknown "L" API — that's the point of the interface); deploy; run the stub flow in the test env.

- [ ] **X-04 — [FUTURE] Concrete "L" adapter**
  - **Deps:** X-03
  - **Context:** §7 + §17: the "L" service API format is unknown — information was requested from the other party and is still outstanding. This item is blocked on that.
  - **Task (when the API docs are available):** implement `IForeignInventoryAdapter` for `AdapterType = "l"` in `Services/Foreign/LAdapter.cs` using `HttpClient` + the server's `AuthToken` (X-01): map their item fields → `ForeignItemInfo` (name, description, photo URL, extra fields); register it in DI; create the "L" ForeignServer row (namespace + URI + token) in the test env; end-to-end test: scan a real L label → item materialized with correct data.
  - **Acceptance:** a real L label scanned in the test env produces a correct local item within one request.
  - **Verify:** `dotnet build`; deploy; scan a real L label.
