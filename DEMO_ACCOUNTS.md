# Tawafar Demo Accounts & Live Presentation Guide

These demo accounts and scenarios are automatically and idempotently seeded on startup by `DbSeeder`.

## Accounts

| Role | Email | Password | Notes |
| --- | --- | --- | --- |
| **Admin** | `admin@tawafar.eg` | `Admin@123` | Full platform administration, pharmacy verification (`Qalyub Al-Amal Pharmacy` is `Pending Review`), incident & audit review. |
| **PharmacyOwner** | `pharmacy@tawafar.eg` | `Pharmacy@123` | Owns the 6 seeded pharmacies across Cairo and Qalyubia; manages inventory and reservations. |
| **User** | `user@tawafar.eg` | `User@123` | Primary patient demo account (`Sara Hassan`) for medicine search, reservations, and availability confirmations. |
| **User (Demo 2)** | `demo.user2@tawafar.eg` | `User@123` | Extra seeded patient (`Karim Nabil`) used for historical interactions and pre-seeded 2/3 Out-of-Stock trigger. |
| **User (Demo 3)** | `demo.user3@tawafar.eg` | `User@123` | Extra seeded patient (`Mona Adel`) used for historical interactions and pre-seeded 2/3 Out-of-Stock trigger. |

> **Development Quick Login:** In `Development` mode, use the **Demo Switch** dropdown in the top navigation bar or the **Demo Accounts (Quick Fill)** card on `/Identity/Account/Login` for 1-click switching between Demo User, Demo Pharmacy Owner, and Demo Admin.

## 24/7 Demo Pharmacies & Closed-Pharmacy Rule

- **El-Masry Care Pharmacy** (`EGY-CAI-1001`, Nasr City) and **Maadi Nile Pharmacy** (`EGY-CAI-1002`, Maadi) operate **24/7 (`00:00–23:59` Egypt time)** so live reservations succeed at any hour.
- Other verified pharmacies (`Heliopolis Central Pharmacy`, `Shubra El-Kheima Al-Shifa Pharmacy`, `Banha University Pharmacy`) keep daytime/evening hours; when closed in Egypt local time, their **Reserve** button is disabled with an explanatory tooltip and `ReservationService.CreateReservationAsync` enforces the rule server-side.

## Pre-Seeded 2/3 Trust Loop Trigger

- **Target Pharmacy:** `El-Masry Care Pharmacy` (`EGY-CAI-1001`, Nasr City)
- **Target Medicine:** **`Augmentin`** (`1 g`, `14 Tablets`, `Amoxicillin / Clavulanic Acid`)
- **Pre-Seeded State:** Currently `Available` with 2 recent `OutOfStock` reports from `demo.user2@tawafar.eg` and `demo.user3@tawafar.eg` (timestamps automatically refreshed on startup if older than 4 hours while not under review).
- **Live Demo Step:** Sign in as **`user@tawafar.eg`** (`Demo User`), search for **`Augmentin`**, click **Report / Confirm Stock** on **El-Masry Care Pharmacy**, and submit **Out of Stock**. This becomes the **3rd distinct report within 12 hours**, escalating the incident to **Level 2** and flipping the listing live to **`Unknown` (`Under inconsistency review`)**.
