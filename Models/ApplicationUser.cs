using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace SmartWard.Models;

public class ApplicationUser : IdentityUser
{
    [Required]
    [MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string AddressWard { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Complaint> SubmittedComplaints { get; set; } = [];
    public ICollection<Complaint> AssignedComplaints { get; set; } = [];
}
