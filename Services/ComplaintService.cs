using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SmartWard.Data;
using SmartWard.Models;

namespace SmartWard.Services;

public static class CacheKeys
{
    public const string ActiveCategories = "sw:categories:active";
    public const string ActiveHelplinesAll = "sw:helplines:active:all";
    public const string ActiveHelplinesQuick = "sw:helplines:active:quick";
}

public record PendingUpload(string FileName, string ContentType, long SizeBytes, Func<Stream> OpenStream);

public record CreateComplaintRequest(
    string CitizenId,
    int CategoryId,
    string Title,
    string Description,
    string Location,
    ComplaintUrgency Urgency,
    IReadOnlyList<PendingUpload> Uploads);

public class ComplaintService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    IMediaStorageService storage,
    IMemoryCache cache,
    ILogger<ComplaintService> logger)
{
    public async Task<List<ComplaintCategory>> GetActiveCategoriesAsync()
    {
        return await cache.GetOrCreateAsync(CacheKeys.ActiveCategories, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);
            await using var db = await dbFactory.CreateDbContextAsync();
            return await db.ComplaintCategories
                .Where(c => c.IsActive)
                .OrderBy(c => c.DisplayOrder)
                .ThenBy(c => c.Name)
                .AsNoTracking()
                .ToListAsync();
        }) ?? [];
    }

    public async Task<List<Helpline>> GetActiveHelplinesAsync(bool quickBarOnly = false)
    {
        var key = quickBarOnly ? CacheKeys.ActiveHelplinesQuick : CacheKeys.ActiveHelplinesAll;
        return await cache.GetOrCreateAsync(key, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);
            await using var db = await dbFactory.CreateDbContextAsync();
            var query = db.Helplines.Where(h => h.IsActive);
            if (quickBarOnly)
                query = query.Where(h => h.ShowInQuickBar);

            return await query
                .OrderBy(h => h.DisplayOrder)
                .ThenBy(h => h.Name)
                .AsNoTracking()
                .ToListAsync();
        }) ?? [];
    }

    public async Task<Complaint> CreateComplaintAsync(CreateComplaintRequest request, CancellationToken ct = default)
    {
        if (request.Uploads.Count > MediaUploadRules.MaxFilesPerComplaint)
            throw new InvalidOperationException($"Maximum {MediaUploadRules.MaxFilesPerComplaint} files allowed per complaint.");

        foreach (var file in request.Uploads)
        {
            var (isValid, _, _, error) = MediaUploadRules.ValidateWithNormalizedType(file.FileName, file.ContentType, file.SizeBytes);
            if (!isValid)
                throw new InvalidOperationException(error ?? "Invalid upload file.");
        }

        if (request.Uploads.Count > 0 && !storage.IsConfigured)
            throw new InvalidOperationException("Media storage (Supabase Storage) is not configured yet. Please configure Supabase:Url and Supabase:SecretKey before uploading files.");

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var year = DateTimeOffset.UtcNow.Year;
        var countThisYear = await db.Complaints.CountAsync(c => c.CreatedAt.Year == year, ct);

        var complaint = new Complaint
        {
            TrackingCode = $"CMP-{year}-{(countThisYear + 1):0000}-{Random.Shared.Next(1000, 9999)}",
            CitizenId = request.CitizenId,
            CategoryId = request.CategoryId,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Location = request.Location.Trim(),
            Urgency = request.Urgency,
            ProgressPercent = 0,
            StageLabel = ComplaintStages.GetStageLabel(0),
            HasUnreadForCitizen = false,
            HasUnreadForStaff = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        db.Complaints.Add(complaint);
        await db.SaveChangesAsync(ct);

        var uploadedPaths = new List<string>();
        try
        {
            foreach (var file in request.Uploads)
            {
                await using var stream = file.OpenStream();
                var stored = await storage.UploadAsync(complaint.Id, file.FileName, file.ContentType, file.SizeBytes, stream, ct);
                uploadedPaths.Add(stored.StoragePath);

                db.ComplaintAttachments.Add(new ComplaintAttachment
                {
                    ComplaintId = complaint.Id,
                    StoragePath = stored.StoragePath,
                    FileName = stored.SafeFileName,
                    ContentType = stored.ContentType,
                    SizeBytes = stored.SizeBytes,
                    IsVideo = stored.IsVideo,
                    UploadedAt = DateTimeOffset.UtcNow
                });
            }

            if (request.Uploads.Count > 0)
                await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Complaint attachment upload failed for complaint {Id}; rolling back.", complaint.Id);
            foreach (var path in uploadedPaths)
            {
                try { await storage.DeleteAsync(path, ct); } catch { /* best-effort cleanup */ }
            }
            db.Complaints.Remove(complaint);
            await db.SaveChangesAsync(ct);
            throw;
        }

        return complaint;
    }

    public async Task<List<Complaint>> GetCitizenComplaintsAsync(string citizenId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Complaints
            .Where(c => c.CitizenId == citizenId)
            .Include(c => c.Category)
            .Include(c => c.AssignedOfficer)
            .Include(c => c.Attachments)
            .OrderByDescending(c => c.UpdatedAt)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<int> GetCitizenUnreadCountAsync(string citizenId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Complaints.CountAsync(c => c.CitizenId == citizenId && c.HasUnreadForCitizen);
    }

    public async Task<int> GetStaffUnreadCountAsync(string userId, bool isAdmin)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var query = db.Complaints.Where(c => c.HasUnreadForStaff);
        if (!isAdmin)
            query = query.Where(c => c.AssignedOfficerId == null || c.AssignedOfficerId == userId);
        return await query.CountAsync();
    }

    public async Task<List<Complaint>> GetStaffQueueAsync(string staffUserId, bool isAdmin, string? filter = null, string? search = null, int? categoryId = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var query = db.Complaints
            .Include(c => c.Category)
            .Include(c => c.Citizen)
            .Include(c => c.AssignedOfficer)
            .Include(c => c.Attachments)
            .AsQueryable();

        if (!isAdmin)
        {
            query = query.Where(c => c.AssignedOfficerId == null || c.AssignedOfficerId == staffUserId);
        }

        query = filter switch
        {
            "mine" => query.Where(c => c.AssignedOfficerId == staffUserId),
            "unassigned" => query.Where(c => c.AssignedOfficerId == null),
            "open" => query.Where(c => c.ProgressPercent < 100),
            "completed" => query.Where(c => c.ProgressPercent >= 100),
            "unread" => query.Where(c => c.HasUnreadForStaff),
            _ => query
        };

        if (categoryId is > 0)
            query = query.Where(c => c.CategoryId == categoryId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(c =>
                c.TrackingCode.ToLower().Contains(term) ||
                c.Title.ToLower().Contains(term) ||
                c.Location.ToLower().Contains(term) ||
                (c.Citizen != null && c.Citizen.FullName.ToLower().Contains(term)));
        }

        return await query
            .OrderByDescending(c => c.Urgency)
            .ThenByDescending(c => c.HasUnreadForStaff)
            .ThenByDescending(c => c.UpdatedAt)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<Complaint?> GetComplaintDetailAsync(int complaintId, string viewerUserId, bool isAdmin, bool isOfficer)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var complaint = await db.Complaints
            .Include(c => c.Category)
            .Include(c => c.Citizen)
            .Include(c => c.AssignedOfficer)
            .Include(c => c.Attachments.OrderBy(a => a.UploadedAt))
            .Include(c => c.Messages.OrderBy(m => m.CreatedAt))
                .ThenInclude(m => m.Sender)
            .FirstOrDefaultAsync(c => c.Id == complaintId);

        if (complaint is null)
            return null;

        var isOwner = complaint.CitizenId == viewerUserId;
        var canStaffView = isAdmin || (isOfficer && (complaint.AssignedOfficerId is null || complaint.AssignedOfficerId == viewerUserId));
        if (!isOwner && !canStaffView)
            return null;

        // Clear unread flag for the active viewer
        var dirty = false;
        if (isOwner && complaint.HasUnreadForCitizen)
        {
            complaint.HasUnreadForCitizen = false;
            dirty = true;
        }
        if ((isAdmin || isOfficer) && !isOwner && complaint.HasUnreadForStaff)
        {
            complaint.HasUnreadForStaff = false;
            dirty = true;
        }
        if (dirty)
            await db.SaveChangesAsync();

        return complaint;
    }

    public async Task<bool> ClaimComplaintAsync(int complaintId, string officerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var complaint = await db.Complaints.FirstOrDefaultAsync(c => c.Id == complaintId);
        if (complaint is null || complaint.AssignedOfficerId is not null)
            return false;

        complaint.AssignedOfficerId = officerId;
        complaint.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> AssignOfficerAsync(int complaintId, string? officerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var complaint = await db.Complaints.FirstOrDefaultAsync(c => c.Id == complaintId);
        if (complaint is null)
            return false;

        complaint.AssignedOfficerId = string.IsNullOrWhiteSpace(officerId) ? null : officerId;
        complaint.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task AddCitizenReplyAsync(int complaintId, string citizenId, string body)
    {
        var trimmed = body.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            throw new InvalidOperationException("Reply message cannot be empty.");

        await using var db = await dbFactory.CreateDbContextAsync();
        var complaint = await db.Complaints.FirstOrDefaultAsync(c => c.Id == complaintId && c.CitizenId == citizenId)
            ?? throw new InvalidOperationException("Complaint not found.");

        if (complaint.ProgressPercent >= 100)
            throw new InvalidOperationException("This complaint is already marked 100% Completed and replies are closed.");

        db.ComplaintMessages.Add(new ComplaintMessage
        {
            ComplaintId = complaint.Id,
            SenderId = citizenId,
            SenderRole = AppRoles.Citizen,
            Body = trimmed,
            ProgressSnapshot = null,
            CreatedAt = DateTimeOffset.UtcNow
        });

        complaint.HasUnreadForStaff = true;
        complaint.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
    }

    public async Task UpdateProgressAndReplyAsync(int complaintId, string staffUserId, string staffRole, int newProgress, string? replyBody)
    {
        newProgress = Math.Clamp(newProgress, 0, 100);
        var trimmed = replyBody?.Trim() ?? string.Empty;

        await using var db = await dbFactory.CreateDbContextAsync();
        var complaint = await db.Complaints.FirstOrDefaultAsync(c => c.Id == complaintId)
            ?? throw new InvalidOperationException("Complaint not found.");

        var progressChanged = complaint.ProgressPercent != newProgress;
        if (!progressChanged && string.IsNullOrWhiteSpace(trimmed))
            throw new InvalidOperationException("Enter a reply message or adjust the progress slider.");

        complaint.ProgressPercent = newProgress;
        complaint.StageLabel = ComplaintStages.GetStageLabel(newProgress);
        if (complaint.AssignedOfficerId is null && staffRole == AppRoles.Officer)
            complaint.AssignedOfficerId = staffUserId;

        var messageText = string.IsNullOrWhiteSpace(trimmed)
            ? $"Progress updated to {newProgress}% — {complaint.StageLabel}."
            : trimmed;

        db.ComplaintMessages.Add(new ComplaintMessage
        {
            ComplaintId = complaint.Id,
            SenderId = staffUserId,
            SenderRole = staffRole,
            Body = messageText,
            ProgressSnapshot = progressChanged ? newProgress : null,
            CreatedAt = DateTimeOffset.UtcNow
        });

        complaint.HasUnreadForCitizen = true;
        complaint.HasUnreadForStaff = false;
        complaint.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
    }
}
