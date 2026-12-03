# 09 — Product code decoding (§8)

Consumables (food, medication) ship with QR/barcodes carrying product data. Scanning a code that no local label matches should decode it (v1: **GS1 Application Identifiers**), pre-fill a new-item form, and store the decoded fields as `product:*` tags that the food-expiry plugin (§9) consumes.

**Current state:** `WebScan` decodes barcodes with ZXingBlazor (decode only — no GS1 AI parsing); unknown codes just offer a blank "Create New Item" (L-05). No decoding layer.

---

- [ ] **D-01 — Decoder interface + registry + tests**
  - **Deps:** F-03
  - **Context:** §8 [D]: pluggable `IProductCodeDecoder` registered by code prefix/format: `code → DecodedProductInfo?`.
  - **Task:**
    1. New folder `BlazorInventory.Abstractions/Decoding/`:
       ```csharp
       [MemoryPackable] public record DecodedProductInfo(
           string? Gtin, string? Name, string? Brand, string? Description,
           DateTimeOffset? ExpiryDate, DateTimeOffset? ProductionDate,
           string? Lot);
       public interface IProductCodeDecoder {
           string Format { get; }              // e.g. "gs1"
           bool CanDecode(string code);        // cheap prefix/shape check, no I/O
           DecodedProductInfo? Decode(string code);  // null = "I can't parse this"
       }
       public interface IProductCodeDecoderRegistry {
           DecodedProductInfo? TryDecode(string code);  // first decoder whose CanDecode passes
       }
       ```
       Keep decoders **synchronous and pure** (no I/O in v1 — GTIN→name lookups are explicitly out of scope, requirements §17); they run inside the scan command's DB scope.
    2. Server: `ProductCodeDecoderRegistry` over `IEnumerable<IProductCodeDecoder>` from DI.
    3. Unit tests: registry picks the right decoder, returns null when no decoder matches.
  - **Files:** `BlazorInventory.Abstractions/Decoding/{DecodedProductInfo,IProductCodeDecoder,IProductCodeDecoderRegistry}.cs`, `BlazorInventory/BlazorInventory/Services/Decoding/ProductCodeDecoderRegistry.cs`, `Program.cs`, test project.
  - **Acceptance:** interface + registry compile, are DI-wired, and unit tests pass.
  - **Verify:** `dotnet build`; run tests.

- [ ] **D-02 — GS1 Application-Identifier decoder**
  - **Deps:** D-01
  - **Context:** §8 v1 decoder: GS1 AIs — **(01)** GTIN (14 digits), **(17)** expiry date, **(11)** production date, **(10)** lot number — covers medication + many food products.
  - **Task:**
    1. `Services/Decoding/Gs1Decoder.cs` (`Format = "gs1"`):
       - `CanDecode`: the code starts with a 2-digit AI that is a known GS1 AI ((01), (10), (11), (17) — keep a small table, easy to extend) **and** is plausibly a GS1 payload (digits, reasonable length).
       - `Decode`: walk the payload AI by AI: (01) → fixed 14 digits → `Gtin`; (17)/(11) → fixed 6 digits `YYMMDD` → `ExpiryDate`/`ProductionDate` (20xx century; validate as a real date — `DateTimeOffset` UTC noon); (10) → variable-length: read until the next known AI's 2 digits (or end of string) → `Lot`. Unknown AIs in between: skip using the GS1 fixed-length table for known ones; if an unknown AI is encountered with no length, stop and return what was parsed so far (don't fail the whole decode).
       - Return `null` if (01) is absent **and** no date/lot parsed (nothing useful).
    2. Unit tests (the real verification): canonical examples — `(01)01234567890128(17)250831(10)ABC123` → Gtin `01234567890128`, expiry 2025-08-31, lot `ABC123`; production-date variant; lot with no terminator; unknown AI in the middle; non-GS1 junk → null; (01) only.
  - **Files:** `BlazorInventory/BlazorInventory/Services/Decoding/Gs1Decoder.cs`, test project (GS1 test suite).
  - **Acceptance:** all GS1 tests pass; decoder is pure/synchronous.
  - **Verify:** `dotnet build`; run tests.

- [ ] **D-03 — Decode-in-scan flow: pre-filled create prompt + product tags**
  - **Deps:** D-02, L-05 (unknown-scan flow), T-01 (tag values)
  - **Context:** §8 flow: scan a code that decodes (no local label) → prompt to create an item **pre-filled** (name/description — from the decoder when available; GTIN→product-name lookup is out of scope, so name is user-typed, with the brand/description pre-filled when the decoder provides them); expiry & lot become tags (`product:expiry-date`, …) feeding the food-expiry plugin.
  - **Task:**
    1. Abstractions: new command or extension of the unknown-scan result — `IDecodingService` with a compute `Decode(string code) → DecodedProductInfo?` (thin wrapper over the registry; unit-testable). Register in `Program.cs`.
    2. `WebScan` (unknown-code branch, L-05): call the decode RPC with the scanned identifier; if it returns a `DecodedProductInfo` → the "Create New Item" prompt is **pre-filled**: description = brand/description from the decode, and a note line "GS1: GTIN {gtin} · expires {date} · lot {lot}". Navigate to `/Item/Create` with the extra query params (extend the existing query-param mechanism: `gtin`, `expiry`, `lot`, `production`, `brand`).
    3. `Item/Create`: read the new query params; on submit, additionally create tags (T-01 upserts): `product:gtin` = gtin, `product:expiry-date` = ISO date, `product:lot` = lot, `product:production-date` = ISO date (only the ones present).
    4. Also decode on the **create form directly** (not just via scan): if the user types a GS1 identifier in the Create form's Identifier field, decode on blur and pre-fill the same fields (cheap: same compute).
    5. Item details: show `product:*` tags clearly (they're plain tags — no special UI beyond T-02's grouping).
  - **Files:** `BlazorInventory.Abstractions/Service/IDecodingService.cs` + `Abstractions/Decoding/`, `BlazorInventory/BlazorInventory/Services/Decoding/DecodingService.cs`, `Program.cs`, `BlazorInventory.Client/WebScan.razor(.cs)`, `BlazorInventory.Client/Pages/Item/Create.razor(.cs)`, test project.
  - **Acceptance:** scanning a GS1 code that matches no local label → the create prompt is pre-filled with the decoded brand/description and the GTIN/dates/lot are visible; submitting creates the item with the four `product:*` tags (visible in TagsWidget); the same item later scanned by its local label works normally.
  - **Verify:** `dotnet build`; unit test the DecodingService wrapper; deploy; scan a real GS1 barcode (a food/medication package in the test env) and walk the create flow.

- [ ] **D-04 — [FUTURE] Non-GS1 decoders**
  - **Deps:** D-02
  - **Context:** §17 open item: other formats (store-specific QR payloads, Open Food Facts codes, …) — "collect as encountered".
  - **Task (when a real format is encountered):** add `IProductCodeDecoder` implementations for the format (pure parsing or a lookup service — if a network lookup is required, the interface may need an async variant; decide then), register in DI, add tests with real captured payloads. Each format = a small standalone PR.
  - **Acceptance:** real payloads of the new format decode correctly in tests and in the D-03 flow.
  - **Verify:** `dotnet build`; run tests; deploy; scan a real code.
