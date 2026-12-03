# 07 — REST API v1 (§11)

A thin REST facade over the existing Fusion services for external consumers (home dashboard, monitoring/log system, later the laundry reader app). ASP.NET Core controllers, Authentik-issued OIDC bearer tokens, any client language. The Blazor UI keeps using Fusion RPC — the REST API is a separate surface over the same services.

**Current state:** no controllers, no `MapControllers`, no bearer-token auth. Fusion's `AddMvc().AddControllers()` exists but is Fusion-internal only.

**Conventions for this file** (apply to every endpoint): route prefix `/api/v1`; `[Authorize(AuthenticationSchemes = "Bearer")]` per controller (do **not** change the global default schemes — Blazor's cookie auth must keep working); JSON in/out; `Guid` ids in route/query as `{guid}`; errors as problem details (`Results.Problem`), 404 for unknown ids, 400 for invalid input; no new secrets (reuse `Auth:*` config).

---

- [ ] **R-01 — REST plumbing: bearer auth over Authentik, controllers wired, ping endpoint**
  - **Deps:** F-03 (have a place for tests)
  - **Context:** §11: REST, Authentik-issued OIDC tokens, any language. Existing OIDC config: `Auth:MetadataAddress` (Authentik), `Auth:ClientId`. The Blazor app currently authenticates with cookie schemes (`IdentityConstants.ApplicationScheme` + `OIDC` sign-in); the API must authenticate with **bearer** tokens in the `Authorization: Bearer` header.
  - **Task:**
    1. `Program.cs` auth: add a **separate** bearer scheme (the existing cookie schemes stay the app defaults) that validates tokens against the Authentik OIDC provider:
        ```csharp
        services.AddAuthentication()
            .AddJwtBearer("ApiBearer", o =>
            {
                o.Authority = configuration["Auth:MetadataAddress"]; // OIDC discovery → signing keys
                o.Audience = configuration["Auth:ClientId"];
            });
        ```
        With `Authority` set, `AddJwtBearer` fetches the provider metadata (JWKS) and validates signatures — no static key needed. `Microsoft.AspNetCore.Authentication.JwtBearer` ships with the ASP.NET Core shared framework (no new NuGet — verify at build; add the package only if the build complains). Controllers select this scheme explicitly (see file conventions).
    2. `services.AddControllers().AddJsonOptions(...)` (System.Text.Json defaults are fine) + `app.MapControllers()` after the existing routing/auth pipeline. Controllers live in a new `BlazorInventory/BlazorInventory/Api/` folder (namespaced `BlazorInventory.Api.V1`).
    3. Smoke endpoint: `GET /api/v1/ping` → `{ "status": "ok", "time": ... }`, `[Authorize(AuthenticationSchemes = "ApiBearer")]`.
    4. **Spike (do this first, commit the findings as a code comment or note in `docs/`):** from a controller, call a Fusion service two ways and confirm both work with the same DI: (a) **compute**: inject `IItemService` directly and call `List(...)` — computes are plain method calls in SingleServer mode, so this should work; (b) **command**: inject `ICommander` and `Call` an `UpdateCommand<ItemView>` — confirm the operation pipeline runs (DB write + invalidation pass). If (a) does not work (session/DB-hub scoping), the fallback is to call the service through the session — document the working recipe in the Api folder's `README.md`, because every later endpoint (R-02…) follows it.
  - **Files:** `BlazorInventory/BlazorInventory/Program.cs`, new `BlazorInventory/BlazorInventory/Api/V1/{PingController.cs, README.md}`.
  - **Acceptance:** with a valid Authentik user token (obtain via `authentik_app_api_token` flow or the test env's login — get one from the user), `curl -H "Authorization: Bearer $T" .../api/v1/ping` → 200; without token → 401; with an invalid token → 401. The Blazor UI's cookie login still works (no regression). The spike's working recipe is documented.
  - **Verify:** `dotnet build`; deploy; curl with/without token; `git grep "MapControllers"` present; check UI login in the test env.

- [ ] **R-02 — Items API: CRUD, search, location path**
  - **Deps:** R-01, I-01 (ancestors compute for location path), I-04 (search)
  - **Context:** §11 consumer #1: home dashboard (read-only item locations). Endpoint list per §11: items CRUD, search, location path.
  - **Task:** `ItemsController` (`/api/v1/items`):
    - `GET /api/v1/items?search=&parentId=&missing=&page=&pageSize=` → paged list (reuse `IItemService.List` compute; search param = I-04's search logic — if I-04's search is a separate compute, expose it; if not, add a `Search(query)` compute to `IItemService` in this item).
    - `GET /api/v1/items/{id:guid}` → full item including labels, tags, photos (metadata only — no photo bytes), and **`locationPath`: `[{id,name}, …]`** from I-01's ancestors compute (root → item).
    - `POST /api/v1/items` → create (`UpdateCommand<ItemView>` with `Id = null` via the R-01 commander recipe).
    - `PATCH /api/v1/items/{id:guid}` → update name/description/parentId (parent change = the I-03 `SetItemParentCommand` when `parentId` present, else `UpdateCommand`).
    - `DELETE /api/v1/items/{id:guid}` → `DeleteCommand<ItemView>`.
    - `GET /api/v1/items/{id:guid}/children` → direct children.
  - **Files:** `BlazorInventory/BlazorInventory/Api/V1/ItemsController.cs`, DTOs in `Api/Models/` (request/response records — keep VMs internal to Fusion; map with Mapster or plain property assignment), touch `Abstractions/Service/IItemService.cs` only if the search compute is missing.
  - **Acceptance:** all endpoints return correct data with a bearer token (verify against the test env DB); `locationPath` matches the UI breadcrumbs (I-01); unauthenticated → 401; unknown id → 404.
  - **Verify:** `dotnet build`; unit/integration test for the DTO mapping (F-03); deploy; curl each endpoint against real data; check one item's `locationPath` against the UI.

- [ ] **R-03 — Labels API: create + lookup by identifier / human-readable code**
  - **Deps:** R-01, L-01 (HR code), L-02 (QR URL labels)
  - **Task:** `LabelsController` (`/api/v1/labels`):
    - `GET /api/v1/labels/{identifier}` → the label + its item (or 404). Identifier lookup = exact match on `ItemLabel.Identifier` (covers QR URL identifiers from L-02 and UHF codes).
    - `GET /api/v1/labels?humanReadableCode=` → lookup by L-01's human-readable code.
    - `POST /api/v1/labels` → create `{ itemId, identifier, labelType, humanReadableCode?, foreignServerId? }` (`UpdateCommand<ItemLabelView>`); 409 if identifier already exists.
    - `DELETE /api/v1/labels/{id:guid}`.
  - **Files:** `BlazorInventory/BlazorInventory/Api/V1/LabelsController.cs`, DTOs.
  - **Acceptance:** lookup by a real UHF code and by a QR-URL identifier both return the right item; HR-code lookup works; duplicate identifier → 409.
  - **Verify:** `dotnet build`; deploy; curl with real label identifiers from the test env.

- [ ] **R-04 — Scans API: create + history**
  - **Deps:** R-01, S-01 (device identity)
  - **Task:** `ScansController` (`/api/v1/scans`):
    - `GET /api/v1/scans?itemId=&labelId=&since=&until=&page=&pageSize=` → scan history (the existing `IScanService.List` computes; add query filtering if missing).
    - `POST /api/v1/scans` → `{ identifier | labelId, scannerDeviceId?, latitude?, longitude?, inventoryRunId? }` → `ScanLabelCommand` via the commander recipe; response includes the created scan + resolved item (same `ScanLabelResult` shape as the RPC). Unknown label → 404 (v1: no auto-create via API — that's the UI flow; note it as a future item).
  - **Files:** `BlazorInventory/BlazorInventory/Api/V1/ScansController.cs`, DTOs, possibly extend `Abstractions/Service/IScanService.cs` (query params).
  - **Acceptance:** a scan created via API shows up in the UI's scan list/history (S-03); item's scan history filters work; unauthenticated → 401.
  - **Verify:** `dotnet build`; deploy; POST a scan, verify in the UI; GET history filtered by item.

- [ ] **R-05 — Tags API: read/write (namespaced)**
  - **Deps:** R-01, T-01 (tag values)
  - **Context:** §11 consumer #2: the monitoring/log system writes tags like `monitoring:log-id`.
  - **Task:** `TagsController` (`/api/v1/items/{itemId:guid}/tags`):
    - `GET` → all tags of the item (`[{key, value}]`).
    - `GET ?key=monitoring:log-id` → single tag value (404 if absent).
    - `PUT ?key=` with body `{ "value": "..." }` → upsert (T-01's upsert via `ITagService.Update`).
    - `DELETE ?key=`.
  - **Files:** `BlazorInventory/BlazorInventory/Api/V1/TagsController.cs`.
  - **Acceptance:** the monitoring system's pattern (PUT a namespaced tag, read it back) works end-to-end; tag changes via API are visible in the UI (TagsWidget).
  - **Verify:** `dotnet build`; deploy; curl PUT/GET/DELETE on a real item; check UI.

- [ ] **R-06 — Photos API: upload, list, download, delete**
  - **Deps:** R-01, I-07 (PhotoService)
  - **Task:** `PhotosController` (`/api/v1/items/{itemId:guid}/photos`):
    - `POST` — multipart form upload (`IFormFile` + optional `title`), stored via I-07's photo command; 413/400 for oversized (define a max, e.g. 10 MB — note in the response).
    - `GET` → metadata list (no bytes).
    - `GET /{photoId:guid}` → the image bytes with correct `Content-Type` (stored on upload).
    - `DELETE /{photoId:guid}`.
  - **Files:** `BlazorInventory/BlazorInventory/Api/V1/PhotosController.cs`, touch I-07's service if a `Delete` command is missing.
  - **Acceptance:** upload via curl (`-F file=@...`), download returns identical bytes, UI shows the photo, delete removes it.
  - **Verify:** `dotnet build`; deploy; curl upload/download round-trip (compare hashes); check UI.

- [ ] **R-07 — [FUTURE] Service-account auth (client credentials) for non-human consumers**
  - **Deps:** R-01
  - **Context:** §11: "client-credentials considered for services" — the monitoring system and laundry reader app are machines, not users.
  - **Task (future, when a non-user consumer actually needs it):** configure an Authentik application with the `client_credentials` grant; accept those tokens on the API (same `ApiBearer` scheme — tokens from the same issuer validate identically; scope/audience may differ, so check `aud`); optional per-service roles (e.g. a "monitoring" token can write tags but not delete items — pair with the admin/user role split, an open item in requirements §17).
  - **Acceptance:** a client-credentials token (no user login) can call the endpoints its scope allows.
  - **Verify:** deploy; obtain a client-credentials token from Authentik; curl.
