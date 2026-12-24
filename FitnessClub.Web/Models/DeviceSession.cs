
using System.ComponentModel.DataAnnotations;

namespace FitnessClub.Web.Models;

public class DeviceSession
{
    public int Id { get; set; }

    // Клиент, которому принадлежит устройство
    public int ClientId { get; set; }
    public Client? Client { get; set; }

    // Хеш уникального токена устройства
    [Required]
    [MaxLength(64)]
    public string TokenHash { get; set; } = string.Empty;

    // Текущий IP устройства
    [Required]
    [MaxLength(45)]
    public string CurrentIp { get; set; } = string.Empty;

    // Название устройства
    [MaxLength(100)]
    public string? Device { get; set; }

    // Дата создания сессии
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Последняя активность
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;

    // Окончание действия сессии
    public DateTime ExpiresAt { get; set; }

    // Признак принудительного завершения
    public bool IsRevoked { get; set; } = false;
}
