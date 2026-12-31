using System.ComponentModel.DataAnnotations;

namespace SmartWard.Models;

public class ComplaintMessage
{
    public int Id { get; set; }

    public int ComplaintId { get; set; }
    public Complaint? Complaint { get; set; }

    [Required]
    public string SenderId { get; set; } = string.Empty;
    public ApplicationUser? Sender { get; set; }

    [Required]
    [MaxLength(30)]
    public string SenderRole { get; set; } = AppRoles.Citizen;

    [Required]
    [MaxLength(3000)]
    public string Body { get; set; } = string.Empty;

    public int? ProgressSnapshot { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
