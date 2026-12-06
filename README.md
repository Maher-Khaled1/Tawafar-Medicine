# Tawafar (توافر) — Nationwide Medicine Availability & Pharmacy Trust Network

**Tawafar** is an ASP.NET Core MVC web platform built for the **Digital Egypt Pioneers Initiative (DEPI)**. It solves a critical healthcare challenge in Egypt: patients wasting hours visiting pharmacies only to discover a needed medicine is out of stock. Tawafar connects patients with **verified pharmacies** carrying live, freshness-tracked inventory—combining **bilingual English/Arabic search**, **Haversine distance + reliability smart ranking**, **interactive Leaflet mapping**, **atomic medicine reservations with 4-digit pickup verification**, and **crowdsourced self-healing stock audits**.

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

### Platform Roles

| Role | Access Scope | Core Capabilities |
| --- | --- | --- |
| **Guest / Patient (`User`)** | Public Search (`/`), Patient Portal (`/Reservation/*`, `/Confirmation/*`) | **Guests:** Bilingual search (`NameEn`, `NameAr`, `GenericName`), category/district/GPS filtering, List & Leaflet Map toggle, Smart Rank inspection (without ever seeing exact stock counts).<br>**Authenticated Users:** Reserve `1–3` units (max `2` active reservations), view 4-digit pickup codes in **My Reservations**, cancel holds, and submit crowdsourced stock confirmations. |
| **Pharmacy Owner (`PharmacyOwner`)** | Owner-Scoped Dashboard (`/Pharmacy/*`) | Supports multi-branch management (`pharmacyId` switcher). Inspects 5-component Reliability Score breakdown, resolves Alerts & Stale Inventory via 1-click single/bulk confirmation, manages private stock quantities & low-stock thresholds, and processes the Reservations Queue (Confirm / Fulfill via 4-digit code / Cancel with reason). |
| **Platform Admin (`Admin`)** | Governance Console (`/Admin/*`) | Monitors KPIs & **Needs Review** queue (`PendingReview`, verified pharmacies `< 60%` reliability, active incidents, items under review), verifies/rejects/suspends pharmacies with mandatory audit reasons, moderates crowdsourced incidents, manages the medicine catalog non-destructively, and audits every mutation in `AuditLogs`. |

### Tech Stack & Clean Architecture

- **Framework:** ASP.NET Core MVC on **.NET 10.0** (`net10.0`)
- **ORM & Database:** Entity Framework Core (`10.0.13`) + **Microsoft SQL Server** with `EnableRetryOnFailure()` transient fault resilience
- **Security & Identity:** ASP.NET Core Identity (`ApplicationUser`, `IdentityRole`) with controller/action `[Authorize]` / `[Authorize(Roles = ...)]`, service-layer ownership checks (`Forbid()` on cross-pharmacy access), and `[ValidateAntiForgeryToken]` on all state-changing `POST` endpoints
- **Frontend & Mapping:** Razor Views, **Bootstrap 5**, **Bootstrap Icons**, and **Leaflet 1.9.4 + OpenStreetMap** tiles with browser Geolocation API integration
- **Clean Architecture Layers:**
  - **Thin Controllers (`Controllers/`):** Route handling, authentication context, model validation, and TempData feedback only—no inline business math.
  - **Scoped Business Services (`Services/`):** `IMedicineSearchService`, `IRankingService`, `IInventoryService`, `ITrustService`, `IReservationService`, `IPharmacyDashboardService`, `IAdminService`, `IAuditService`, plus `EgyptTimeHelper` and `ExecutionStrategyHelper`.
  - **Dedicated `ViewModels/`:** EF Core domain entities (`Models/`) are never passed directly to Razor views.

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

### Concurrency, Resilience & Governance

- **Atomic Stock Updates:** Stock deduction (`CreateReservationAsync`), cancellation restoration (`CancelReservationAsync`), and overdue expiry (`ExpireOverdueReservationsAsync`) use EF Core **`ExecuteUpdateAsync`** with SQL-level guards (`!i.IsUnderReview && i.Quantity >= quantity`, active status checks) inside explicit database transactions to prevent double-selling and race conditions.
- **Transient Fault Retries:** SQL Server is configured with `EnableRetryOnFailure()`. Multi-step transactional writes run through `ExecutionStrategyHelper.ExecuteRetryableAsync`, which clears `DbContext.ChangeTracker` before any retry attempt so stale uncommitted entities are never reused.
- **Strict Owner-Scoped Authorization:** `PharmacyController` verifies ownership of `pharmacyId`, `inventoryRecordId`, and `reservationId` via `IPharmacyDashboardService`, returning **`Forbid()`** (`403`) on any cross-pharmacy access attempt and **`NotFound()`** (`404`) when an entity does not exist.
- **Immutable Audit Trail (`AuditLogs`):** Every inventory mutation, bulk confirmation, level-2 escalation, reservation lifecycle event, pharmacy status transition, incident moderation, and medicine catalog toggle writes an append-only row to `AuditLogs` with UTC timestamp, actor ID/email, action, target entity/ID, and contextual details.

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

### Pharmacy Owner Portal (`PharmacyController` — `[Authorize(Roles = "PharmacyOwner")]`)

All actions verify pharmacy/record/reservation ownership (`Forbid()` on mismatch).

| HTTP Method | Route / Endpoint | Access / Role | Purpose / Key Parameters |
| :---: | --- | --- | --- |
| `GET` | `/Pharmacy` or `/Pharmacy/Index` | `PharmacyOwner` | Overview dashboard: Reliability Score 5-part breakdown, KPIs, Alerts & Stale Inventory panel, and branch selector. Optional query param: `pharmacyId`. Lazily expires overdue reservations. |
| `GET` | `/Pharmacy/Inventory` | `PharmacyOwner` | Lists stocked medicines (including private `Quantity` & `LowStockThreshold`), freshness/review status, and active catalog dropdown for `pharmacyId`. |
| `GET` | `/Pharmacy/Reservations` | `PharmacyOwner` | Reservations queue (`PendingConfirmation` & `Confirmed` first) for `pharmacyId`. Lazily expires overdue reservations. |
| `POST` | `/Pharmacy/ConfirmInventory` | `PharmacyOwner` | One-click confirmation of one item (`inventoryRecordId`) or entire pharmacy inventory (`inventoryRecordId` omitted) without changing stock counts; clears `IsUnderReview` & resolves open incidents. Params: `pharmacyId`, `inventoryRecordId`, `returnAction` (`Index` or `Inventory`). |
| `POST` | `/Pharmacy/UpsertInventory` | `PharmacyOwner` | Adds or updates `Quantity` (`0–100,000`) & `LowStockThreshold` (`0–10,000`) for a catalog medicine, resolves open incidents, and recalculates reliability. Params: `PharmacyId`, `MedicineId`, `Quantity`, `LowStockThreshold`. |
| `POST` | `/Pharmacy/ConfirmReservation` | `PharmacyOwner` | Confirms a `PendingConfirmation` reservation within 10 min, generates a random 4-digit `PickupCode`, and sets a 2-hour hold. Params: `reservationId`, `pharmacyId`. |
| `POST` | `/Pharmacy/FulfillReservation` | `PharmacyOwner` | Verifies the 4-digit `PickupCode` (`^\d{4}$`), marks reservation `Fulfilled`, writes audit log, and recalculates reliability. Params: `ReservationId`, `PharmacyId`, `PickupCode`. |
| `POST` | `/Pharmacy/CancelReservation` | `PharmacyOwner` | Cancels an active reservation (`CancelledByPharmacy`), atomically restores stock, and recalculates reliability. Params: `ReservationId`, `PharmacyId`, `CancelReason` (required, `3–300` chars). |

### Platform Admin Governance (`AdminController` — `[Authorize(Roles = "Admin")]`)

| HTTP Method | Route / Endpoint | Access / Role | Purpose / Key Parameters |
| :---: | --- | --- | --- |
| `GET` | `/Admin` or `/Admin/Index` | `Admin` | Admin KPI summary and **Needs Review** pharmacy queue (`PendingReview`, verified reliability `< 60%`, active incidents, or items under review). |
| `GET` | `/Admin/Pharmacies` | `Admin` | Lists all pharmacies with status counters and optional `status` filter (`PendingReview`, `Verified`, `Rejected`, `Suspended`). |
| `POST` | `/Admin/UpdatePharmacyStatus` | `Admin` | Approves, rejects, suspends, or reactivates a pharmacy with mandatory audit log reason. Params: `PharmacyId`, `TargetStatus`, `Reason` (`3–500` chars), `ReturnFilter`. |
| `GET` | `/Admin/Incidents` | `Admin` | Lists crowdsourced inconsistency incidents ordered by severity & recency; optional `state` filter (`Open`, `Escalated`, `Resolved`, `Dismissed`). |
| `POST` | `/Admin/ResolveIncident` | `Admin` | Marks an `Open`/`Escalated` incident `Resolved` or `Dismissed` (dismissing also clears `InventoryRecord.IsUnderReview`). Params: `IncidentId`, `TargetState`, `Reason` (`3–500` chars), `ReturnFilter`. |
| `GET` | `/Admin/Medicines` | `Admin` | Global catalog list with stocked pharmacy & reservation counts. Query params: `searchTerm`, `activeFilter`. |
| `POST` | `/Admin/AddMedicine` | `Admin` | Adds a new active catalog medicine. Params: `NameEn`, `NameAr`, `GenericName`, `Strength`, `DosageForm`, `PackageSize`, `CategoryId`, `PrescriptionType`. |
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
| `GET` / `POST` | `/Identity/Account/Login` | Anonymous | Sign in with email/password (displays Development-only Quick Fill demo panel). |
| `GET` / `POST` | `/Identity/Account/Register` | Anonymous | New user registration (`RequireConfirmedAccount = false`). |
| `POST` | `/Identity/Account/Logout` | Authenticated | Signs out the current user. |
| `GET` / `POST` | `/Identity/Account/Manage` | Authenticated | Manage account profile, email, and password. |

---

## 4. Demo Accounts & Live Walkthrough Guide

Full demo details are also maintained in [DEMO_ACCOUNTS.md](DEMO_ACCOUNTS.md). All accounts and scenarios below are automatically and idempotently seeded on startup by `DbSeeder`.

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
2. Configure the production `ConnectionStrings:DefaultConnection` inside **`appsettings.Production.json`** directly on the host server (or via host environment variables). **Never commit secrets or production credentials to Git**—`appsettings.Production.json` is already excluded in `.gitignore`.
3. On first startup, `Program.cs` will automatically run `MigrateAsync()` and `DbSeeder.SeedAsync()`; rotate seeded demo passwords or disable/remove demo accounts in production environments.

---

## 6. Release Roadmap (Current & Future Releases)

### Release 1 (Completed MVP)
- Bilingual English/Arabic/generic medicine search across verified pharmacies with strict `Quantity` privacy.
- Smart Search Rank (`Distance 35%`, `Reliability 30%`, `Freshness 20%`, `Stock 15%`) with Haversine distance, 65% new-pharmacy cold-start baseline, and interactive **Leaflet + OpenStreetMap** toggle.
- Atomic medicine reservations (`ExecuteUpdateAsync`) with 10-minute confirmation window, random 4-digit pickup code verification, 2-hour hold, lazy auto-expiry, Controlled medicine blocking, and Egypt local time (`Africa/Cairo`) operating hours enforcement.
- Crowdsourced stock confirmations (`24h` rate limit) with 12-hour Level 1 / Level 2 (`Unknown` under review) self-healing escalation.
- Owner-scoped **Pharmacy Dashboard** (single & bulk 1-click inventory verification, CRUD, reservation fulfillment) and **Admin Governance Console** (pharmacy verification, incident moderation, non-destructive catalog control, paginated immutable `AuditLogs`).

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
