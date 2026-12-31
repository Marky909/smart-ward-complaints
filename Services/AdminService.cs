using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SmartWard.Data;
using SmartWard.Models;

namespace SmartWard.Services;

public record StaffUserSummary(
    string Id,
    string FullName,
    string Email,
    string PhoneNumber,
    string AddressWard,
    string Role,
    bool IsActive,
    int AssignedCount);

public class AdminService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    UserManager<ApplicationUser> userManager,
    IMemoryCache cache)
{
    public async Task<List<ComplaintCategory>> GetAllCategoriesAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.ComplaintCategories
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.Name)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task SaveCategoryAsync(ComplaintCategory category)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (category.Id == 0)
        {
            db.ComplaintCategories.Add(new ComplaintCategory
            {
                Name = category.Name.Trim(),
                Description = category.Description.Trim(),
                DisplayOrder = category.DisplayOrder,
                IsActive = category.IsActive
            });
        }
        else
        {
            var existing = await db.ComplaintCategories.FirstOrDefaultAsync(c => c.Id == category.Id)
                ?? throw new InvalidOperationException("Category not found.");
            existing.Name = category.Name.Trim();
            existing.Description = category.Description.Trim();
            existing.DisplayOrder = category.DisplayOrder;
            existing.IsActive = category.IsActive;
        }

        await db.SaveChangesAsync();
        cache.Remove(CacheKeys.ActiveCategories);
    }

    public async Task<List<Helpline>> GetAllHelplinesAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Helplines
            .OrderBy(h => h.DisplayOrder)
            .ThenBy(h => h.Name)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task SaveHelplineAsync(Helpline helpline)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (helpline.Id == 0)
        {
            db.Helplines.Add(new Helpline
            {
                Name = helpline.Name.Trim(),
                PhoneNumber = helpline.PhoneNumber.Trim(),
                Category = helpline.Category.Trim(),
                Description = helpline.Description.Trim(),
                Availability = helpline.Availability.Trim(),
                DisplayOrder = helpline.DisplayOrder,
                ShowInQuickBar = helpline.ShowInQuickBar,
                IsActive = helpline.IsActive
            });
        }
        else
        {
            var existing = await db.Helplines.FirstOrDefaultAsync(h => h.Id == helpline.Id)
                ?? throw new InvalidOperationException("Helpline not found.");
            existing.Name = helpline.Name.Trim();
            existing.PhoneNumber = helpline.PhoneNumber.Trim();
            existing.Category = helpline.Category.Trim();
            existing.Description = helpline.Description.Trim();
            existing.Availability = helpline.Availability.Trim();
            existing.DisplayOrder = helpline.DisplayOrder;
            existing.ShowInQuickBar = helpline.ShowInQuickBar;
            existing.IsActive = helpline.IsActive;
        }

        await db.SaveChangesAsync();
        cache.Remove(CacheKeys.ActiveHelplinesAll);
        cache.Remove(CacheKeys.ActiveHelplinesQuick);
    }

    public async Task DeleteHelplineAsync(int id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var existing = await db.Helplines.FirstOrDefaultAsync(h => h.Id == id);
        if (existing is not null)
        {
            db.Helplines.Remove(existing);
            await db.SaveChangesAsync();
            cache.Remove(CacheKeys.ActiveHelplinesAll);
            cache.Remove(CacheKeys.ActiveHelplinesQuick);
        }
    }

    public async Task<List<StaffUserSummary>> GetStaffUsersAsync()
    {
        var admins = await userManager.GetUsersInRoleAsync(AppRoles.Admin);
        var officers = await userManager.GetUsersInRoleAsync(AppRoles.Officer);

        await using var db = await dbFactory.CreateDbContextAsync();
        var counts = await db.Complaints
            .Where(c => c.AssignedOfficerId != null)
            .GroupBy(c => c.AssignedOfficerId!)
            .Select(g => new { OfficerId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.OfficerId, x => x.Count);

        var list = new List<StaffUserSummary>();
        foreach (var u in admins)
        {
            list.Add(new StaffUserSummary(
                u.Id, u.FullName, u.Email ?? "", u.PhoneNumber ?? "", u.AddressWard, AppRoles.Admin, u.IsActive,
                counts.GetValueOrDefault(u.Id)));
        }
        foreach (var u in officers)
        {
            if (list.Any(x => x.Id == u.Id)) continue;
            list.Add(new StaffUserSummary(
                u.Id, u.FullName, u.Email ?? "", u.PhoneNumber ?? "", u.AddressWard, AppRoles.Officer, u.IsActive,
                counts.GetValueOrDefault(u.Id)));
        }

        return list.OrderBy(x => x.Role).ThenBy(x => x.FullName).ToList();
    }

    public async Task<List<ApplicationUser>> GetAssignableOfficersAsync()
    {
        var officers = await userManager.GetUsersInRoleAsync(AppRoles.Officer);
        var admins = await userManager.GetUsersInRoleAsync(AppRoles.Admin);
        return officers.Concat(admins)
            .Where(u => u.IsActive)
            .DistinctBy(u => u.Id)
            .OrderBy(u => u.FullName)
            .ToList();
    }

    public async Task<(bool Succeeded, string? Error)> CreateStaffUserAsync(
        string fullName,
        string email,
        string phone,
        string wardOffice,
        string password,
        string role)
    {
        if (role != AppRoles.Officer && role != AppRoles.Admin)
            return (false, "Invalid staff role selected.");

        var normalizedEmail = email.Trim();
        var existing = await userManager.FindByEmailAsync(normalizedEmail);
        if (existing is not null)
            return (false, "An account with this email already exists.");

        var user = new ApplicationUser
        {
            UserName = normalizedEmail,
            Email = normalizedEmail,
            EmailConfirmed = true,
            FullName = fullName.Trim(),
            PhoneNumber = phone.Trim(),
            AddressWard = wardOffice.Trim(),
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

        var createResult = await userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
            return (false, string.Join(" ", createResult.Errors.Select(e => e.Description)));

        await userManager.AddToRoleAsync(user, role);
        return (true, null);
    }

    public async Task ToggleStaffActiveAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null) return;
        user.IsActive = !user.IsActive;
        await userManager.UpdateAsync(user);
    }
}
