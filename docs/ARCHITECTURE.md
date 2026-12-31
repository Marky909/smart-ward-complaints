# Architecture & Design

This document describes the database schema, complaint lifecycle, media storage flow, and security model of the **Smart Ward Citizen Complaint Registration Portal**.

---

## 1. Entity-Relationship Diagram

```mermaid
erDiagram
    AspNetUsers ||--o{ Complaints : "submits (CitizenId)"
    AspNetUsers ||--o{ Complaints : "handles (AssignedOfficerId)"
    AspNetUsers ||--o{ ComplaintMessages : "sends (SenderId)"
    ComplaintCategories ||--o{ Complaints : "categorizes"
    Complaints ||--o{ ComplaintAttachments : "has (max 3)"
    Complaints ||--o{ ComplaintMessages : "contains"

    AspNetUsers {
        text Id PK
        varchar FullName
        varchar AddressWard
        varchar Email
        text PhoneNumber
        bool IsActive
        timestamptz CreatedAt
    }

    ComplaintCategories {
        int Id PK
        varchar Name UK
        varchar Description
        bool IsActive
        int DisplayOrder
    }

    Complaints {
        int Id PK
        varchar TrackingCode UK
        text CitizenId FK
        text AssignedOfficerId FK
        int CategoryId FK
        varchar Title
        varchar Description
        varchar Location
        int Urgency
        int ProgressPercent
        varchar StageLabel
        bool HasUnreadForCitizen
        bool HasUnreadForStaff
        timestamptz CreatedAt
        timestamptz UpdatedAt
    }

    ComplaintAttachments {
        int Id PK
        int ComplaintId FK
        varchar StoragePath
        varchar FileName
        varchar ContentType
        bigint SizeBytes
        bool IsVideo
        timestamptz UploadedAt
    }

    ComplaintMessages {
        int Id PK
        int ComplaintId FK
        text SenderId FK
        varchar SenderRole
        varchar Body
        int ProgressSnapshot
        timestamptz CreatedAt
    }

    Helplines {
        int Id PK
        varchar Name
        varchar PhoneNumber
        varchar Category
        varchar Description
        varchar Availability
        int DisplayOrder
        bool ShowInQuickBar
        bool IsActive
    }
```

ASP.NET Core Identity also manages `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetRoleClaims`, `AspNetUserLogins`, and `AspNetUserTokens`.

---

## 2. Complaint Progress Lifecycle

Progress is stored as an integer `0–100` alongside a derived `StageLabel`:

| Percent | Stage Label | Meaning |
| :---: | :--- | :--- |
| `0%` | **Submitted** | Complaint received and awaiting review |
| `25%` (`1–49%`) | **Verified / Planned** | Reviewed by officer and scheduled for action |
| `50%` (`50–74%`) | **Work Started** | Field inspection or resolution work is underway |
| `75%` (`75–99%`) | **Near Completion** | Most work is done; final checks remaining |
| `100%` | **Completed** | Issue resolved; citizen reply box locks |

Officers can either click one of the 5 preset buttons or drag the slider (`step="5"`). Each update records an optional `ProgressSnapshot` on the new `ComplaintMessage` row so citizens see the exact history of progress changes and replies.

---

## 3. Media Upload & Viewing Flow

1. Citizen selects up to **3 files** via `<InputFile>` on `/complaints/new`.
2. `MediaUploadRules.ValidateWithNormalizedType`:
   - Normalizes Android/iOS quirks (`image/jpg`, `image/pjpeg`, `image/x-png`, empty/octet-stream MIME inferred from extension).
   - Rejects unsupported formats cleanly (with guidance for iPhone `.heic` / `.mov`).
   - Enforces **5 MB** per image (`JPG`, `PNG`, `WebP`) and **25 MB** per video (`MP4`, `WebM`).
3. Selected files are buffered safely to temp files before submission so Blazor Server circuits stay responsive.
4. `ComplaintService.CreateComplaintAsync` saves the `Complaint`, uploads each file via `SupabaseMediaStorageService` to the private **`complaint-media`** bucket, and inserts `ComplaintAttachments`. If any upload fails, uploaded objects and the complaint row are rolled back.
5. On `/complaints/{id}` and `/staff/complaints/{id}`, `MediaGallery.razor` verifies access via `ComplaintService.GetComplaintDetailAsync` and requests **1-hour signed URLs** from Supabase Storage.

---

## 4. Authentication & Authorization

- **Cookie Issuance:** Blazor Interactive Server circuits run over SignalR, where HTTP cookies cannot be mutated reliably. `/login`, `/register`, and `/logout` therefore submit standard HTML forms to HTTP Minimal API endpoints (`/auth/login`, `/auth/register`, `/auth/logout`) in `Program.cs`.
- **Resilient Form Parsing:** Endpoints validate antiforgery tokens explicitly via `IAntiforgery` and read `IFormCollection` directly so missing optional checkboxes (like `rememberMe`) never trigger HTTP 400 errors.
- **Role Scoping:**
  - **Citizen:** Can view and reply only to complaints where `CitizenId == currentUserId`. Replies lock at `ProgressPercent >= 100`.
  - **Officer:** Can view/claim unassigned complaints (`AssignedOfficerId == null`) and manage assigned complaints (`AssignedOfficerId == currentUserId`).
  - **Admin:** Full access to all complaints, reassignment, categories, helplines, and staff account management.

---

## 5. Graceful Unconfigured Mode

`DatabaseStatus` is registered in DI based on whether `ConnectionStrings:DefaultConnection` is set. When unconfigured:
- The portal still renders `/`, `/helplines`, `/login`, and `/register` immediately with verified fallback Nepal helpline numbers and **no EF Core retry delays**.
- Auth form posts redirect back cleanly with an instruction banner rather than throwing HTTP 500 errors.
- Media preview degrades cleanly with a notice until `Supabase:SecretKey` is configured.
