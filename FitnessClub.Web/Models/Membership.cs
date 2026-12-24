using System.ComponentModel.DataAnnotations;

namespace FitnessClub.Web.Models;

public class Membership
{
    public int Id { get; set; }

    [Required]
    [MaxLength(30)]
    public string ExternalId { get; set; } = string.Empty;

    public int ClientId { get; set; }

    public Client? Client { get; set; }

    [Required]
    [MaxLength(100)]
    public string Type { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    public int? RemainingVisits { get; set; }

    public decimal Price { get; set; }

    public ICollection<Visit> Visits { get; set; }
        = new List<Visit>();
}