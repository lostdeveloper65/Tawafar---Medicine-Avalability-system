# Tawafar (توافر) — Nationwide Medicine Availability & Pharmacy Trust Network

**Tawafar** is an ASP.NET Core MVC web platform built for the **Digital Egypt Pioneers Initiative (DEPI)**. It solves a critical healthcare challenge in Egypt: patients wasting hours visiting pharmacies only to discover a needed medicine is out of stock. Tawafar connects patients with **verified pharmacies** carrying live, freshness-tracked inventory—combining **bilingual English/Arabic search**, **Haversine distance + reliability smart ranking**, **dark-mode-aware interactive Leaflet mapping**, **atomic medicine reservations with 4-digit pickup verification**, **custom role-aware onboarding with SMTP email confirmation**, **OpenFDA-assisted catalog requests with Admin regulatory approval**, and **crowdsourced self-healing stock audits**.

> **Release 1 MVP Scope:** Seeded with realistic Egyptian pharmacies across **Cairo & Qalyubia** (Nasr City, Maadi, Heliopolis, Shubra El-Kheima, Qaha, and Benha) and 15 common Egyptian catalog medicines, engineered for nationwide deployment across Egypt.

---

## Table of Contents

1. [Project Overview & The Trust Incentive Loop](#1-project-overview--the-trust-incentive-loop)
2. [Core Business Logic & Engineering Highlights](#2-core-business-logic--engineering-highlights)
3. [Complete Endpoints & Routes Reference](#3-complete-endpoints--routes-reference)
4. [Demo Accounts & Live Walkthrough Guide](#4-demo-accounts--live-walkthrough-guide)
5. [Running the Project on Another PC (Cross-Platform Setup)](#5-running-the-project-on-another-pc-cross-platform-setup)
6. [Release Roadmap (Current & Future Releases)](#6-release-roadmap-current--future-releases)

---

## 1. Project Overview & The Trust Incentive Loop

### The Trust Incentive Loop

Most inventory directories fail because pharmacies stop updating stock once listed. Tawafar replaces passive trust with a **closed-loop economic & visibility incentive**:

```mermaid
flowchart LR
    A["Accurate Stock Updates<br/>& Fulfilled Pickups"] --> B["Higher Pharmacy<br/>Reliability Score (0–100)"]
    B --> C["Higher Smart Search<br/>Rank (30% Weight)"]
    C --> D["Top List & Map Visibility<br/>→ More Patient Visits"]
    D --> A
    E["Stale Stock (>24h/48h), Cancellations,<br/>or Crowd Out-of-Stock Reports"] -. "Penalizes Score &<br/>Triggers Review" .-> B
```

- **Rewarding Accuracy:** Pharmacies that keep inventory fresh (`<= 24h`), confirm reservations within 10 minutes, and fulfill pickups via verified 4-digit codes earn higher **Reliability** and **Freshness** scores—pushing them to the top of patient search results.
- **Self-Correcting Accountability:** Stale listings (`> 48h`) and disputed stock (`3+` contradicting patient `OutOfStock` reports within 12 hours) automatically drop to **`Unknown`** and lose reservation eligibility until the pharmacist verifies or recounts stock.
- **Email-Confirmed Identity Defense:** Requiring verified email confirmation (`EmailSettings:RequireConfirmedAccount`, defaulting to `true`) strengthens the Trust Incentive Loop by blocking automated disposable or fake accounts from flooding pharmacies with coordinated `OutOfStock` sabotage reports or bogus reservation holds.

### Platform Roles

| Role | Access Scope | Core Capabilities |
| --- | --- | --- |
| **Guest / Patient (`User`)** | Public Search (`/`), Patient Portal (`/Reservation/*`, `/Confirmation/*`), Custom Registration (`/Identity/Account/Register`) | **Guests:** Bilingual search (`NameEn`, `NameAr`, `GenericName`), category/district/GPS filtering, List & theme-aware Leaflet Map toggle, Smart Rank inspection (without ever seeing exact stock counts), and Light/Dark Mode toggle.<br>**Registered & Confirmed Users:** Self-register as Patient (`User`), reserve `1–3` units (max `2` active reservations), view 4-digit pickup codes in **My Reservations**, cancel holds, and submit crowdsourced stock confirmations. |
| **Pharmacy Owner (`PharmacyOwner`)** | Owner-Scoped Dashboard (`/Pharmacy/*`), Onboarding (`/Pharmacy/RegisterPharmacy`) | Self-registers as `PharmacyOwner` (after email confirmation) and submits pharmacy profile, license, location, and hours into `PendingReview` (`65.0%` baseline). Supports multi-branch management (`pharmacyId` switcher), 5-component Reliability Score breakdown, 1-click single/bulk stock confirmation, searchable catalog picker (`UpsertInventory`), inline stock updates, **OpenFDA-assisted Request New Medicine** (`IsActive = false` for Admin review), and Reservations Queue fulfillment via 4-digit code. |
| **Platform Admin (`Admin`)** | Governance Console (`/Admin/*`) *(cannot self-register)* | Monitors KPIs & **Needs Review** queue (`PendingReview`, verified pharmacies `< 60%` reliability, active incidents, items under review), verifies/rejects/suspends pharmacies with mandatory audit reasons, moderates crowdsourced incidents, adds catalog items (with optional OpenFDA autofill), **reviews & approves pharmacy-requested medicines** (`ReviewAndApproveMedicine`) and reclassifies regulatory status (`OTC`, `PrescriptionOnly`, `Controlled`), toggles catalog status non-destructively, and audits every mutation in `AuditLogs`. |

### Tech Stack & Clean Architecture

- **Framework:** ASP.NET Core MVC on **.NET 10.0** (`net10.0`)
- **ORM & Database:** Entity Framework Core (`10.0.13`) + **Microsoft SQL Server** with `EnableRetryOnFailure()` transient fault resilience
- **Security & Identity:** ASP.NET Core Identity (`ApplicationUser`, `IdentityRole`) with custom `Register`, `RegisterConfirmation`, `ConfirmEmail`, and `ResendEmailConfirmation` Razor Pages; strict server-side role allowlisting (`User` or `PharmacyOwner`, never `Admin`); `EmailSettings:RequireConfirmedAccount` (default `true`); controller/action `[Authorize]` / `[Authorize(Roles = ...)]`; service-layer ownership checks (`Forbid()` on cross-pharmacy access); and `[ValidateAntiForgeryToken]` on all state-changing `POST` endpoints
- **Frontend, Theme System & Mapping:** Razor Views, **Bootstrap 5.3**, **Bootstrap Icons**, semantic Light & Dark Mode CSS custom properties (`wwwroot/css/site.css`), zero-flash inline `<head>` theme script (`localStorage` + `prefers-color-scheme` fallback) with navbar Sun/Moon toggle (`wwwroot/js/site.js`), **OpenFDA autofill client** (`wwwroot/js/openfda-autofill.js`), and **Leaflet 1.9.4** (OpenStreetMap tiles in Light Mode, CARTO Dark All tiles with automatic OSM + CSS filter fallback in Dark Mode) with browser Geolocation API integration
- **External Drug Metadata Integration:** **OpenFDA Global Drug Database (`https://api.fda.gov/drug/ndc.json`)** queried server-side via `IHttpClientFactory` (`ExternalDrugLookupService.HttpClientName = "OpenFdaClient"`, 5-second timeout) strictly as a 1-click metadata autofill helper with graceful offline fallback
- **Email Confirmation (`IEmailSender`):** **`SmtpEmailSender`** + `EmailSettings` + `ConfirmationEmailHelper` delivering branded HTML confirmation emails via SMTP, with automatic console logging and one-click UI fallback when SMTP credentials are omitted
- **Clean Architecture Layers:**
  - **Thin Controllers (`Controllers/`):** Route handling, authentication context, model validation, and TempData feedback only—no inline business math.
  - **Scoped Business Services (`Services/`):** `IMedicineSearchService`, `IRankingService`, `IInventoryService`, `ITrustService`, `IReservationService`, `IPharmacyDashboardService`, `IAdminService`, `IAuditService`, `IExternalDrugLookupService`, `IEmailSender` (`SmtpEmailSender` with `EmailSettings` & `ConfirmationEmailHelper`), plus `EgyptTimeHelper` and `ExecutionStrategyHelper`.
  - **Dedicated `ViewModels/`:** EF Core domain entities (`Models/`) are never passed directly to Razor views; shared form patterns reside in `ValidationPatterns`.

---

## 2. Core Business Logic & Engineering Highlights

### Smart Ranking Formula (0–100)

Only inventory from `VerificationStatus == Verified` pharmacies and `Medicine.IsActive == true` catalog entries appears in public search (`MedicineSearchService`). Results are ordered by `TotalScore` descending, then `DistanceKm` ascending, then `PharmacyName` ascending:

$$\text{Search Rank Score} = (\text{DistanceScore} \times 0.35) + (\text{ReliabilityScore} \times 0.30) + (\text{FreshnessScore} \times 0.20) + (\text{StockStatusScore} \times 0.15)$$

| Component | Weight | Exact Scoring Rule (`RankingService`) |
| --- | :---: | --- |
| **DistanceScore** | **35%** | Calculated via the **Haversine formula** ($R = 6371\text{ km}$) from user GPS or selected preset area (`nasr-city` default) to pharmacy coordinates: `100` at `0 km`, decreasing linearly $(1 - \frac{d}{10}) \times 100$ down to `0` at `>= 10 km`. |
| **ReliabilityScore** | **30%** | **Cold-start rule:** New pharmacies with `< 10` valid interactions receive a **`65.0` neutral baseline** (`New Pharmacy` badge). Once `>= 10` valid interactions are reached, uses the pharmacy's computed Reliability Score (0–100, see formula below). |
| **FreshnessScore** | **20%** | Based on age since `max(LastUpdated, LastVerified)`: `< 1h` = `100`, `1–6h` (`<= 6h`) = `80`, `> 6–24h` (`<= 24h`) = `50`, `> 24h` = `10`. |
| **StockStatusScore** | **15%** | Based on effective status: `Available` = `100`, `LowStock` = `60`, `Unknown` = `10`, `OutOfStock` = `0`. |

**Pharmacy Reliability Score (0–100)** (`TrustService`):

$$\text{Reliability} = (\text{InventoryAccuracy} \times 0.40) + (\text{ReservationFulfillment} \times 0.25) + (\text{NonCancellation} \times 0.15) + (\text{UpdateActivity} \times 0.10) + (\text{CustomerRatings} \times 0.10)$$

- **Inventory Accuracy (40%):** Weighted percentage of `Available` confirmations across up to the 30 most recent confirmations in the last 14 days (weighted by user `CredibilityWeight`); defaults to `65.0` when `< 5` recent confirmations exist.
- **Reservation Fulfillment (25%):** $\frac{\text{Fulfilled}}{\text{Fulfilled} + \text{CancelledByPharmacy} + \text{Expired}} \times 100$ (user cancellations do not penalize pharmacies; defaults to `65.0` when 0 accountable reservations exist).
- **Non-Cancellation (15%):** $\frac{\text{AccountableTotal} - \text{CancelledByPharmacy}}{\text{AccountableTotal}} \times 100$ (defaults to `65.0` at 0 accountable reservations).
- **Update Activity (10%):** `100` if latest inventory update/verification was within `24h`, `50` within `72h`, else `0`.
- **Customer Ratings (10%):** Uses an `85.0` baseline (`CustomerRatingsBaseline`) in Release 1 MVP; full post-pickup rating capture is scheduled for Release 2.

---

### Derived Inventory & Quantity Privacy Rule

- **Strict Quantity Privacy:** Exact stock counts (`InventoryRecord.Quantity`) are strictly private to the owning pharmacy (`PharmacyController` / `PharmacyInventoryPageViewModel`) and are **never** exposed in `MedicineSearchResultItemViewModel`, search cards, or Leaflet map JSON payloads.
- **Public Status Derivation** (`InventoryService.DeriveStatus` & `RankingService.GetEffectiveState`):
  1. `IsUnderReview == true` → **`Unknown`** (`"Under inconsistency review"`)
  2. Age `> 48 hours` → **`Unknown`** (`"No recent update"`)
  3. `Quantity <= 0` → **`OutOfStock`** (Red; hidden by default unless `showOutOfStock=true`)
  4. `0 < Quantity <= LowStockThreshold` (default `5`) → **`LowStock`** (Orange)
  5. `Quantity > LowStockThreshold` → **`Available`** (Green)

---

### Freshness & Staleness Lifecycle

Freshness age is computed from `max(LastUpdated, LastVerified)`:

- **Fresh (`<= 24h`):** Normal visibility and full/high freshness score (`50` to `100`).
- **Stale (`> 24h` and `<= 48h`):** Surfaced in the Pharmacy Dashboard **Alerts & Stale Inventory Panel**; `FreshnessScore` drops to `10`.
- **Unknown (`> 48h`):** Automatically flips effective public status to **`Unknown` (`"No recent update"`)** and disables online reservations until refreshed.
- **One-Click Inventory Verification (`ConfirmInventory`):** Pharmacy owners can verify a single record or click **Confirm Entire Inventory** without modifying stock quantities. This sets `LastVerified = DateTime.UtcNow`, clears `IsUnderReview` / `UnknownReason`, re-derives availability status, and resolves active `Open` / `Escalated` inconsistency incidents.

---

### Crowdsourced Trust & Self-Healing Escalation

Authenticated users can submit availability feedback (`Available`, `OutOfStock`, or `Discrepancy`) via `ConfirmationController.Submit`:

- **Anti-Spam Rate Limit:** Enforced at **1 confirmation per user, per medicine, per pharmacy every 24 hours**.
- **12-Hour Contradiction Detection (`TrustService.EvaluateInconsistencyAsync`):** When a patient reports `OutOfStock` against an inventory item currently showing `Available`, `LowStock`, or `IsUnderReview`, the system counts **distinct reporting users** within the last **12 hours** (or since the most recent `ResolvedAt` timestamp):
  - **2 distinct `OutOfStock` reports in 12h** → Creates/updates a **Level 1 `Open` Incident** (alerts pharmacy & admin while keeping the listing active).
  - **3+ distinct `OutOfStock` reports in 12h** → Escalates to a **Level 2 `Escalated` Incident**, flips `InventoryRecord.IsUnderReview = true` and `Status = Unknown` (`"Under inconsistency review"`), blocks reservations, and logs `InconsistencyEscalated` to `AuditLogs`.
- **Self-Healing Recovery:** A pharmacy owner confirming or updating the item immediately clears `IsUnderReview` and marks open/escalated incidents `Resolved`. Admins can also moderate incidents (`Resolved` or `Dismissed`, where `Dismissed` clears `IsUnderReview` and restores derived status).

---

### Reservation & 4-Digit Pickup Code Handover Flow

```mermaid
stateDiagram-v2
    [*] --> PendingConfirmation : "User reserves 1–3 units\n(Atomic stock deduction, 10-min window)"
    PendingConfirmation --> Confirmed : "Pharmacy confirms within 10m\n(Random 4-digit PickupCode, 2-hr hold)"
    Confirmed --> Fulfilled : "Counter handover verifies\n4-digit PickupCode"
    PendingConfirmation --> CancelledByUser : "User cancels (stock restored)"
    Confirmed --> CancelledByUser : "User cancels (stock restored)"
    PendingConfirmation --> CancelledByPharmacy : "Pharmacy cancels + reason (stock restored)"
    Confirmed --> CancelledByPharmacy : "Pharmacy cancels + reason (stock restored)"
    PendingConfirmation --> Expired : "10-min window elapsed\n(Lazy expiry restores stock)"
    Confirmed --> Expired : "2-hr hold elapsed\n(Lazy expiry restores stock)"
```

- **Eligibility & Regulatory Controls (`ReservationService.CreateReservationAsync`):**
  - Only **Verified** pharmacies with **Active** medicines in **`Available`** or **`LowStock`** status can be reserved.
  - **Controlled Medicine Protection:** `PrescriptionType.Controlled` medicines (e.g., *Tramadol*, *Lyrica*) are blocked from online reservation both in UI tooltips and server-side. `PrescriptionOnly` medicines display a pharmacist verification notice.
  - **Egypt Local Time (`Africa/Cairo` / `Egypt Standard Time`) Hours Enforcement:** `EgyptTimeHelper.IsOpenNow` validates operating hours (supporting standard, overnight, and **24/7** pharmacies where `OpeningTime == ClosingTime` or `00:00`–`>= 23:59`). Closed pharmacies cannot accept reservations.
  - **Quantity & Account Caps:** **1–3 units** per reservation; maximum **2 active reservations** (`PendingConfirmation` or `Confirmed`) per user.
- **Anti-Gaming 4-Digit Handover:** Confirming generates a cryptographic 4-digit code (`RandomNumberGenerator.GetInt32(1000, 10000)`) and grants a **2-hour pickup hold**. At the counter, the pharmacist must enter the exact 4-digit code to mark the reservation `Fulfilled`—preventing pharmacies from inflating fulfillment scores without an actual patient handover.
  - *Release 1 MVP Demo Note:* In the current MVP, the generated 4-digit code is surfaced on the patient's **My Reservations** page and also shown in the pharmacist's confirmation banner (`TempData["Success"]`) for smooth single-browser demo walkthroughs. Release 2 restricts pickup code delivery exclusively to the patient's SMS/screen.
- **Lazy Automatic Expiry (`ExpireOverdueReservationsAsync`):** Executed automatically on reservation creation and when opening `/Reservation/MyReservations`, `/Pharmacy/Index`, or `/Pharmacy/Reservations`. Overdue `PendingConfirmation` (`> 10 min`) and `Confirmed` (`> 2 hr`) records transition to `Expired`, reserved units atomically return to `InventoryRecords.Quantity`, `ReservationExpired` is logged to `AuditLogs` as `"System"`, and pharmacy scores recalculate.

---

### Custom Registration, Pharmacy Onboarding & Email Confirmation

- **Custom Role-Aware Registration (`/Identity/Account/Register`):**
  - Overrides the default Identity scaffold (`Areas/Identity/Pages/Account/Register.cshtml` & `.cshtml.cs`) to collect **First Name** (`2–70` chars), **Last Name** (`2–70` chars), **Phone Number** (validated against `ValidationPatterns.PhoneRegex` for Egyptian mobile/landline and international formats), **Email**, **Password**, and **Account Type** selection cards.
  - **Strict Server-Side Allowlist:** Only `Patient / Customer` (`DbSeeder.Roles.User`, default) or `Pharmacy Owner` (`DbSeeder.Roles.PharmacyOwner`) are accepted—**`Admin` accounts can never self-register**.
- **Pharmacy Owner Onboarding Flow (`PharmacyController.RegisterPharmacy` / `PharmacyDashboardService.RegisterPharmacyAsync`):**
  - When a newly registered `PharmacyOwner` visits `/Pharmacy` with no owned pharmacies (`PharmacyScopeStatus.NoPharmacyOwned`), `PharmacyController.Index` displays `_RegisterPharmacyForm.cshtml` (pre-populating the owner's phone number and offering an Egyptian city datalist plus a **Set 24/7 Hours** `00:00–23:59` helper).
  - Submitting validates unique license numbers (case-insensitively), resolves Egyptian governorate/district coordinates (`ResolveEgyptLocation`), creates the `Pharmacy` in **`VerificationStatus.PendingReview`** with a **`65.0%` neutral reliability/accuracy baseline** (`ValidInteractionCount = 0`), logs `PharmacySubmitted` to `AuditLogs`, and queues it for Admin approval. While `PendingReview`, the pharmacy is hidden from public search, though the owner can pre-populate inventory.
- **SMTP Email Confirmation & Smart Fallback (`SmtpEmailSender`, `EmailSettings`, `ConfirmationEmailHelper`):**
  - `Program.cs` binds the `EmailSettings` configuration section and reads `EmailSettings:RequireConfirmedAccount` (defaulting to `true`).
  - `ConfirmationEmailHelper` issues Base64Url-encoded confirmation tokens pointing to `/Identity/Account/ConfirmEmail` (preserving safe local `returnUrl`, defaulting to `~/Pharmacy` for `PharmacyOwner` and `~/` for `User`) and builds responsive HTML email bodies wrapped by `SmtpEmailSender.WrapWithTawafarTemplate` (`Tawafar • توافر` branded header, CTA button, and copyable URL).
  - **`/Identity/Account/ConfirmEmail`** and **`/Identity/Account/ResendEmailConfirmation`** complete verification and allow requesting fresh tokens without leaking whether an email is registered.
  - **Zero-Config Fallback:** When `EmailSettings:SmtpHost` or `EmailSettings:Username` is omitted (`!EmailSettings.IsSmtpConfigured`), `SmtpEmailSender` safely logs the confirmation link to the application console without crashing, and both `RegisterConfirmation` and `ResendEmailConfirmation` display a **Development / Demo Mode Notice** with a one-click **Confirm Email Account** button. All seeded demo accounts in `DbSeeder` have `EmailConfirmed = true`.
  - **Trust Loop Synergy:** Enforcing confirmed emails deters scripted or throwaway account creation aimed at submitting fake `OutOfStock` reports or holding reservation stock.

---

### Pharmacy Inventory Management, OpenFDA Autofill & Regulatory Gate

- **Upgraded Pharmacy Inventory Tools (`/Pharmacy/Inventory`):**
  - **Searchable Catalog Picker (`UpsertInventoryAsync`):** Owners filter unstocked active catalog medicines in real time by English, Arabic, generic name, or category, inspect a live preview card, and save initial `Quantity` (`0–100,000`) and `LowStockThreshold` (`0–10,000`). Server-side `InventoryService.UpsertInventoryAsync` prevents adding new inventory for inactive (`!IsActive`) medicines.
  - **Inline Stock Editing & 1-Click Verification:** Inline `Quantity` and `LowStockThreshold` updates immediately re-derive status, resolve open/escalated incidents, log `InventoryCreated`/`InventoryUpdated`, and recalculate reliability scores. `ConfirmInventory` lets owners verify single rows or the entire inventory without changing counts.
- **`ExternalDrugLookupService` (OpenFDA 1-Click Autofill Helper):**
  - Uses `IHttpClientFactory` (`"OpenFdaClient"`, base address `https://api.fda.gov/`, **5-second timeout**) to query `drug/ndc.json` by English brand or generic name tokens (minimum `2` characters).
  - Parses, scores, and deduplicates up to `8` `ExternalDrugMatch` candidates containing `BrandName`, `GenericName`, `Strength`, `DosageForm`, `PackageSizeHint`, `CategoryHint` / `SuggestedCategory` (mapped from FDA pharmacologic classes and active ingredients to Tawafar's 5 Egyptian categories), `SuggestedRegulatoryClass`, and `DeaSchedule`.
  - **Graceful Offline Fallback & Strict Boundary:** Handles timeouts (`OperationCanceledException`), offline/DNS errors (`HttpRequestException`), HTTP `404` / `429` rate limits, and JSON errors cleanly so staff can always enter details manually. OpenFDA is **strictly a 1-click autofill helper** in `_OpenFdaAutofillPanel.cshtml` (`wwwroot/js/openfda-autofill.js`)—never a live runtime dependency for patient search.
- **"Request New Medicine → Admin Regulatory Review" Workflow:**

```mermaid
flowchart LR
    A["Pharmacy Owner<br/>Requests Missing Drug<br/>(Optional OpenFDA Autofill)"] --> B["Saved Safely:<br/>IsActive = false<br/>PrescriptionType = PrescriptionOnly"]
    B --> C["Logged to AuditLogs<br/>(MedicineRequested + SuggestedClass)"]
    C --> D["Admin Panel (/Admin/Medicines)<br/>Pending Review Queue"]
    D --> E["Admin Verifies Arabic Name,<br/>Category & Regulatory Class<br/>(OTC / PrescriptionOnly / Controlled)"]
    E --> F["MedicineApproved (IsActive = true)<br/>Controlled Drugs Stay Reservation-Locked"]
```

  1. **Pharmacy Request (`POST /Pharmacy/RequestMedicine`):** Owners submit missing drugs with optional `NameAr` (defaults to `NameEn`), optional `PackageSize` (defaults to `"Standard Pack"`), and a `SuggestedPrescriptionType` hint. `InventoryService.RequestMedicineAsync` checks for catalog duplicates and **always persists the new `Medicine` with `IsActive = false` and `PrescriptionType = PrescriptionType.PrescriptionOnly`**—pharmacies cannot self-publish or downgrade controlled items—logging `MedicineRequested` (including the suggested class) to `AuditLogs`.
  2. **Admin Regulatory Verification (`POST /Admin/ReviewAndApproveMedicine` & `POST /Admin/UpdateMedicineRegulatoryClass`):** Inactive/requested medicines surface highlighted at the top of `/Admin/Medicines` with a pending count badge and requester summary. Admins confirm or enter the Arabic name (`NameAr`), confirm category, and explicitly assign **`OTC`**, **`PrescriptionOnly`**, or **`Controlled`** before activating (`MedicineApproved`), or reclassify any catalog entry later (`MedicineRegulatoryClassUpdated`)—guaranteeing controlled substances (e.g., *Tramadol*, *Pregabalin*) remain blocked from online reservations.

---

### UI/UX Design System & Zero-Flash Light/Dark Mode

- **Bootstrap 5.3 CSS Custom Property System (`wwwroot/css/site.css`):** Defines paired `[data-bs-theme="light"]` (`:root`) and `[data-bs-theme="dark"]` design tokens (`--tawafar-canvas`, `--tawafar-surface-card`, `--tawafar-surface-elevated`, `--tawafar-teal`, `--tawafar-hero-bg`, `--tawafar-rank-*`, `--tawafar-pickup-bg`, `--tawafar-role-*`) bridged directly to Bootstrap `--bs-*` variables across cards, modals, tables, forms, callouts, and role selection cards.
- **Zero-Flash Theme Initialization & Toggle (`Views/Shared/_Layout.cshtml`, `wwwroot/js/site.js`):** An inline `<script>` inside `<head>` reads `localStorage.getItem('tawafar-theme')` (falling back to `prefers-color-scheme: dark`) and sets `data-bs-theme` on `<html>` before the browser paints, preventing light-to-dark flicker. Theme CSS transitions (`html.tawafar-theme-transitioning`) activate only on explicit Sun/Moon navbar clicks (`#tawafarThemeToggle`), which also update ARIA state, tooltips, and emit `tawafar:themechange`.
- **Dark-Mode-Aware Leaflet Map (`Views/Home/Index.cshtml`):** Listens to `tawafar:themechange` and switches tile layers dynamically—**OpenStreetMap** in Light Mode and **CARTO Dark All** (`dark_all`) in Dark Mode—with automatic fallback to OSM tiles plus `.tawafar-map-tile-fallback` CSS filtering if dark tiles fail to load, alongside themed popups, zoom controls, attribution bar, and marker borders.

---

### Concurrency, Resilience & Governance

- **Atomic Stock Updates:** Stock deduction (`CreateReservationAsync`), cancellation restoration (`CancelReservationAsync`), and overdue expiry (`ExpireOverdueReservationsAsync`) use EF Core **`ExecuteUpdateAsync`** with SQL-level guards (`!i.IsUnderReview && i.Quantity >= quantity`, active status checks) inside explicit database transactions to prevent double-selling and race conditions.
- **Transient Fault Retries:** SQL Server is configured with `EnableRetryOnFailure()`. Multi-step transactional writes run through `ExecutionStrategyHelper.ExecuteRetryableAsync`, which clears `DbContext.ChangeTracker` before any retry attempt so stale uncommitted entities are never reused.
- **Strict Owner-Scoped Authorization:** `PharmacyController` verifies ownership of `pharmacyId`, `inventoryRecordId`, and `reservationId` via `IPharmacyDashboardService`, returning **`Forbid()`** (`403`) on any cross-pharmacy access attempt and **`NotFound()`** (`404`) when an entity does not exist.
- **Immutable Audit Trail (`AuditLogs`):** Every pharmacy onboarding submission (`PharmacySubmitted`), inventory mutation, bulk confirmation, level-2 escalation, reservation lifecycle event, pharmacy status transition, incident moderation, and medicine request/approval/reclassification/toggle (`MedicineRequested`, `MedicineApproved`, `MedicineRegulatoryClassUpdated`, `MedicineActivated`, `MedicineDeactivated`) writes an append-only row to `AuditLogs` with UTC timestamp, actor ID/email, action, target entity/ID, and contextual details.

---

## 3. Complete Endpoints & Routes Reference

All state-changing `POST` routes enforce `[ValidateAntiForgeryToken]`. Standard MVC routing maps `{controller=Home}/{action=Index}/{id?}` alongside ASP.NET Identity Razor Pages (`MapRazorPages()`).

### Public Search & General (`HomeController`)

| HTTP Method | Route / Endpoint | Access / Role | Purpose / Key Parameters |
| :---: | --- | --- | --- |
| `GET` | `/` or `/Home/Index` | Anonymous | Bilingual medicine search & Smart Rank List/Leaflet Map view. Query params: `query`, `categoryId`, `showOutOfStock` (default `false`), `area` (default `nasr-city`, or `custom`), `userLatitude`, `userLongitude`. |
| `GET` | `/Home/Privacy` | Anonymous | Displays the platform privacy notice page. |
| `GET` | `/Home/Error` | Anonymous | Uncached error view (`RequestId`). |

### Patient Reservations (`ReservationController` — `[Authorize]`)

| HTTP Method | Route / Endpoint | Access / Role | Purpose / Key Parameters |
| :---: | --- | --- | --- |
| `GET` | `/Reservation/MyReservations` | Authenticated | Lists the signed-in user's reservations (newest first), 4-digit pickup codes for `Confirmed` holds, active counter (`x / 2`), and Egypt local timestamps. Lazily expires overdue holds first. |
| `POST` | `/Reservation/Create` | Authenticated | Creates a `PendingConfirmation` reservation (10-min window) and atomically deducts stock. Params: `PharmacyId`, `MedicineId`, `Quantity` (`1–3`), `ReturnUrl`. |
| `POST` | `/Reservation/Cancel` | Authenticated (Reservation Owner) | Cancels the caller's active reservation (`CancelledByUser`) and atomically restores stock. Params: `id`, `reason` (optional). |

### Crowdsourced Confirmations (`ConfirmationController` — `[Authorize]`)

| HTTP Method | Route / Endpoint | Access / Role | Purpose / Key Parameters |
| :---: | --- | --- | --- |
| `POST` | `/Confirmation/Submit` | Authenticated | Submits `Available`, `OutOfStock`, or `Discrepancy` confirmation (24h cooldown per user/pharmacy/medicine), evaluates 12h escalation (Level 1 / Level 2), and recalculates pharmacy reliability. Params: `PharmacyId`, `MedicineId`, `Result`, `ReturnUrl`. |

### Pharmacy Owner Portal (`PharmacyController` — `[Authorize]`)

All owner actions verify pharmacy/record/reservation ownership (`Forbid()` on mismatch).

| HTTP Method | Route / Endpoint | Access / Role | Purpose / Key Parameters |
| :---: | --- | --- | --- |
| `GET` | `/Pharmacy` or `/Pharmacy/Index` | `PharmacyOwner` | Overview dashboard (Reliability Score 5-part breakdown, KPIs, Alerts & Stale Inventory panel, branch selector) or `_RegisterPharmacyForm` onboarding view when the owner has no pharmacy yet. Optional query param: `pharmacyId`. Lazily expires overdue reservations. |
| `POST` | `/Pharmacy/RegisterPharmacy` | `PharmacyOwner` | Submits a new pharmacy profile into `PendingReview` with a `65.0%` baseline and logs `PharmacySubmitted`. Params: `Name`, `LicenseNumber`, `City`, `Address`, `Phone`, `OpeningTime`, `ClosingTime`. |
| `GET` | `/Pharmacy/Inventory` | `PharmacyOwner` | Lists stocked medicines (including private `Quantity` & `LowStockThreshold`), searchable unstocked catalog picker, freshness/review status, and Request New Medicine modal for `pharmacyId`. Redirects to `/Pharmacy/Index` if no pharmacy is owned. |
| `GET` | `/Pharmacy/Reservations` | `PharmacyOwner` | Reservations queue (`PendingConfirmation` & `Confirmed` first) for `pharmacyId`. Lazily expires overdue reservations. Redirects to `/Pharmacy/Index` if no pharmacy is owned. |
| `POST` | `/Pharmacy/ConfirmInventory` | `PharmacyOwner` | One-click confirmation of one item (`inventoryRecordId`) or entire pharmacy inventory (`inventoryRecordId` omitted) without changing stock counts; clears `IsUnderReview` & resolves open incidents. Params: `pharmacyId`, `inventoryRecordId`, `returnAction` (`Index` or `Inventory`). |
| `POST` | `/Pharmacy/UpsertInventory` | `PharmacyOwner` | Adds an active catalog medicine or updates `Quantity` (`0–100,000`) & `LowStockThreshold` (`0–10,000`), blocks new stock for inactive medicines, resolves open incidents, and recalculates reliability. Params: `PharmacyId`, `MedicineId`, `Quantity`, `LowStockThreshold`. |
| `POST` | `/Pharmacy/ConfirmReservation` | `PharmacyOwner` | Confirms a `PendingConfirmation` reservation within 10 min, generates a random 4-digit `PickupCode`, and sets a 2-hour hold. Params: `reservationId`, `pharmacyId`. |
| `POST` | `/Pharmacy/FulfillReservation` | `PharmacyOwner` | Verifies the 4-digit `PickupCode` (`^\d{4}$`), marks reservation `Fulfilled`, writes audit log, and recalculates reliability. Params: `ReservationId`, `PharmacyId`, `PickupCode`. |
| `POST` | `/Pharmacy/CancelReservation` | `PharmacyOwner` | Cancels an active reservation (`CancelledByPharmacy`), atomically restores stock, and recalculates reliability. Params: `ReservationId`, `PharmacyId`, `CancelReason` (required, `3–300` chars). |
| `GET` | `/Pharmacy/LookupExternalDrug` | `Admin`, `PharmacyOwner` | Server-side JSON lookup querying OpenFDA (`api.fda.gov/drug/ndc.json`, 5s timeout) for 1-click metadata autofill. Query param: `query` (min `2` chars). Returns `{ succeeded, message, matches }`. |
| `POST` | `/Pharmacy/RequestMedicine` | `PharmacyOwner` | Submits a missing medicine for Admin regulatory review (`IsActive = false`, forced safe default `PrescriptionOnly`, logged as `MedicineRequested`). Params: `PharmacyId`, `NameEn`, `NameAr` (optional), `GenericName`, `Strength`, `DosageForm`, `PackageSize` (optional), `CategoryId`, `SuggestedPrescriptionType`. |

### Platform Admin Governance (`AdminController` — `[Authorize(Roles = "Admin")]`)

| HTTP Method | Route / Endpoint | Access / Role | Purpose / Key Parameters |
| :---: | --- | --- | --- |
| `GET` | `/Admin` or `/Admin/Index` | `Admin` | Admin KPI summary (including pending medicines badge) and **Needs Review** pharmacy queue (`PendingReview`, verified reliability `< 60%`, active incidents, or items under review). |
| `GET` | `/Admin/Pharmacies` | `Admin` | Lists all pharmacies with status counters and optional `status` filter (`PendingReview`, `Verified`, `Rejected`, `Suspended`). |
| `POST` | `/Admin/UpdatePharmacyStatus` | `Admin` | Approves, rejects, suspends, or reactivates a pharmacy with mandatory audit log reason. Params: `PharmacyId`, `TargetStatus`, `Reason` (`3–500` chars), `ReturnFilter`. |
| `GET` | `/Admin/Incidents` | `Admin` | Lists crowdsourced inconsistency incidents ordered by severity & recency; optional `state` filter (`Open`, `Escalated`, `Resolved`, `Dismissed`). |
| `POST` | `/Admin/ResolveIncident` | `Admin` | Marks an `Open`/`Escalated` incident `Resolved` or `Dismissed` (dismissing also clears `InventoryRecord.IsUnderReview`). Params: `IncidentId`, `TargetState`, `Reason` (`3–500` chars), `ReturnFilter`. |
| `GET` | `/Admin/Medicines` | `Admin` | Global catalog list highlighting pending/inactive & pharmacy-requested items first, with stocked pharmacy & reservation counts. Query params: `searchTerm`, `activeFilter` (`true` / `false`). |
| `POST` | `/Admin/AddMedicine` | `Admin` | Adds a new active catalog medicine (supports OpenFDA autofill). Params: `NameEn`, `NameAr`, `GenericName`, `Strength`, `DosageForm`, `PackageSize`, `CategoryId`, `PrescriptionType`. |
| `POST` | `/Admin/ReviewAndApproveMedicine` | `Admin` | Verifies Arabic name, category, and Egyptian regulatory classification (`OTC`, `PrescriptionOnly`, `Controlled`) and activates (`IsActive = true`) a pending/requested medicine; logs `MedicineApproved`. Params: `MedicineId`, `NameAr`, `CategoryId`, `PrescriptionType`, `ReviewNote` (optional), `SearchTerm`, `ActiveFilter`. |
| `POST` | `/Admin/UpdateMedicineRegulatoryClass` | `Admin` | Reclassifies a medicine's `PrescriptionType` (`OTC`, `PrescriptionOnly`, `Controlled`) and logs `MedicineRegulatoryClassUpdated`. Params: `MedicineId`, `PrescriptionType`, `Reason` (optional), `SearchTerm`, `ActiveFilter`. |
| `POST` | `/Admin/ToggleMedicineStatus` | `Admin` | Non-destructive soft toggle of `Medicine.IsActive` (preserves historical inventory & reservations). Params: `medicineId`, `searchTerm`, `activeFilter`. |
| `GET` | `/Admin/AuditLogs` | `Admin` | Paginated immutable `AuditLogs` viewer (newest first). Query params: `page` (default `1`), `pageSize` (default `25`, clamped `10–100`). |

### Development Demo Utility (`DemoController`)

> **Environment Gate:** `DemoController` is **strictly gated to the `Development` environment** (`!_environment.IsDevelopment()` returns **`404 Not Found`**). The navbar **Demo Switch** dropdown and Login page **Demo Accounts (Quick Fill)** card also render only in `Development`.

| HTTP Method | Route / Endpoint | Access / Role | Purpose / Key Parameters |
| :---: | --- | --- | --- |
| `POST` | `/Demo/QuickLogin` | `[AllowAnonymous]` (`Development` only) | One-click demo account switch (`User`, `PharmacyOwner`, or `Admin`). Params: `role`, `returnUrl` (local & role-safe validated). |

### ASP.NET Core Identity Authentication (`Areas/Identity` / `MapRazorPages()`)

| HTTP Method | Route / Endpoint | Access / Role | Purpose / Key Parameters |
| :---: | --- | --- | --- |
| `GET` / `POST` | `/Identity/Account/Login` | Anonymous | Sign in with email/password (enforces `EmailSettings:RequireConfirmedAccount`, default `true`; displays Development-only Quick Fill demo panel). |
| `GET` / `POST` | `/Identity/Account/Register` | Anonymous | Custom registration collecting `FirstName`, `LastName`, `PhoneNumber`, `Email`, `Password`, `ConfirmPassword`, and `AccountType` (allowlisted to `User` or `PharmacyOwner`; Admins cannot self-register). Query/route param: `returnUrl`. |
| `GET` | `/Identity/Account/RegisterConfirmation` | Anonymous | Post-registration confirmation page (`email`, `returnUrl`). Prompts inbox check when SMTP is configured, or displays a one-click `Confirm Email Account` fallback link when SMTP is unconfigured. |
| `GET` | `/Identity/Account/ConfirmEmail` | Anonymous | Validates Base64Url confirmation token (`userId`, `code`, `returnUrl`) and marks the user's email confirmed via `UserManager.ConfirmEmailAsync`. |
| `GET` / `POST` | `/Identity/Account/ResendEmailConfirmation` | Anonymous | Issues a fresh confirmation link for unconfirmed accounts (`Input.Email`), displaying the one-click fallback card if SMTP is unconfigured. Query param: `email`. |
| `POST` | `/Identity/Account/Logout` | Authenticated | Signs out the current user. |
| `GET` / `POST` | `/Identity/Account/Manage` | Authenticated | Manage account profile, email, and password. |

---

## 4. Demo Accounts & Live Walkthrough Guide

Full demo details are also maintained in [DEMO_ACCOUNTS.md](DEMO_ACCOUNTS.md). All accounts and scenarios below are automatically and idempotently seeded on startup by `DbSeeder` (with `EmailConfirmed = true` pre-set so seeded accounts can sign in immediately without email confirmation).

### Seeded Accounts

| Role | Email | Password | Seeded Purpose |
| --- | --- | --- | --- |
| **Admin** | `admin@tawafar.eg` | `Admin@123` | Platform governance, verifying `Qalyub Al-Amal Pharmacy` (`PendingReview`), incident & audit log review. |
| **PharmacyOwner** | `pharmacy@tawafar.eg` | `Pharmacy@123` | Owns all 6 seeded pharmacies across Cairo & Qalyubia (`Dr. Ahmed El-Masry`). |
| **User (Primary)** | `user@tawafar.eg` | `User@123` | Primary patient demo account (`Sara Hassan`) for searching, reserving, and triggering the 3rd `OutOfStock` report. |
| **User (Demo 2)** | `demo.user2@tawafar.eg` | `User@123` | Historical interaction & pre-seeded `2/3` `OutOfStock` trigger (`Karim Nabil`). |
| **User (Demo 3)** | `demo.user3@tawafar.eg` | `User@123` | Historical interaction & pre-seeded `2/3` `OutOfStock` trigger (`Mona Adel`). |

> **One-Click Demo Switching (`Development` mode):** Use the **Demo Switch** dropdown in the top navbar or the **Demo Accounts (Quick Fill)** panel on `/Identity/Account/Login`.

### Seeded Pharmacies & Pre-Seeded Scenarios

- **24/7 Demo Pharmacies (`00:00–23:59` Egypt time):**
  - **El-Masry Care Pharmacy** (`EGY-CAI-1001`, Nasr City) and **Maadi Nile Pharmacy** (`EGY-CAI-1002`, Maadi) stay open **24/7** (`EnsureDemo24x7PharmaciesAsync`) so reservations work during any presentation hour.
- **Operating-Hours & Lifecycle Showcase Branches:**
  - **Heliopolis Central Pharmacy** (`EGY-CAI-1003`, `08:30–23:30`): Demonstrates time-based `Open Now` / `Closed` gating, `Stale` (> 24h) `Telfast`, and `Unknown` (> 48h) `Concor`.
  - **Shubra El-Kheima Al-Shifa Pharmacy** (`EGY-QLY-2001`, `09:00–23:00`): Seeded with 6 interactions (`< 10`), showcasing the **`New Pharmacy` (65% neutral cold-start)** badge.
  - **Banha University Pharmacy** (`EGY-QLY-2002`, `09:00–22:30`): Seeded with `< 60%` reliability, automatically surfaced in the Admin **Needs Review** queue.
  - **Qalyub Al-Amal Pharmacy** (`EGY-QLY-2003`, `PendingReview`): Hidden from public search until approved by Admin.
- **Pre-Seeded 2/3 Inconsistency Trigger:**
  - **Target:** **`Augmentin`** (`1 g`, `14 Tablets`, `Amoxicillin / Clavulanic Acid`) at **El-Masry Care Pharmacy** (`EGY-CAI-1001`, Nasr City).
  - **Initial State:** Listed as `Available` with a Level 1 `Open` incident from 2 recent `OutOfStock` reports (`demo.user2@tawafar.eg` and `demo.user3@tawafar.eg`; timestamps auto-refreshed on startup if older than 4 hours while not under review).

### Suggested 5-Minute Live Presentation Walkthrough

1. **Bilingual Search, Map & Regulatory Block (Guest / `user@tawafar.eg`):**
   - Search `بانادول` or `Panadol`, switch between **List View** and **Map View** (Leaflet), and hover the **Smart Rank** pill to inspect the `35 / 30 / 20 / 15` score breakdown.
   - Search `Tramadol` or `Lyrica` to show **Controlled** medicines are visibly locked from online reservation.
2. **Trigger Live Crowdsourced Escalation (`user@tawafar.eg`):**
   - Search **`Augmentin`** → locate **El-Masry Care Pharmacy** → click **Report / Confirm Stock** → submit **Out of Stock**.
   - As the **3rd distinct report in 12 hours**, the incident escalates to **Level 2** and flips the listing live to **`Unknown` (`Under inconsistency review`)**, disabling reservations.
3. **Reservation & 4-Digit Pickup Handover (`user@tawafar.eg` ↔ `pharmacy@tawafar.eg`):**
   - Reserve **1 unit** of `Panadol Extra` at **El-Masry Care Pharmacy** (`PendingConfirmation`, 10-min hold, atomic stock deduction).
   - Switch to **Demo Pharmacy Owner** (`/Pharmacy/Reservations`) → click **Confirm** to generate a random 4-digit pickup code (2-hr hold).
   - Switch to **Demo User** (`/Reservation/MyReservations`) to view the 4-digit code → switch back to **Demo Pharmacy Owner** and enter that code to **Fulfill** the handover.
   - Open `/Pharmacy` overview → see the Level 2 Escalated alert on `Augmentin` → click **Confirm Now** (or **Confirm Entire Inventory**) to self-heal the record back to `Available`.
4. **Admin Governance & Audit Trail (`admin@tawafar.eg`):**
   - Open `/Admin` → review **Needs Review** pharmacies (`Qalyub Al-Amal Pharmacy` and `Banha University Pharmacy`).
   - Open `/Admin/Pharmacies`, approve `Qalyub Al-Amal Pharmacy` with a reason note, then check `/Admin/AuditLogs` to verify the immutable trail of every stock, escalation, reservation, and governance action.

---

## 5. Running the Project on Another PC (Cross-Platform Setup)

### Prerequisites

- **.NET 10.0 SDK** (`TargetFramework: net10.0` in `Tawafar v1.csproj`)
- **SQL Server:**
  - **Windows:** SQL Server Express **LocalDB** (installed with Visual Studio or SQL Server Express LocalDB)
  - **Linux / macOS (or custom instance):** **Docker** or **Podman** to run a SQL Server 2022 container
- **IDE (optional):** Visual Studio (with .NET 10 support), JetBrains Rider, or VS Code (C# Dev Kit)
- **EF Core CLI (optional, for manual commands):** `dotnet tool install --global dotnet-ef`

---

### Option A — Windows (LocalDB)

`appsettings.json` is pre-configured for Windows SQL Server LocalDB:
`"Server=(localdb)\\mssqllocaldb;Database=TawafarDb;Trusted_Connection=True;MultipleActiveResultSets=true"`

1. **Clone the repository:**
   ```bash
   git clone https://github.com/lostdeveloper65/Tawafar---Medicine-Avalability-system.git
   cd Tawafar---Medicine-Avalability-system
   ```
2. **Ensure LocalDB is running** (optional check in PowerShell/CMD):
   ```powershell
   sqllocaldb start mssqllocaldb
   ```
3. **Run the project:**
   - **IDE:** Open `Tawafar v1.slnx` in Visual Studio or JetBrains Rider and run the `http` or `https` launch profile.
   - **CLI:** Optionally apply migrations explicitly and start the app:
     ```bash
     dotnet ef database update
     dotnet run
     ```
4. Open `http://localhost:5216` (or `https://localhost:7205` when using the `https` profile).

---

### Option B — Linux / macOS / Custom SQL Server

1. **Clone the repository:**
   ```bash
   git clone https://github.com/lostdeveloper65/Tawafar---Medicine-Avalability-system.git
   cd Tawafar---Medicine-Avalability-system
   ```
2. **Start a SQL Server 2022 container** (using Docker or Podman):
   ```bash
   docker run -d --name tawafar-sql \
     -e "ACCEPT_EULA=Y" \
     -e "MSSQL_SA_PASSWORD=YourStrong@Password" \
     -p 1433:1433 \
     mcr.microsoft.com/mssql/server:2022-latest
   ```
   *(Replace `docker` with `podman` if using Podman, and use a strong SQL Server password meeting SQL Server complexity rules.)*
3. **Configure your SQL Server connection string via .NET User Secrets** (recommended so credentials never touch Git; `UserSecretsId` is already configured in `Tawafar v1.csproj`):
   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=TawafarDb;User Id=sa;Password=YourStrong@Password;TrustServerCertificate=True;"
   ```
4. **Apply EF Core migrations (optional) and run:**
   ```bash
   dotnet ef database update
   dotnet run
   ```
5. Open **`http://localhost:5216`** in your browser (`https://localhost:7205` with `dotnet run --launch-profile https`).

---

### Optional: Email Confirmation (SMTP) Setup

Local development and testing work **out of the box without configuring SMTP**:

- By default in `appsettings.json`, `EmailSettings:SmtpHost` and `EmailSettings:Username` are empty while `EmailSettings:RequireConfirmedAccount` is `true`.
- When SMTP is unconfigured (`!EmailSettings.IsSmtpConfigured`), `SmtpEmailSender` safely logs the confirmation link to the console without throwing, and `RegisterConfirmation` / `ResendEmailConfirmation` display a one-click **Confirm Email Account** fallback button. All seeded demo accounts are also pre-confirmed (`EmailConfirmed = true`).

To test real SMTP email delivery locally using `.NET User Secrets` (never commit SMTP passwords to Git):

```bash
dotnet user-secrets set "EmailSettings:SmtpHost" "<your-smtp-host>"
dotnet user-secrets set "EmailSettings:SmtpPort" "587"
dotnet user-secrets set "EmailSettings:EnableSsl" "true"
dotnet user-secrets set "EmailSettings:Username" "<your-smtp-username>"
dotnet user-secrets set "EmailSettings:Password" "<your-smtp-password-or-app-key>"
dotnet user-secrets set "EmailSettings:FromEmail" "<your-sender-email>"
dotnet user-secrets set "EmailSettings:FromName" "Tawafar"
```

---

### Automatic Migration & Seeding Note

In `Program.cs` (when `!EF.IsDesignTime`), the application automatically executes:

```csharp
await db.Database.MigrateAsync();
await DbSeeder.SeedAsync(scope.ServiceProvider);
```

- **No manual SQL scripts are required.** Database creation, EF Core schema migrations, roles, demo accounts, 5 Egyptian categories, 15 medicines, 6 pharmacies, initial inventory, historical trust data, and the 2/3 demo escalation trigger are all provisioned idempotently on first startup and safely verified on subsequent launches.

---

### Production Deployment (MonsterASP.NET)

When deploying to **MonsterASP.NET** (or any production IIS/Kestrel host):

1. Publish in Release mode (`dotnet publish -c Release`) and ensure **`ASPNETCORE_ENVIRONMENT=Production`** is set on the host (this automatically disables `DemoController` and the Development Quick Fill UI).
2. Configure the production `ConnectionStrings:DefaultConnection` and `EmailSettings` (`SmtpHost`, `SmtpPort`, `EnableSsl`, `Username`, `Password`, `FromEmail`, `FromName`, `RequireConfirmedAccount`) inside **`appsettings.Production.json`** directly on the host server (or via host environment variables such as `EmailSettings__SmtpHost`). **Never commit secrets or production credentials to Git**—`appsettings.Production.json` is already excluded in `.gitignore`.
3. On first startup, `Program.cs` will automatically run `MigrateAsync()` and `DbSeeder.SeedAsync()`; rotate seeded demo passwords or disable/remove demo accounts in production environments.

---

## 6. Release Roadmap (Current & Future Releases)

### Release 1 (Completed MVP)
- Bilingual English/Arabic/generic medicine search across verified pharmacies with strict `Quantity` privacy.
- Smart Search Rank (`Distance 35%`, `Reliability 30%`, `Freshness 20%`, `Stock 15%`) with Haversine distance, 65% new-pharmacy cold-start baseline, and dark-mode-aware interactive **Leaflet** mapping (OpenStreetMap + CARTO Dark All with OSM fallback).
- Refined **Bootstrap 5.3** Light & Dark Mode design system (`--tawafar-*` CSS tokens), zero-flash inline `<head>` theme script (`localStorage` + `prefers-color-scheme`), and navbar Sun/Moon toggle.
- Custom role-aware **Registration & Pharmacy Onboarding** (`Patient / Customer` vs. `Pharmacy Owner` allowlist, `PendingReview` pharmacy queue with `65.0%` baseline) and **SMTP Email Confirmation** (`SmtpEmailSender`, `ConfirmEmail`, `ResendEmailConfirmation`) with zero-config local fallback.
- Atomic medicine reservations (`ExecuteUpdateAsync`) with 10-minute confirmation window, random 4-digit pickup code verification, 2-hour hold, lazy auto-expiry, Controlled medicine blocking, and Egypt local time (`Africa/Cairo`) operating hours enforcement.
- Crowdsourced stock confirmations (`24h` rate limit) with 12-hour Level 1 / Level 2 (`Unknown` under review) self-healing escalation.
- Owner-scoped **Pharmacy Dashboard** (searchable catalog picker, inline stock edits, single & bulk 1-click verification, reservation fulfillment, **OpenFDA-assisted Request New Medicine**) and **Admin Governance Console** (pharmacy verification, incident moderation, **OpenFDA autofill**, **Review & Approve** / **Update Class** regulatory medicine gate, non-destructive catalog control, paginated immutable `AuditLogs`).

### Release 2 (Planned — Communication & Real-Time Operations)
- **Real-Time Pharmacy Notifications:** Live order and escalation alerts pushed to pharmacies via **SignalR**, **SMS**, and **WhatsApp** notifications.
- **Production-Strict Pickup Code Delivery:** Send the 4-digit pickup code **exclusively to the patient's SMS/screen** (removing it from the pharmacist confirmation banner) to strictly enforce in-person counter verification.
- **Background Scheduled Workers:** Dedicated `IHostedService` / Hangfire background jobs for proactive reservation expiry, 24h/48h staleness flagging, and Availability Watch notifications.
- **Full Arabic / English Localization (RTL):** Complete bilingual UI resource files and native right-to-left (`dir="rtl"`) layout support across all patient, pharmacy, and admin screens.
- **Customer Post-Pickup Ratings:** Verified post-fulfillment patient ratings replacing the Release 1 `85.0` `CustomerRatings` baseline in the Reliability Score formula.

### Release 3 (Planned — Scale & Ecosystem Integration)
- **Direct Pharmacy POS / ERP Sync APIs:** Authenticated webhook and barcode/POS inventory sync connectors so pharmacy stock updates automatically in real time.
- **Public REST API & Flutter Mobile Companion App:** Token-authenticated REST API powering native iOS/Android patient and pharmacist apps.
- **High-Scale Caching & Read Replicas:** Redis distributed caching and SQL Server read replicas to support nationwide search traffic across all 27 Egyptian governorates.
- **Chronic-Disease Refill Alerts:** Opt-in refill reminders and proactive nearby-stock checks for chronic prescriptions (insulin, cardiovascular, hypertension).
- **EDA & Regulatory Analytics Dashboards:** Aggregated shortage heatmaps, regional stock-out trends, and compliance reporting dashboards for the Egyptian Drug Authority (EDA).
