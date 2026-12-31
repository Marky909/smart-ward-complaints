using System.ComponentModel.DataAnnotations;

namespace SmartWard.Models;

public class Complaint
{
    public int Id { get; set; }

    [Required]
    [MaxLength(30)]
    public string TrackingCode { get; set; } = string.Empty;

    [Required]
    public string CitizenId { get; set; } = string.Empty;
    public ApplicationUser? Citizen { get; set; }

    public string? AssignedOfficerId { get; set; }
    public ApplicationUser? AssignedOfficer { get; set; }

    public int CategoryId { get; set; }
    public ComplaintCategory? Category { get; set; }

    [Required]
    [MaxLength(160)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(4000)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [MaxLength(250)]
    public string Location { get; set; } = string.Empty;

    public ComplaintUrgency Urgency { get; set; } = ComplaintUrgency.Normal;

    [Range(0, 100)]
    public int ProgressPercent { get; set; }

    [Required]
    [MaxLength(40)]
    public string StageLabel { get; set; } = "Submitted";

    public bool HasUnreadForCitizen { get; set; }
    public bool HasUnreadForStaff { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<ComplaintAttachment> Attachments { get; set; } = [];
    public ICollection<ComplaintMessage> Messages { get; set; } = [];
}
