
using System.ComponentModel.DataAnnotations;

namespace FitnessClub.Web.Models;

public class IpAccess
{
    public int Id { get; set; }

    [Required]
    [MaxLength(45)]
    public string IpAddress { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string Role { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? Device { get; set; }

    [MaxLength(300)]
    public string? Comment { get; set; }

    public int? TtlHours { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Клиент, которому принадлежит этот IP
    public int? ClientId { get; set; }

    public Client? Client { get; set; }
}
