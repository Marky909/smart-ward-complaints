# Local Setup Guide

## 1. Prerequisites
- **.NET 10 SDK** (`10.0.x` — verify with `dotnet --list-sdks`)
- A **Supabase** project (free tier works cleanly)
- Optional: `dotnet-ef` global tool for creating new migrations:
  ```powershell
  dotnet tool install --global dotnet-ef --version 10.0.*
  ```

---

## 2. Create & Configure Your Supabase Project
1. Create a Supabase project (recommended region closest to Nepal: **`ap-south-1` / Mumbai**).
2. Run [Data/Migrations/InitialCreate.sql](../Data/Migrations/InitialCreate.sql) in **Supabase Dashboard → SQL Editor** (if using a fresh Supabase project).
3. Enable Row Level Security and revoke direct Data API access on all 13 `public` tables:
   ```sql
   ALTER TABLE "__EFMigrationsHistory" ENABLE ROW LEVEL SECURITY;
   ALTER TABLE "AspNetRoles" ENABLE ROW LEVEL SECURITY;
   ALTER TABLE "AspNetUsers" ENABLE ROW LEVEL SECURITY;
   ALTER TABLE "AspNetRoleClaims" ENABLE ROW LEVEL SECURITY;
   ALTER TABLE "AspNetUserClaims" ENABLE ROW LEVEL SECURITY;
   ALTER TABLE "AspNetUserLogins" ENABLE ROW LEVEL SECURITY;
   ALTER TABLE "AspNetUserRoles" ENABLE ROW LEVEL SECURITY;
   ALTER TABLE "AspNetUserTokens" ENABLE ROW LEVEL SECURITY;
   ALTER TABLE "ComplaintCategories" ENABLE ROW LEVEL SECURITY;
   ALTER TABLE "Complaints" ENABLE ROW LEVEL SECURITY;
   ALTER TABLE "ComplaintAttachments" ENABLE ROW LEVEL SECURITY;
   ALTER TABLE "ComplaintMessages" ENABLE ROW LEVEL SECURITY;
   ALTER TABLE "Helplines" ENABLE ROW LEVEL SECURITY;

   REVOKE ALL ON TABLE "__EFMigrationsHistory", "AspNetRoles", "AspNetUsers", "AspNetRoleClaims",
     "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens",
     "ComplaintCategories", "Complaints", "ComplaintAttachments", "ComplaintMessages", "Helplines"
   FROM anon, authenticated;
   ```
4. Create a **private** Storage bucket named **`complaint-media`**:
   - Public: **OFF**
   - File size limit: **25 MB** (`26214400` bytes)
   - Allowed MIME types: `image/jpeg`, `image/png`, `image/webp`, `video/mp4`, `video/webm`

On first application startup with a valid connection string, `DbSeeder` automatically seeds the `Citizen`, `Officer`, and `Admin` roles, 8 Nepal civic categories, and 11 official Nepal helplines.

---

## 3. Configure Local User Secrets
Never commit passwords or secret keys to `appsettings.json`. From the repository root:

```powershell
# Update Supabase:Url if using your own project
dotnet user-secrets set "Supabase:Url" "https://<YOUR_PROJECT_REF>.supabase.co"

# Postgres connection string (Dashboard -> Connect -> Session pooler recommended for IPv4 networks)
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=aws-0-ap-south-1.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<YOUR_PROJECT_REF>;Password=<YOUR_DB_PASSWORD>;SSL Mode=Require;Trust Server Certificate=true"

# Supabase secret / service_role key (Dashboard -> Settings -> API Keys)
dotnet user-secrets set "Supabase:SecretKey" "<YOUR_SUPABASE_SECRET_KEY>"

# Initial Admin account (seeded automatically on first startup if email does not exist yet)
dotnet user-secrets set "SeedAdmin:Email" "admin@ward.gov.np"
dotnet user-secrets set "SeedAdmin:Password" "Admin123"
```

---

## 4. Build & Run

```powershell
dotnet build
dotnet run --launch-profile http
```

- Desktop URL: **http://localhost:5299**
- Smartphone testing on the same Wi-Fi:
  ```powershell
  dotnet run --launch-profile http --urls http://0.0.0.0:5299
  ```
  Then open `http://<YOUR-PC-LAN-IP>:5299` on your Samsung, iPhone, Pixel, or Redmi device.

---

## 5. Troubleshooting
- **Page won't scroll when using Fluent UI Blazor v5:** Ensure `<body no-fuib-style>` stays on `Components/App.razor`. Fluent UI v5's `default-fuib.css` otherwise sets `body { height: 100dvh; overflow: hidden; }`.
- **Static assets return HTTP 500 when running the compiled `.exe` directly:** Always run with `ASPNETCORE_ENVIRONMENT=Development` (or `--launch-profile http`) locally, or use `dotnet publish` for production deployments.
- **iPhone `.heic` photos or `.mov` videos rejected:** Only `JPG/PNG/WebP` (≤ 5 MB) and `MP4/WebM` (≤ 25 MB) are accepted for cross-browser playback. On iPhone, set *Settings → Camera → Formats → Most Compatible* or pick JPG/MP4 files.
- **`Password` validation errors during registration:** Passwords require at least 6 characters, one lowercase letter, and one digit.
- **`EMAXCONNSESSION` (max clients reached in session mode):** `Program.cs` caps Npgsql to `MaxPoolSize=3` with 5-second idle pruning. For high concurrency, switch `Port=5432` to `Port=6543` (Transaction pooler) in `ConnectionStrings__DefaultConnection`.
- **`28P01: password authentication failed for user "postgres"`:** Verify your current Supabase DB password in **Settings → Database**, update `ConnectionStrings__DefaultConnection` in Vercel (or local `dotnet user-secrets`), and redeploy.
- **Persistent login cookies on Vercel:** Ensure the `DataProtectionKeys` table exists (RLS enabled, `anon`/`authenticated` revoked). `PostgresXmlRepository` creates it automatically if missing.
