# 11 — WASM / offline client (docs/wasm-offline.md, phases 0–3)

The mobile/offline track: a WASM client hosted at `/wasm` on the same deployment, backed by a local SQLite database, that can read all data offline (phase 1) and write scans + item/label changes offline with an outbox that flushes on reconnect (phase 2), then becomes a PWA (phase 3). Decisions are locked in `docs/wasm-offline.md` — read it before starting any item in this file.

**Current state:** WASM host files exist in `BlazorInventory.Client` but are not deployable (no `wwwroot/index.html`); WASM wiring in `ClientStartup.cs` is commented out; no local store; `CircuitHubComponentBase`/`RpcPeerStateMonitor` are already registered for the server circuit.

**Phase mapping:** W-01/W-02 = Phase 0 · W-03/W-04 = Phase 1 · W-05/W-06 = Phase 2 · W-07 = Phase 3 (+W-08 future).

---

- [ ] **W-01 — WASM host at `/wasm` (online thin client, no RPC yet)**
  - **Deps:** F-01 (server-side work already done; this is the wasm host)
  - **Context:** wasm-offline.md Phase 0: host at sub-path `/wasm` on the same deployment; `.NET 10` boot page; verify by scaffolding `dotnet new blazorwasm`.
  - **Task:**
    1. Create `BlazorInventory/BlazorInventory.Client/wwwroot/index.html` (standard .NET 10 Blazor WASM boot page: `<div id="app">`, `_framework/blazor.webassembly.js`, loading UI). The Client project is already an RCL that both hosts consume — **host project decision at implementation**: (a) new tiny `BlazorInventory.Wasm` project (SDK `Microsoft.NET.Sdk.BlazorWebAssembly`) referencing `BlazorInventory.Client`, or (b) the Client project itself doubles as the wasm host (RCL + host in one — .NET 8+ supports it but has quirks). Default to (a) — cleaner; switch only if (a) fights the build.
    2. The wasm host's `Program.cs`: `WebAssemblyHostBuilder`, call `ClientStartup.ConfigureSharedServices(builder.Services, HostKind.Client)` (already exists — this is the intended entry point), register `CircuitHubComponentBase` as the root component (reuse the Client's `App.razor`), `builder.Build()`.
    3. Server (`Program.cs`): serve the wasm static files under the sub-path — publish the wasm host's output; add `app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(<wasm output>), RequestPath = "/wasm/_framework" })`-style mapping + a fallback so `/wasm` and `/wasm/*` route to the wasm `index.html` (careful: must not shadow the existing `MapRazorComponents` routes — the `/wasm` prefix is disjoint, so a simple fallback endpoint `MapFallbackToFile("index.html", "/wasm")` under the sub-path works; verify ordering with `UsePathBase`).
    4. Dockerfile: publish the wasm project into the same image (second `dotnet publish` or a single publish with both targets — decide at implementation; `UseAppHost=false` as now).
  - **Files:** new `BlazorInventory/BlazorInventory.Wasm/` (csproj, `Program.cs`, `wwwroot/index.html`, possibly `appsettings`), `BlazorInventory/BlazorInventory/Program.cs` (static files + fallback), `Dockerfile`, `inventory-sharp.sln`.
  - **Acceptance:** the server builds/publishes with the wasm output; `http://<testhost><base_path>/wasm` loads the boot page, the wasm framework starts, and the app shell renders (the shared `MainLayout`); no server connection needed beyond the initial fetch.
  - **Verify:** `dotnet build`; deploy; open `/wasm` in a browser — shell renders (data pages will be empty/broken until W-02; that's expected).

- [ ] **W-02 — WASM RPC + auth over the shared origin (Phase 0 exit)**
  - **Deps:** W-01
  - **Context:** Phase 0: uncomment the WASM wiring in `ClientStartup.cs` — `fusion.Rpc.AddWebSocketClient(sameOrigin)` (commented ~:34–35, :71) + `fusion.AddAuthClient()` (commented ~:29); **validate cookie auth via same-origin sub-path (first unknown — the session cookie is set on the root path; it must be sent to `/wasm/_blazor` WebSocket and Fusion RPC endpoints)**.
  - **Task:**
    1. `ClientStartup.cs`: enable the three commented pieces for `HostKind.Client` (wasm branch): `fusion.AddAuthClient()`, `fusion.Rpc.AddWebSocketClient(new Uri(sameOrigin))` with the correct same-origin derivation (`new Uri(navigator.baseURI)` — the sub-path matters: the RPC endpoint must be `{origin}{base_path}/_fusion` or whatever Fusion's web client expects **relative to the app base** — verify against the Fusion Blazor samples at `/mnt/d/Fusion` and fix the endpoint URL if the sub-path breaks it).
    2. Auth: the Fusion session cookie (`FusionAuth.SessionId`) is path-scoped — check its `Path` attribute (set by `UseFusionSession`); if it's `/`, the cookie flows to `/wasm` automatically. The OIDC/Identity cookies are the same-origin story. **This is the risk item**: if cookies don't flow, options are (a) set cookie paths explicitly, (b) serve wasm from the root path instead of a sub-path, (c) token-based auth for the wasm client (heavier — avoid if possible). Document what worked.
    3. In the wasm `App.razor` path, the existing `CircuitHubComponentBase` wiring sets the session — verify it runs in wasm (the WASM branch in `Client/App.razor.cs`: `Session.Default` + `HostedServices().Start()` — per AGENTS.md, keep and use it).
    4. `RpcPeerStateMonitor` (already registered) should now show real peer state in the wasm app (the `BarConnectionStatus` widget in `MainLayout` renders it — it's already in the shared layout).
  - **Files:** `BlazorInventory/BlazorInventory.Client/ClientStartup.cs`, possibly `Program.cs` (cookie path), `BlazorInventory/BlazorInventory.Wasm/Program.cs`.
  - **Acceptance:** in the test env: `/wasm` → login (redirects through the OIDC flow and back to `/wasm`) → the **Items list page loads real data over the WebSocket** (the same `ComputedStateComponent` pages as the server UI); `BarConnectionStatus` shows connected; a scan from the wasm `WebScan` modal works (RPC command round-trip).
  - **Verify:** `dotnet build`; deploy; full walk-through in the test env: login at `/wasm`, items list, open an item, do a scan. (This is the Phase 0 exit.)

- [ ] **W-03 — Local store: WasmDbContext + local compute services (Phase 1 start)**
  - **Deps:** W-02
  - **Context:** Phase 1: EF Core SQLite in WASM (db persisted via IndexedDB/OPFS), trimmed to UI reads (items, labels, scans, tags); **local compute services in the wasm scope** so pages need zero changes — pattern: `/mnt/d/Fusion` `samples/TodoApp/UI/ClientStartup.cs` (~line 112: `fusion.AddComputeService<TLocal>(Scoped)`).
  - **Task:**
    1. `WasmDbContext` (new, in the wasm host or a shared `BlazorInventory.Client/Local/` location — shared is better so unit tests can use it): EF Core + `Microsoft.EntityFrameworkCore.Sqlite` (works in WASM), same entity types as the server (`Item`, `ItemLabel`, `LabelScan`, `ItemTag`, `Scanner` — reuse the server model classes; check for Npgsql-specific attributes/column types that need a conditional or a separate `IEntityTypeConfiguration` for SQLite — e.g. `byte[]` is fine, enum-as-string should be fine; the `Fusion` operations/events tables are **excluded** from the wasm context).
    2. Persistence: SQLite file can't live on the real FS in a browser — persist the DB via JS interop: load/save the whole file to **IndexedDB** (or OPFS if available) on start/shutdown (`wwwroot/js/localdb.js` — a small IndexedDB wrapper; the SQLite DB is a few MB at most at v1 data sizes).
    3. Local compute services: for each of `IItemService`, `ILabelService`, `IScanService`, `ITagService` (and `IForeignServerService` if the UI needs it) — a `Wasm*Service` class implementing the **compute surface** (Count/List/Get/ListChildren/etc.) over `WasmDbContext` with the same Mapster projections. **No command handlers in v1** — the local services are read-only; writes are W-06.
    4. `ClientStartup.cs` wasm branch: when running in WASM, register `fusion.AddComputeService<WasmItemService>(Scoped)` etc. **instead of** the RPC clients — so pages that inject `IItemService` transparently get local data. The server-host branch keeps the RPC clients (the interface is the same).
    5. Unit tests (F-03, no browser): `WasmDbContext` against an in-memory/temp-file SQLite — seed rows, run each local compute, assert projections.
  - **Files:** new `BlazorInventory.Client/Local/{WasmDbContext,WasmItemService,WasmLabelService,WasmScanService,WasmTagService}.cs`, `BlazorInventory.Client/wwwroot/js/localdb.js`, `ClientStartup.cs`, wasm host csproj (SQLite package), test project.
  - **Acceptance:** the compute surface of the four services runs over `WasmDbContext` with correct results (tests); pages inject interfaces and are unchanged.
  - **Verify:** `dotnet build`; run the local-compute tests; (UI verification happens in W-04 once data is populated).

- [ ] **W-04 — Full-pull sync: local data stays current (Phase 1 exit)**
  - **Deps:** W-03
  - **Context:** Phase 1: sync service (wasm hosted) — full-pull from server computes on connect/reconnect. "Full-pull is fine until the `Updated` column exists" (F-04 lands it; even then, v1 does full-pull — incremental pull is a possible optimization, not required).
  - **Task:**
    1. `LocalSyncService` (wasm hosted service, started on app startup and on `RpcPeerStateMonitor` state → online transitions): pull all items (pages), labels, scans (recent N — scans can be large; pull all in v1, cap at e.g. 50k, oldest first — decide + document), tags → replace local tables (transactional: delete-all + insert per table, or merge by id).
    2. Guard against concurrent pulls; show sync status in the UI (reuse `TextConnectionStatus` or a small indicator: "Syncing… / Last synced {time} / Offline").
    3. On first launch: empty local DB → initial full pull (with a loading screen — the app shouldn't render empty tables before the first sync completes; `AwaitedComputedStateComponent` already awaits, but the data is local — add an explicit "syncing" state to the sync service that pages can display, e.g. via a small `SyncState` compute).
  - **Files:** `BlazorInventory.Client/Local/{LocalSyncService,SyncState}.cs`, `ClientStartup.cs`, small UI indicator (widget or layout change), wasm host.
  - **Acceptance:** with a populated test env: open `/wasm`, initial sync populates the local DB, all pages show data; **kill the server (or block the network) → all browsing still works** (items, details, labels, scans, tags); restart server → automatic re-sync picks up changes made server-side meanwhile.
  - **Verify:** `dotnet build`; deploy; the Phase 1 exit test: sync → disconnect (browser devtools "Offline" mode) → browse everything → reconnect → verify a server-side change appears after re-sync.

- [ ] **W-05 — Server: client-provided ids + idempotent upsert (Phase 2 prerequisite)**
  - **Deps:** F-01
  - **Context:** Phase 2: offline writes are flushed as existing commands, **idempotent by id, LWW by `Updated`**. For that, the create path must accept a **client-generated id** (the wasm client generates the GUID locally so the same row has the same id on both sides), and re-sending an already-applied command must be a no-op (idempotent).
  - **Task:**
    1. `CRUDService.Update` create branch: if `command.Obj.Id == null` → generate (F-01 behavior); **if `command.Obj.Id != null` and no row exists with that id → create with the client-provided id** (no duplicate rows if a previous flush already created it — that's the idempotency: `Update` on an existing id with equal/older `Updated` = no-op; newer `Updated` = overwrite the mutable fields — the LWW rule, using F-04's `Updated` timestamp).
    2. Implement the LWW check: on update (existing row), compare `Obj.Updated` with the stored `Updated`; older → skip the write (still run invalidation so stale client caches refresh); newer or equal → apply.
    3. `ItemLabel`/`LabelScan` get the same treatment (they go through their own update paths — `LabelService.Scan` creates scans: make the scan id client-provided-able in the command, `ScanLabelCommand + Guid? ScanId`).
    4. Unit tests: create with client id → row with that id; re-create same id → no duplicate; update with older `Updated` → no change; newer → applied.
  - **Files:** `BlazorInventory/BlazorInventory/Services/CRUDService.cs`, `Abstractions/Command/ScanLabelCommand.cs`, `Services/LabelService.cs`, test project.
  - **Acceptance:** all LWW/idempotency tests pass; existing UI flows (no client id) are unchanged.
  - **Verify:** `dotnet build`; run tests; deploy; no regression on normal create/update (test env).

- [ ] **W-06 — Offline writes: outbox + local apply + flush (Phase 2 exit)**
  - **Deps:** W-04, W-05, S-01 (scans with device id), T-01 (if tag writes are wanted — **deferred in v1**)
  - **Context:** Phase 2: outbox table in SQLite (command payloads, generated ids, status, timestamps); local write path: online → server RPC + update local db; offline → apply locally + enqueue; sync worker flushes on reconnect via the existing `UpdateCommand`s, idempotent by id, LWW. **v1 scope: label scans + item/label create/update.** Deferred: tags, photos, deletes, conflict handling beyond LWW.
  - **Task:**
    1. `WasmDbContext` + outbox entity: `OutboxEntry` — `Guid ClientId` (the generated row id), `string CommandType` (e.g. `item-update`, `item-create`, `label-create`, `scan`), `string PayloadJson` (the command's VM as JSON), `DateTimeOffset CreatedAt`, `string? Status` (pending/sent/confirmed/failed), `int Attempts`.
    2. Wasm-side command layer: a local `ICommander`-style dispatcher (`LocalCommander`): for each supported command type — if online (per the sync service's connection state): call the server RPC (with the client-generated id, W-05) **and** update the local tables; if offline: apply locally + enqueue an `OutboxEntry`.
    3. Point the wasm UI at it: `WebScan` (scan), `Item/Create`, `Item/Edit`, label create → call the local commander instead of the RPC client directly (in wasm scope only; server host unchanged).
    4. `OutboxFlushService` (wasm hosted): on reconnect (and periodically while online), take pending entries (oldest first), send each as its command (idempotent, W-05), mark confirmed on success; on repeated failure (e.g. 409/400 that won't heal), mark `failed` + surface a UI warning listing failed entries (retry button). Flush is **single-flight** and stops on first failure (preserve ordering).
    5. Unit tests (no browser): LocalCommander offline → row applied locally + outbox entry; flush online → commands sent in order, entries confirmed; failed entry blocks later ones; idempotent re-flush is a no-op.
  - **Files:** `BlazorInventory.Client/Local/{OutboxEntry,LocalCommander,OutboxFlushService}.cs`, `ClientStartup.cs`, `WebScan.razor(.cs)` + item/label pages (wasm-scoped wiring), test project.
  - **Acceptance:** Phase 2 exit: in the test env, go offline → scan several labels, create an item, edit another → everything appears locally; go back online → the flush sends everything; server DB shows each change **exactly once** (check the DB); no duplicates after a second reconnect.
  - **Verify:** `dotnet build`; run outbox tests; deploy; run the Phase 2 exit scenario end-to-end (including a forced re-flush to prove idempotency).

- [ ] **W-07 — PWA + connection UX (Phase 3)**
  - **Deps:** W-06
  - **Context:** Phase 3: manifest + service worker (offline app shell); connection UX = `RpcPeerStateMonitor` indicator + .NET 10's built-in reconnect modal.
  - **Task:**
    1. `wwwroot/manifest.json` (name, icons 192/512 — generate simple placeholder icons, or reuse the app logo), registered in the wasm `index.html` (`<link rel="manifest">` + theme-color + apple-touch-icon).
    2. Service worker: simplest robust approach — hand-written ~30-line SW in `wwwroot/js/sw.js` (cache-first for `/_framework/*` and static assets, network-first for the page) + registration in `index.html`. (Alternative: `BlazorWebAssembly.PWA`-style tooling if it's available for .NET 10 — check first; a plain SW avoids extra packages.)
    3. Connection UX: the `BarConnectionStatus` widget (already bound to peer state) should reflect: online / offline / reconnecting; ensure the .NET 10 built-in reconnect modal (`components-reconnect-modal` — the Blazor WASM circuit reconnect dialog) is styled/visible for the wasm host (it's client-side, so it applies automatically — verify it doesn't collide with the custom status bar).
    4. Installability check: Chrome/Android "Install app" works; after install, launch with no network → app shell + all local data available (W-04/W-06).
  - **Files:** `BlazorInventory/BlazorInventory.Wasm/wwwroot/{manifest.json, icons/*, js/sw.js}`, `index.html`, possibly `MainLayout`/`BarConnectionStatus` tweaks.
  - **Acceptance:** installable PWA; cold launch offline works (shell + data); online → offline → online transitions show correct status and re-sync/flush happens automatically (W-04/W-06 behaviors, now in the installed app).
  - **Verify:** `dotnet build`; deploy; install in a real phone (the intended mobile client) + desktop Chrome; run the offline cycle on the phone. (Phase 3 exit.)

- [ ] **W-08 — [FUTURE] AOT / bundle-size optimization**
  - **Deps:** W-07
  - **Context:** wasm-offline.md risks: bundle size (SQLite interop; AOT later).
  - **Task (when the bundle is a real problem — measure first):** publish the wasm host with AOT (`-p:BlazorWebAssemblyAOT=true`), trim, and measure the delta; the SQLite native interop may need trimming exceptions or a different persistence (e.g. pure-JS storage of rows instead of a SQLite file — a bigger design change, decide then); produce a size report (framework files vs app vs interop) and a go/no-go on AOT.
  - **Acceptance:** a size report + decision; if AOT adopted: app still passes the W-04/W-06 acceptance tests with a materially smaller download.
  - **Verify:** build with AOT, measure, re-run the offline acceptance scenarios.
