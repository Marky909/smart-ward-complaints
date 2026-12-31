using System.ComponentModel.DataAnnotations;

namespace SmartWard.Models;

public class Helpline
{
    public int Id { get; set; }

    [Required]
    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(40)]
    public string PhoneNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(60)]
    public string Category { get; set; } = "Emergency";

    [MaxLength(300)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(80)]
    public string Availability { get; set; } = "24/7 Toll-Free";

    public int DisplayOrder { get; set; }

    public bool ShowInQuickBar { get; set; }

    public bool IsActive { get; set; } = true;
}
