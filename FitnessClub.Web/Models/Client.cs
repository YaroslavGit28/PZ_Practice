using System.ComponentModel.DataAnnotations;

namespace FitnessClub.Web.Models;

public class Client
{
    public int Id { get; set; }

    [Required]
    [MaxLength(30)]
    public string ExternalId { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? Phone { get; set; }

    public DateOnly? BirthDate { get; set; }

    public DateOnly RegistrationDate { get; set; }

    public ICollection<Membership> Memberships { get; set; }
        = new List<Membership>();
}