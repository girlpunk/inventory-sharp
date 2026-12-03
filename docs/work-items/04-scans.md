# 04 — Scans

Every read creates a `LabelScan` with device identity, optional geolocation, and
a visible audit trail (requirements §5).

**Current state:** `LabelScan` has label, optional `ScannerId`, optional
lat/long, `Scanned` time, `ScanType`. WebScan never sets `ScannerId` (always
null); `Scanner` has no stable device id; geolocation is requested on **every**
scan and is broken on Linux/Docker (case mismatch: code binds `"./Geolocation.js"`,
file is `wwwroot/geolocation.js`); the item-details `ScansWidget` is a read-only
basic list; no scanner management page (`IScannerService` unimplemented);
no keyboard-wedge support.

## Items

- [ ] **S-01 — Device identity: auto-register a stable per-browser scanner**

  **Deps:** F-01

  **Context:** §5: the web/mobile client auto-registers a `Scanner` with a
  **stable per-browser id**, so every scan is attributed to a device (the
  location audit trail). Today scans have no device at all.

  **Task:**
  1. `Scanner.DeviceId` (`string`, unique) + migration.
  2. Client: a small JS interop helper (e.g. `DeviceIdService` in the Client
     project) that reads `localStorage['scanner-device-id']`, creating a random
     GUID if absent.
  3. `ScanLabelCommand`: add `string? ScannerDeviceId`.
  4. `LabelService.Scan`: when `command.ScannerId == null` and
     `command.ScannerDeviceId` is present — look up the scanner by `DeviceId`;
     if missing, create one (name like `Browser {first 8 chars}`, type `QR`, no
     coords) and use it. Keep explicit `ScannerId` (fixed readers, API
     consumers) taking precedence.
  5. `WebScan.razor.cs`: pass the device id on every `ScanLabelCommand`.

  **Files:** `BlazorInventory/BlazorInventory/Data/Models/Scanner.cs` (+
  migration), `BlazorInventory.Abstractions/Command/ScanLabelCommand.cs`,
  `BlazorInventory/BlazorInventory/Services/LabelService.cs`, new
  `BlazorInventory/BlazorInventory.Client/DeviceId/DeviceIdService.cs` (+ small
  JS or `JSRuntime` with `localStorage`), `WebScan.razor.cs`

  **Acceptance:**
  - Scanning from a browser creates a scanner on first use and reuses it across
    scans and browser sessions (same `localStorage`).
  - `labelscans.scanner_id` is populated for web scans.
  - A fixed scanner (explicit `ScannerId`) is unaffected.

  **Verify:** In the test environment: scan twice from the same browser → same
  `ScannerId`; from a different browser → different one. `psql: select id, name,
  "deviceId" from scanners;`.

- [ ] **S-02 — Geolocation: fix Linux 404 + per-scan prompt with defaults**

  **Deps:** S-01

  **Context:** §5: geo is **optional** — mobile prompts per scan (default off,
  opt-in), laptop off by default, fixed scanners use their static coords.
  Current behavior: every scan geolocates (high-accuracy → low-accuracy
  fallback). The JS binding is broken on the deployed (Linux) environment:
  `Client/Geolocation/GeolocationService.cs` binds `"./Geolocation.js"` but the
  file is `BlazorInventory/BlazorInventory/wwwroot/geolocation.js` (lowercase) —
  404 on case-sensitive filesystems.

  **Task:**
  1. Fix the binding to `"./geolocation.js"` (or rename the file — fix the code,
     keep the filename).
  2. Preference: `localStorage['geo-preference']` ∈ `ask` / `always` / `never`,
     default `ask` on mobile, `never` on desktop. Mobile/desktop detection: a
     simple UA check (note in code that this is a heuristic).
  3. WebScan: before geolocating, apply the preference; on `ask`, show a small
     "Include location?" prompt in the scan modal with a "remember choice"
     option. When denied/off, send no coords (the existing
     `command ?? scanner` fallback already gives fixed scanners their static
     coords — keep that).
  4. Keep `LabelScan.Latitude/Longitude` as the stored result (no schema change).

  **Files:** `BlazorInventory/BlazorInventory.Client/Geolocation/GeolocationService.cs`,
  `BlazorInventory/BlazorInventory.Client/WebScan.razor` (+ `.cs`)

  **Acceptance:**
  - Geolocation works in the deployed Linux environment (no 404).
  - Mobile: prompted per scan (default off); choice remembered.
  - Desktop: no coords by default; opt-in via preference.
  - A fixed scanner's static coords still land on scans when the user gives no
    location.

  **Verify:** In the test environment: desktop scan → no coords; set preference
  to always → coords appear; emulate a mobile UA (devtools) → prompt shows.

- [ ] **S-03 — Item scan history: when / where / by which device**

  **Deps:** S-01 (device on scans)

  **Context:** §5: the item history shows past scans (when, where, by device).
  Today `Widgets/ScansWidget.razor` is a basic read-only list. MapBox is
  unusable (no `mapboxgl.accessToken`, script loaded twice) — don't fix MapBox
  here; link to OpenStreetMap instead (no token needed).

  **Task:**
  1. Extend `LabelScanView` with display fields: `ScannerName?`,
     `LabelIdentifier?` (and `LabelItemId`/`ItemName` if not already present —
     check the current VM first). Add Mapster config in `ClientStartup`
     (`ConfigureSharedServices` already calls `AddMapster` with no custom
     register — add one) if the `Scanner.Name` → `ScannerName` flattening does
     not map automatically.
  2. `ScansWidget`: table/list per item with — timestamp (UTC + local), device
     (scanner name, or "unknown"), label identifier, type, location (lat/long as
     text + an "open in OpenStreetMap" link
     `https://www.openstreetmap.org/?mlat={lat}&mlon={lon}#map=16/{lat}/{lon}`).
  3. `ScanService.List(itemId)` compute already exists — keep it; just ensure the
     projection carries the new fields.

  **Files:** `BlazorInventory.Abstractions/ViewModels/LabelScanView.cs`,
  `BlazorInventory/BlazorInventory/Services/ScanService.cs`,
  `BlazorInventory/BlazorInventory.Client/ClientStartup.cs` (Mapster config),
  `BlazorInventory/BlazorInventory.Client/Widgets/ScansWidget.razor` (+ `.cs`)

  **Acceptance:**
  - The item-details page shows a scan history with time, device name, label
    identifier, and location (with a working OSM link when coords exist).
  - Scans from two different devices are distinguishable.

  **Verify:** In the test environment: scan the same item from two browsers,
  check the history rows.

- [ ] **S-04 — Scanner management pages + scanner picker in WebScan**

  **Deps:** S-01

  **Context:** `IScannerService` (Abstractions) is declared but not implemented or
  registered. Fixed readers (file 12) and static-coord scanners need a place to
  be configured. WebScan has no way to select which scanner a scan is attributed
  to (relevant for testing fixed-reader behavior from a laptop).

  **Task:**
  1. Implement `ScannerService : CRUDService<Scanner, ScannerView>` and register
     it in `ConfigureFusionServices` (`Program.cs`).
  2. Pages: `/Scanner/` list (name, type, device id, coords, parent item link),
     `/Scanner/Create` + `/Scanner/{id}/Edit` (name, type, static lat/long,
     parent item via the I-03 picker — fixed readers set this), delete with
     confirm. Nav item.
  3. WebScan modal: optional **scanner** select (defaults to the auto-registered
     browser scanner from S-01) so a user can attribute a scan to another
     registered scanner (e.g. a fixed reader's).

  **Files:** new `BlazorInventory/BlazorInventory/Services/ScannerService.cs`,
  `Program.cs`, new `Pages/Scanner/*.razor` (+ `.cs`), `Layout/MainLayout.razor`,
  `WebScan.razor` (+ `.cs`)

  **Acceptance:**
  - Scanners can be listed/created/edited/deleted in the UI.
  - A fixed scanner can be configured with static coords and a parent item.
  - A scan can be attributed to a selected scanner.

  **Verify:** In the test environment: create a "kitchen scanner" with coords +
  parent; scan with it selected; check the scan row and item history.

- [ ] **S-05 — [FUTURE] Keyboard-wedge scanner support**

  **Deps:** S-01

  **Context:** USB keyboard-wedge scanners type the code + Enter. WebScan today
  only offers camera decode (ZXingBlazor) and manual input.

  **Task:**
  1. In the WebScan modal, a "Keyboard scanner: on/off" toggle (default on).
  2. When on: listen for fast key sequences ending with Enter (document-level
     `keydown`, or a hidden always-focused input) → feed the buffer into the
     existing `Lookup()` path.
  3. Ignore normal typing (rate threshold / length heuristic).

  **Files:** `WebScan.razor` (+ `.cs`), small JS in `wwwroot` if needed

  **Acceptance:** With a USB wedge plugged in, a scan in the browser creates a
  `LabelScan` without using the camera.

  **Verify:** Test environment with a USB scanner (or a scripted fast key
  sequence + Enter as a simulation).
