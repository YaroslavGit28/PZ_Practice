using System.ComponentModel.DataAnnotations;

namespace FitnessClub.Web.Models;

public class Visit
{
    public int Id { get; set; }

    public int ExternalId { get; set; }

    public int MembershipId { get; set; }

    public Membership? Membership { get; set; }

    public DateOnly VisitDate { get; set; }

    public TimeOnly VisitTime { get; set; }

    [Required]
    [MaxLength(100)]
    public string Zone { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string Status { get; set; } = string.Empty;
}