# Tawafar (توافر) — Medicine Availability & Pharmacy Trust Network

**Tawafar** is an ASP.NET Core MVC web platform built for the **Digital Egypt Pioneers Initiative (DEPI)**. It connects patients in Egypt with verified pharmacies that actually have their needed medicine in stock—combining real-time freshness tracking, crowdsourced verification, smart search ranking, and a reservation hold system.

---

## Core Concept: The Medicine Availability Trust Network

Instead of relying on pharmacies to stay honest by default, Tawafar rewards transparency through a closed-loop ranking incentive:

> **Accurate Inventory** → **Higher Reliability Score** → **Higher Search Ranking** → **More Visibility & Customers**

Every availability record carries a freshness timestamp and a reliability signal, cross-checked against reservation outcomes and user confirmations.

---

## Key Features Implemented (Release 1 MVP)

### 1. Public Medicine Search, Smart Ranking & Map
- **Bilingual Search:** Search by English name, Arabic name (e.g., `أوجمنتين`, `بانادول`), generic/scientific ingredient, or category.
- **Smart Rank Formula (0–100):**
  $$\text{Search Rank} = (0.35 \times \text{Distance}) + (0.30 \times \text{Reliability}) + (0.20 \times \text{Freshness}) + (0.15 \times \text{Stock Status})$$
- **Interactive Availability Map:** Toggle between **List View** and **Map View** powered by **Leaflet + OpenStreetMap**, with status-colored markers (`Available`, `Low Stock`, `Out of Stock`, `Unknown`) and instant popups.
- **Strict Quantity Privacy:** End users only see availability status and freshness age (`Updated X ago` / `Stale`)—exact stock quantities are never exposed to the public.
- **Egypt Local Time:** Pharmacy `Open Now` / `Closed` badges and reservation deadlines are calculated in Egypt local time (`Africa/Cairo` / `Egypt Standard Time`).

### 2. Medicine Reservations & Regulatory Compliance
- Logged-in users can reserve **1–3 units** (up to **2 active reservations** per user) at open, verified pharmacies.
- **Controlled Medicine Protection:** Controlled medicines cannot be reserved; prescription-only medicines carry clear pharmacist-check notices.
- **Atomic Stock Deduction:** Reserved units deduct atomically inside a database transaction (`ExecuteUpdateAsync`) to prevent race conditions.
- **4-Digit Pickup Code & Lazy Expiry:** Pharmacies confirm within 10 minutes to generate a 4-digit pickup code (2-hour hold). Overdue reservations automatically expire and restore stock.

### 3. Crowdsourced Verification & Self-Healing Trust Loop
- Users submit availability confirmations (`Available`, `Out of Stock`, `Discrepancy`), rate-limited to once per medicine per pharmacy every 24 hours.
- **Inconsistency Detection:** 2 distinct `Out of Stock` reports within 12 hours raise a **Level 1 Warning**; 3+ distinct reports escalate to **Level 2**, flipping the item to **`Unknown (Under inconsistency review)`**.
- **Self-Healing:** Authorized pharmacy staff clear the review flag immediately by confirming or recounting inventory.
- **Pharmacy Reliability Score (0–100%):**
  $$\text{Reliability} = (0.40 \times \text{Inventory Accuracy}) + (0.25 \times \text{Fulfillment}) + (0.15 \times \text{Non-Cancellation}) + (0.10 \times \text{Update Activity}) + (0.10 \times \text{Ratings})$$

### 4. Role-Based Dashboards & Immutable Audit Trail
- **Pharmacy Dashboard (`PharmacyOwner`):** Reliability score breakdown, Alerts & Stale Inventory panel, one-click **Confirm Entire Inventory**, full inventory CRUD, and Reservations queue (Confirm / Fulfill with 4-digit code / Cancel with mandatory reason).
- **Admin Panel (`Admin`):** KPI overview, **Needs Review** queue, Pharmacy Verification workflow (`Pending Review`, `Verified`, `Rejected`, `Suspended`) with mandatory reason notes, Inconsistency Incident moderation, non-destructive Medicine Catalog management, and an immutable **Audit Log Viewer**.

---

## Tech Stack & Architecture

- **Framework:** ASP.NET Core MVC (.NET)
- **ORM & Database:** Entity Framework Core + Microsoft SQL Server
- **Authentication & Security:** ASP.NET Core Identity with Role-Based Access Control (`User`, `PharmacyOwner`, `Admin`) enforced at the controller/service layer, plus `[ValidateAntiForgeryToken]` on all mutations.
- **Architecture:** Thin Controllers → Scoped Business Services (`Services/`) → Strongly Typed `ViewModels/` → Bootstrap 5 + Bootstrap Icons + Leaflet Razor Views.

---

## Local Setup

### Prerequisites
- .NET SDK
- SQL Server (LocalDB on Windows, or SQL Server 2022 container on Linux/macOS)

### Run Locally
1. **Clone the repository:**
   ```bash
   git clone https://github.com/lostdeveloper65/Tawafar---Medicine-Avalability-system.git
   cd Tawafar---Medicine-Avalability-system
   ```
2. **Configure your SQL Server connection string** (recommended via User Secrets):
   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=TawafarDb;User Id=sa;Password=YourPassword;TrustServerCertificate=True;"
   ```
3. **Apply EF Core migrations and run:**
   ```bash
   dotnet ef database update
   dotnet run
   ```
4. Open `http://localhost:5216` in your browser. On startup, `DbSeeder` automatically creates roles, demo accounts, Egyptian medicines, verified/pending pharmacies, and historical trust data (see `DEMO_ACCOUNTS.md` for credentials).

---

## Roadmap (Releases 2 & 3)
- **Release 2:** Availability Watch alerts, Trusted Pharmacy badge automation, and Radius-based Medicine Requests.
- **Release 3:** Pharmacist Alternative Assistance chat, Email/SMS OTP authentication, POS/barcode integration, and multi-branch analytics export.