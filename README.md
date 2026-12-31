# Smart Ward — Citizen Complaint Registration Portal

A Nepal-government-inspired **Citizen Complaint Registration & Public Support Portal** built with **ASP.NET Core (.NET 10)**, **Blazor Web App (Interactive Server)**, **Microsoft Fluent UI Blazor v5**, **Entity Framework Core + ASP.NET Core Identity**, and **Supabase** (PostgreSQL + private Storage).

Designed for desktop and smartphones (**Samsung Galaxy, iPhone, Google Pixel, Xiaomi/Redmi**, and tablets) with a responsive layout, swipeable emergency helpline strip, bottom mobile navigation bar, and camera/gallery upload support.

---

## Live Deployment & Documentation

- **Live Portal (Vercel):** [https://civic-desk-six.vercel.app](https://civic-desk-six.vercel.app) *(project: `civic-desk`, `container` runtime)*
- **GitHub Repository:** [https://github.com/Marky909/smart-ward-complaints](https://github.com/Marky909/smart-ward-complaints)
- **Tribhuvan University Project Report (`.docx`, 38 diagrams & screenshots):** [docs/report/Smart_Ward_Civic_Desk_TU_Project_Report.docx](docs/report/Smart_Ward_Civic_Desk_TU_Project_Report.docx)
- **Report Diagrams & Screenshots:** [docs/report/images/](docs/report/images/)

---

## Architecture Overview

```mermaid
flowchart LR
    Citizen["Citizen (Desktop / Mobile)"] --> Blazor["ASP.NET Core .NET 10<br/>Blazor Web App (Interactive Server)"]
    Staff["Officer / Admin"] --> Blazor
    Blazor --> Identity["ASP.NET Core Identity<br/>(Cookie Auth + Roles)"]
    Blazor --> EF["EF Core (Npgsql)"]
    EF --> PG[("Supabase PostgreSQL<br/>(RLS Enabled on All Public Tables)")]
    Blazor --> Storage["SupabaseMediaStorageService<br/>(Server-Side REST Client)"]
    Storage --> Bucket[("Supabase Storage<br/>Private Bucket: complaint-media")]
```

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the database ER diagram, complaint lifecycle, and security model.

---

## Features by Role

| Role | Capabilities |
| :--- | :--- |
| **Public Guest** | View portal home page, access the **24/7 Emergency Helpline quick-dial strip**, browse & search the **Helpline Directory** (`/helplines`), and register/sign in. |
| **Citizen** | Register with Full Name, Email, Phone Number, Address/Ward & Password; submit complaints with **Category, Urgency (`Normal` / `Urgent` / `Emergency`), Location, Description**, and up to **3 attachments** (JPG/PNG/WebP ≤ 5 MB, MP4/WebM ≤ 25 MB); copy tracking code (`CMP-YYYY-NNNN-XXXX`); follow live progress bar (`0%–100%`) and reply in the timeline **until `100% Completed`**. |
| **Officer / Staff** | View assigned complaints and **claim unassigned ones** from the queue; filter/search cases; inspect signed photo/video evidence; update progress via **preset stage buttons + 0–100% slider** (`0% Submitted`, `25% Verified / Planned`, `50% Work Started`, `75% Near Completion`, `100% Completed`); post official replies with live stage descriptions. |
| **Admin** | Everything Officers can do, plus **assign/reassign complaints**, manage **Complaint Categories**, manage **Helplines** (including quick-bar visibility), and create/enable/disable **Officer & Admin accounts** (`/admin/settings`). |

---

## Official Nepal Helplines (Pre-Seeded)

| Service | Number | Category | Quick Bar |
| :--- | :---: | :--- | :---: |
| Nepal Police | `100` | Emergency | Yes |
| Fire Brigade | `101` | Emergency | Yes |
| Ambulance Support | `102` | Emergency | Yes |
| Child Helpline | `1098` | Women & Child | Yes |
| Women / GBV Helpline (NWC) | `1145` | Women & Child | Yes |
| Hello Sarkar (PMO Grievance) | `1111` | Government | Yes |
| Traffic Police | `103` | Emergency | No |
| Missing Child Response | `104` | Women & Child | No |
| Natural Disaster Helpline | `1234` | Emergency | No |
| Armed Police Force (APF) | `1114` | Emergency | No |
| Tourist Police | `1144` | Public Support | No |

*All numbers are editable from the Admin Panel (`/admin/settings`).*

---

## Smartphone & Mobile Experience

- `viewport-fit=cover`, `theme-color`, Apple/Android web-app meta tags, and PWA manifest ([manifest.webmanifest](wwwroot/manifest.webmanifest)).
- `env(safe-area-inset-*)` padding for iPhone notch / Dynamic Island / gesture bar and Android gesture navigation.
- Swipeable single-row **24/7 Helpline quick-dial bar** at the top.
- Slide-in **hamburger drawer** (`≤ 920px`) and fixed **one-thumb bottom navigation bar** (`≤ 768px`) with unread badges.
- **Dual-mode Staff Queue:** table on desktop (`> 768px`), crisp touch-friendly cards on smartphones (`≤ 768px`).
- `16px` input font sizes (prevents iOS Safari auto-zoom), `44px+` tap targets, `inputmode="email"` / `inputmode="tel"`, Show/Hide password toggles, tap-to-copy tracking codes with toast notifications, and live character counters.
- Camera/gallery friendly media validation (normalizes Android/iOS `image/jpg` and empty MIME types, gives helpful guidance for `.heic` / `.mov`).

---

## Tech Stack

- **Framework:** ASP.NET Core on **.NET 10** (`net10.0`)
- **UI:** Blazor Web App (Interactive Server) + **Microsoft Fluent UI Blazor v5.2.0** (`no-fuib-style` enabled on `<body>` so document scrolling works natively)
- **Auth:** ASP.NET Core Identity (HTTP cookie endpoints with antiforgery protection)
- **Database:** **Supabase PostgreSQL** via `Npgsql.EntityFrameworkCore.PostgreSQL` (`10.0.*`)
- **Storage:** **Supabase Storage** private bucket (`complaint-media`) served via time-limited signed URLs
- **CI:** GitHub Actions build workflow (`.github/workflows/build.yml`)

---

## Project Structure

```text
├── Components/
│   ├── App.razor                   # Root HTML shell, mobile meta tags, PWA manifest, no-fuib-style
│   ├── Routes.razor                # Router + authorization fallback views
│   ├── Layout/MainLayout.razor     # Helpline quick-bar, civic header, mobile drawer, bottom nav
│   ├── Shared/
│   │   ├── MediaGallery.razor      # Signed-URL photo & video viewer
│   │   └── ProgressTimeline.razor  # 0-100% progress bar, stage pills, conversation timeline
│   └── Pages/
│       ├── Home.razor              # Portal landing page
│       ├── Helplines.razor         # Searchable/filterable Nepal helpline directory
│       ├── Login.razor             # SSR cookie sign-in form with password toggle
│       ├── Register.razor          # SSR citizen registration form
│       ├── Citizen/                # /complaints, /complaints/new, /complaints/{id}
│       ├── Staff/                  # /staff/complaints, /staff/complaints/{id}
│       └── Admin/                  # /admin/settings (Categories, Helplines, Staff)
├── Data/
│   ├── ApplicationDbContext.cs     # EF Core Identity + domain context
│   ├── DbSeeder.cs                 # Roles, categories, Nepal helplines, optional admin seeder
│   ├── DesignTimeDbContextFactory.cs
│   └── Migrations/                 # InitialCreate migration & SQL script
├── Models/                         # ApplicationUser, Complaint, Attachment, Message, Category, Helpline
├── Services/                       # ComplaintService, AdminService, IMediaStorageService,
│                                   # PostgresXmlRepository, AppStateNotifier
├── docs/
│   ├── ARCHITECTURE.md             # ER diagram, lifecycle, security model
│   ├── SETUP.md                    # Full setup & troubleshooting guide
│   └── report/                     # Tribhuvan University .docx report & 38 PNG figures
├── Dockerfile.vercel               # Multi-stage .NET 10 SDK -> aspnet:10.0 container
└── wwwroot/                        # app.css, sw-ui.js, manifest.webmanifest
```

---

## Quick Start

Full step-by-step instructions are in [docs/SETUP.md](docs/SETUP.md).

```powershell
# 1. Install dependencies & configure local secrets (never commit passwords or secret keys)
dotnet restore
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=aws-0-ap-south-1.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<PROJECT_REF>;Password=<DB_PASSWORD>;SSL Mode=Require;Trust Server Certificate=true"
dotnet user-secrets set "Supabase:SecretKey" "<YOUR_SUPABASE_SECRET_KEY>"
dotnet user-secrets set "SeedAdmin:Email" "admin@ward.gov.np"
dotnet user-secrets set "SeedAdmin:Password" "Admin123"

# 2. Run the app
dotnet run --launch-profile http
```

Open **http://localhost:5299**.

To test from a physical smartphone on the same Wi-Fi network:

```powershell
dotnet run --launch-profile http --urls http://0.0.0.0:5299
```

---

## Security Notes

- No database passwords or Supabase secret/`service_role` keys are stored in source control.
- All 13 `public` tables in Supabase PostgreSQL have **Row Level Security (RLS) enabled** with `anon` and `authenticated` privileges revoked so the Supabase Data API cannot bypass ASP.NET Core authorization.
- Complaint attachments are stored in a **private** Supabase Storage bucket (`complaint-media`) and accessed only through short-lived server-generated signed URLs after verifying complaint ownership or staff role.
- Auth forms post to HTTP endpoints (`/auth/login`, `/auth/register`, `/auth/logout`) with explicit antiforgery validation and `IFormCollection` parsing.
- ASP.NET Core **DataProtection keys** are persisted in Supabase PostgreSQL (`DataProtectionKeys`, RLS enabled) via `PostgresXmlRepository` so auth cookies remain valid across Vercel container restarts.
- `Program.cs` caps Npgsql pool size (`MaxPoolSize = 3`, `5s` idle pruning) and supports both Supabase Session Pooler (`5432`) and Transaction Pooler (`6543`).
- `SupabaseMediaStorageService` sends `apikey` for modern `sb_secret_...` keys and `Authorization: Bearer` only for legacy JWT `service_role` keys.

---

## License

This project is open for educational and civic-governance demonstration purposes.
