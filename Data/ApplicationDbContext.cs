using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SmartWard.Models;

namespace SmartWard.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<ComplaintCategory> ComplaintCategories => Set<ComplaintCategory>();
    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<ComplaintAttachment> ComplaintAttachments => Set<ComplaintAttachment>();
    public DbSet<ComplaintMessage> ComplaintMessages => Set<ComplaintMessage>();
    public DbSet<Helpline> Helplines => Set<Helpline>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ComplaintCategory>(entity =>
        {
            entity.HasIndex(c => c.Name).IsUnique();
            entity.HasIndex(c => c.DisplayOrder);
        });

        builder.Entity<Complaint>(entity =>
        {
            entity.HasIndex(c => c.TrackingCode).IsUnique();
            entity.HasIndex(c => c.CitizenId);
            entity.HasIndex(c => c.AssignedOfficerId);
            entity.HasIndex(c => c.CategoryId);
            entity.HasIndex(c => c.ProgressPercent);
            entity.HasIndex(c => c.CreatedAt);

            entity.HasOne(c => c.Citizen)
                .WithMany(u => u.SubmittedComplaints)
                .HasForeignKey(c => c.CitizenId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.AssignedOfficer)
                .WithMany(u => u.AssignedComplaints)
                .HasForeignKey(c => c.AssignedOfficerId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(c => c.Category)
                .WithMany(cat => cat.Complaints)
                .HasForeignKey(c => c.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ComplaintAttachment>(entity =>
        {
            entity.HasIndex(a => a.ComplaintId);
            entity.HasOne(a => a.Complaint)
                .WithMany(c => c.Attachments)
                .HasForeignKey(a => a.ComplaintId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ComplaintMessage>(entity =>
        {
            entity.HasIndex(m => m.ComplaintId);
            entity.HasIndex(m => m.CreatedAt);

            entity.HasOne(m => m.Complaint)
                .WithMany(c => c.Messages)
                .HasForeignKey(m => m.ComplaintId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(m => m.Sender)
                .WithMany()
                .HasForeignKey(m => m.SenderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Helpline>(entity =>
        {
            entity.HasIndex(h => h.DisplayOrder);
            entity.HasIndex(h => h.Category);
        });
    }
}
