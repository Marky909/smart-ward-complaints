using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartWard.Models;

namespace SmartWard.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();

        foreach (var role in new[] { AppRoles.Citizen, AppRoles.Officer, AppRoles.Admin })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        await using var db = await dbFactory.CreateDbContextAsync();

        if (!await db.ComplaintCategories.AnyAsync())
        {
            db.ComplaintCategories.AddRange(
                new ComplaintCategory { Name = "Road & Construction", Description = "Damaged roads, potholes, disrupted construction sites, unsafe excavations.", DisplayOrder = 1 },
                new ComplaintCategory { Name = "Water & Drainage", Description = "Water supply leaks, blocked drains, sewage overflow, waterlogging.", DisplayOrder = 2 },
                new ComplaintCategory { Name = "Sanitation & Waste", Description = "Uncollected garbage, illegal dumping, public cleanliness issues.", DisplayOrder = 3 },
                new ComplaintCategory { Name = "Negligence / Public Safety", Description = "Unsafe buildings, open manholes, hazardous public negligence.", DisplayOrder = 4 },
                new ComplaintCategory { Name = "Women & Child Support", Description = "Gender-based discrimination, domestic violence, child protection concerns.", DisplayOrder = 5 },
                new ComplaintCategory { Name = "Public Service Delay", Description = "Delays in ward services, unanswered applications, staff misconduct.", DisplayOrder = 6 },
                new ComplaintCategory { Name = "Electricity & Streetlight", Description = "Broken streetlights, hanging cables, frequent unscheduled outages.", DisplayOrder = 7 },
                new ComplaintCategory { Name = "Other", Description = "Any other civic concern or citizen grievance.", DisplayOrder = 8 }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.Helplines.AnyAsync())
        {
            db.Helplines.AddRange(
                new Helpline { Name = "Nepal Police", PhoneNumber = "100", Category = "Emergency", Description = "Crime, accidents, and immediate danger.", Availability = "24/7 Toll-Free", DisplayOrder = 1, ShowInQuickBar = true },
                new Helpline { Name = "Fire Brigade", PhoneNumber = "101", Category = "Emergency", Description = "Fire emergencies and urgent rescue services.", Availability = "24/7 Toll-Free", DisplayOrder = 2, ShowInQuickBar = true },
                new Helpline { Name = "Ambulance Support", PhoneNumber = "102", Category = "Emergency", Description = "Emergency medical ambulance dispatch.", Availability = "24/7 Toll-Free", DisplayOrder = 3, ShowInQuickBar = true },
                new Helpline { Name = "Child Helpline", PhoneNumber = "1098", Category = "Women & Child", Description = "Child protection, abuse, exploitation, and rescue support.", Availability = "24/7 Toll-Free", DisplayOrder = 4, ShowInQuickBar = true },
                new Helpline { Name = "Women / GBV Helpline", PhoneNumber = "1145", Category = "Women & Child", Description = "National Women Commission — domestic violence & gender-based discrimination.", Availability = "24/7 Toll-Free", DisplayOrder = 5, ShowInQuickBar = true },
                new Helpline { Name = "Hello Sarkar", PhoneNumber = "1111", Category = "Government", Description = "Prime Minister's Office public grievance and feedback desk.", Availability = "24/7 Toll-Free", DisplayOrder = 6, ShowInQuickBar = true },
                new Helpline { Name = "Traffic Police", PhoneNumber = "103", Category = "Emergency", Description = "Road accidents, traffic obstruction, and road safety.", Availability = "24/7 Toll-Free", DisplayOrder = 7, ShowInQuickBar = false },
                new Helpline { Name = "Missing Child Response", PhoneNumber = "104", Category = "Women & Child", Description = "Report missing or found children immediately.", Availability = "24/7 Toll-Free", DisplayOrder = 8, ShowInQuickBar = false },
                new Helpline { Name = "Natural Disaster Helpline", PhoneNumber = "1234", Category = "Emergency", Description = "Floods, landslides, earthquakes, and disaster response.", Availability = "24/7 Toll-Free", DisplayOrder = 9, ShowInQuickBar = false },
                new Helpline { Name = "Armed Police Force (APF)", PhoneNumber = "1114", Category = "Emergency", Description = "Disaster rescue, security, and emergency assistance.", Availability = "24/7 Toll-Free", DisplayOrder = 10, ShowInQuickBar = false },
                new Helpline { Name = "Tourist Police", PhoneNumber = "1144", Category = "Public Support", Description = "Safety assistance and complaints for tourists.", Availability = "24/7 Toll-Free", DisplayOrder = 11, ShowInQuickBar = false }
            );
            await db.SaveChangesAsync();
        }

        var adminEmail = configuration["SeedAdmin:Email"];
        var adminPassword = configuration["SeedAdmin:Password"];
        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            var existingAdmin = await userManager.FindByEmailAsync(adminEmail);
            if (existingAdmin is null)
            {
                var admin = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    EmailConfirmed = true,
                    FullName = "Ward Portal Administrator",
                    PhoneNumber = "9800000000",
                    AddressWard = "Municipal Ward Office",
                    IsActive = true
                };

                var result = await userManager.CreateAsync(admin, adminPassword);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(admin, AppRoles.Admin);
                    logger.LogInformation("Seeded initial Admin account: {Email}", adminEmail);
                }
                else
                {
                    logger.LogWarning("Failed to seed initial Admin account: {Errors}",
                        string.Join("; ", result.Errors.Select(e => e.Description)));
                }
            }
        }
    }
}
