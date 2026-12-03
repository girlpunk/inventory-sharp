# 10 — Tags as plugin foundation + v1 plugins (§9)

Tags are namespaced key+value pairs (T-01); the namespace is the plugin's scope. The plugin foundation lets a plugin (1) declare its tag namespace, (2) contribute rendered info to the item view, (3) provide a report over items matched by its tags, (4) react to scan/inventory events (UI alerts), (5) emit in-app notifications. v1 ships two plugins: **external reference display** (read-only) and **food expiry** (built on D-03's `product:*` tags). Laundry is in file 12.

**Current state:** T-01/T-02 give tags their values and an editor. No plugin system, no notifications.

---

- [ ] **P-01 — Plugin foundation: interfaces, host, notification entity**
  - **Deps:** T-01
  - **Context:** §9 v1 plugin capabilities (1)–(5). Notifications v1 = in-app list/alerts only.
  - **Task:**
    1. New folder `BlazorInventory.Abstractions/Plugins/`:
       ```csharp
       [MemoryPackable] public record PluginSection(string Title, string Html);  // rendered content; Html built by the plugin
       public interface IInventoryPlugin {
           string Id { get; }              // stable id, e.g. "food-expiry"
           string Name { get; }            // display name
           string? TagNamespace { get; }   // e.g. "product" — null = doesn't own tags
       }
       public interface IPluginItemViewContributor : IInventoryPlugin {
           Task<IReadOnlyList<PluginSection>> DescribeItemAsync(Guid itemId, CancellationToken ct = default);
       }
       public interface IPluginReport : IInventoryPlugin {
           string ReportTitle { get; }
           Task<IReadOnlyList<PluginReportRow>> RunReportAsync(CancellationToken ct = default);
       }
       [MemoryPackable] public record PluginReportRow(string ItemId, string Title, string Detail, Uri? Link);
       public interface IPluginEventSubscriber : IInventoryPlugin {
           Task OnScanAsync(ScanLabelResult result, CancellationToken ct = default);
           Task OnInventoryRunFinishedAsync(Guid runId, CancellationToken ct = default);  // C-05
       }
       ```
       (All interfaces may inherit from a single `IInventoryPlugin` so one class can implement several — `IEnumerable<T>` resolution in DI makes a plugin that implements `IPluginReport` + `IPluginEventSubscriber` a single registration.)
    2. Notifications: model `Notification : BaseModel` — `string Message`, `Guid? ItemId`, `DateTimeOffset Created`, `bool Read` + migration; `NotificationView`; `INotificationService` (computes: `UnreadCount()`, `List(unreadOnly: bool)`; command `MarkAllRead`) + service + registration.
    3. `PluginHost` (server service): holds `IEnumerable<IPluginItemViewContributor>`, `IEnumerable<IPluginReport>`, `IEnumerable<IPluginEventSubscriber>` from DI; `DispatchScan(result)` / `DispatchRunFinished(runId)` call every subscriber **with per-subscriber try/catch** (one plugin's failure never breaks a scan) and log errors.
    4. Wiring: `LabelService.Scan` → `PluginHost.DispatchScan` after the scan is created (inside the command, after invalidation-triggering writes; subscribers may emit notifications through `INotificationService` commands/EF writes). `InventoryRunService.FinishInventoryRunCommand` → `DispatchRunFinished`.
    5. `IPluginService` (Abstractions) with compute `GetItemSections(itemId) → IReadOnlyList<(string PluginId, string Name, string Title, string Html)>` — aggregates contributors; invalidated on tag changes (extend `TagService`'s invalidation pass to also invalidate the plugin sections for that item) and on notification changes (for the bell).
    6. Unit tests: plugin with a stub contributor/report/subscriber — host dispatch isolates failures; sections compute returns the stub's output.
  - **Files:** `BlazorInventory.Abstractions/Plugins/*.cs`, `Abstractions/ViewModels/NotificationView.cs`, `Abstractions/Command/` (MarkAllRead), `Abstractions/Service/{INotificationService,IPluginService}.cs`, `BlazorInventory/BlazorInventory/Data/Models/Notification.cs` + migration, `BlazorInventory/BlazorInventory/Services/Plugins/{PluginHost,PluginService,NotificationService}.cs`, `Services/{LabelService,InventoryRunService,TagService}.cs`, `Program.cs`, test project.
  - **Acceptance:** DI resolves all plugin interfaces; scan dispatch calls subscribers with failure isolation (test); notifications can be created/read via the service; sections compute works with a stub plugin.
  - **Verify:** `dotnet build`; run tests; (no UI yet — that's P-02).

- [ ] **P-02 — Plugin UI: item sections, reports page, notification bell**
  - **Deps:** P-01
  - **Task:**
    1. Item details page: below the existing widgets, render `IPluginService.GetItemSections(itemId)` as AntDesign `Card`s grouped by plugin name (Html inside — plugin-controlled markup; keep it simple text/links in v1 plugins).
    2. `Pages/Plugins/Index.razor` — one section per plugin that implements `IPluginReport`: report title + a table of rows (Title, Detail, link → item page). Add "Plugins" to the menu (F-05).
    3. `MainLayout` header: notification bell (AntDesign Badge with `INotificationService.UnreadCount()` — a `ComputedStateComponent`-based widget so it live-updates) → dropdown/popover listing recent notifications (link to item when `ItemId` set), "mark all read" action.
    4. Wire the plugin-sections compute invalidation into the item details page (it re-renders when tags change, per P-01).
  - **Files:** `BlazorInventory.Client/Pages/Item/Details.razor`, new `Pages/Plugins/Index.razor(.cs)`, `Layout/MainLayout.razor`, new `Widgets/NotificationBell.razor(.cs)`.
  - **Acceptance:** in the test env: a stub/test plugin's section appears on item pages; the reports page renders it; creating a notification (via test plugin or SQL) makes the badge count increment and the list show it; mark-all-read clears it.
  - **Verify:** `dotnet build`; deploy; inspect all three surfaces (temporarily register a demo plugin with obvious output for the test env, remove it after verification — or keep the two real plugins' output as the check).

- [ ] **P-03 — External reference plugin (read-only)**
  - **Deps:** P-02
  - **Context:** §9 v1 plugin: tags referencing other systems (monitoring/log IDs) displayed on the item page + exposed via the API (R-05 already exposes all tags — no extra API work).
  - **Task:** `Plugins/ExternalReferencePlugin.cs` (server): `IPluginItemViewContributor` + `IPluginReport`, `TagNamespace = "monitoring"`:
    - Section "External references": one line per `monitoring:*` tag on the item (`{key} = {value}`), e.g. `monitoring:log-id = 48213`.
    - Report "Items with external references": one row per item that has any `monitoring:*` tag (Detail = the tag summary).
  - **Files:** `BlazorInventory/BlazorInventory/Services/Plugins/ExternalReferencePlugin.cs`, `Program.cs` (registration).
  - **Acceptance:** setting `monitoring:log-id` on an item (via the T-02 tag editor or the R-05 API) → the section appears on the item page immediately; the report lists it.
  - **Verify:** `dotnet build`; deploy; set a tag in the UI, check item page + plugins page.

- [ ] **P-04 — Food expiry plugin**
  - **Deps:** P-02, D-03 (`product:expiry-date` tags)
  - **Context:** §9: report items expiring soon + alert during inventory that food should be discarded (data from §8).
  - **Task:** `Plugins/FoodExpiryPlugin.cs` (server): `IPluginItemViewContributor` + `IPluginReport` + `IPluginEventSubscriber`, `TagNamespace = "product"`:
    - Item section "Food expiry" (only when the item has `product:expiry-date`): status line — ✅ in date / ⚠️ expiring within 30 days / ❌ expired since {date}.
    - Report "Expiring food": rows for items with expiry ≤ 30 days or expired (Detail = the date + status).
    - Scan event: when a scanned item's `product:expiry-date` is in the past → create a notification ("{item} is expired ({date}) — consider discarding it") via `INotificationService`.
  - **Files:** `BlazorInventory/BlazorInventory/Services/Plugins/FoodExpiryPlugin.cs`, `Program.cs`.
  - **Acceptance:** item with a past expiry date → red section + report row + notification when scanned; item with a date 10 days out → warning section; item with no product tags → no section.
  - **Verify:** `dotnet build`; deploy; create test items with `product:expiry-date` set (past / near / future — via the tag editor), check item page, plugins page, and scan one to trigger the notification.

- [ ] **P-05 — [FUTURE] Email notifications**
  - **Deps:** P-01
  - **Context:** §9: notifications v1 = in-app only; email (Authentik/SMTP) is a later extension.
  - **Task (when needed):** SMTP transport (config: `Notifications:Smtp:*` — new config keys, no secrets in code; host/user via deployment env vars), a delivery worker that sends unread notifications older than a threshold, per-user suppression settings. Authentik user emails are available via the OIDC email claim (already requested).
  - **Acceptance:** a created notification is delivered by email in the test env (with a local SMTP sink for dev).
  - **Verify:** `dotnet build`; deploy with SMTP sink; trigger a notification (P-04 flow); check the sink.
