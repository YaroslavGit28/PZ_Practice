
using System.ComponentModel.DataAnnotations;
using System.Net;
using FitnessClub.Web.Data;
using FitnessClub.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace FitnessClub.Web.Pages;

public class IpAccessModel : PageModel
{
    private readonly ApplicationDbContext _context;

    public IpAccessModel(ApplicationDbContext context)
    {
        _context = context;
    }

    public List<IpAccess> AccessList { get; set; } = new();
    public List<SelectListItem> Clients { get; set; } = new();

    public string? Message { get; set; }
    public string? CurrentIp { get; set; }

    [BindProperty]
    [Required(ErrorMessage = "Введите IP-адрес.")]
    public string NewIpAddress { get; set; } = "";

    [BindProperty]
    [Required(ErrorMessage = "Выберите роль.")]
    public string NewRole { get; set; } = "Клиент";

    [BindProperty]
    public int? NewClientId { get; set; }

    [BindProperty]
    public string? NewDevice { get; set; }

    [BindProperty]
    public string? NewComment { get; set; }

    [BindProperty]
    [Range(1, 8760, ErrorMessage = "TTL должен быть от 1 до 8760 часов.")]
    public int? NewTtlHours { get; set; } = 24;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await IsAdministratorAsync())
            return StatusCode(403);

        await LoadDataAsync();
        return Page();
    }

    // Добавление или обновление IP
    public async Task<IActionResult> OnPostAddAsync()
    {
        if (!await IsAdministratorAsync())
            return StatusCode(403);

        var allowedRoles = new[]
        {
            "Администратор",
            "Клиент",
            "Запрещён"
        };

        if (!allowedRoles.Contains(NewRole))
        {
            ModelState.AddModelError(
                nameof(NewRole),
                "Недопустимая роль."
            );
        }

        if (!IPAddress.TryParse(NewIpAddress, out var parsedIp))
        {
            ModelState.AddModelError(
                nameof(NewIpAddress),
                "Некорректный IP-адрес."
            );
        }
        else
        {
            if (parsedIp.IsIPv4MappedToIPv6)
                parsedIp = parsedIp.MapToIPv4();

            NewIpAddress = parsedIp.ToString();
        }

        if (NewRole == "Клиент")
        {
            if (!NewClientId.HasValue ||
                !await _context.Clients.AnyAsync(
                    x => x.Id == NewClientId.Value))
            {
                ModelState.AddModelError(
                    nameof(NewClientId),
                    "Выберите существующего клиента."
                );
            }
        }
        else
        {
            NewClientId = null;
        }

        if (!ModelState.IsValid)
        {
            await LoadDataAsync();
            return Page();
        }

        var existing = await _context.IpAccesses
            .FirstOrDefaultAsync(x => x.IpAddress == NewIpAddress);

        var expiresAt = NewTtlHours.HasValue
            ? DateTime.UtcNow.AddHours(NewTtlHours.Value)
            : (DateTime?)null;

        if (existing == null)
        {
            _context.IpAccesses.Add(new IpAccess
            {
                IpAddress = NewIpAddress,
                Role = NewRole,
                ClientId = NewClientId,
                Device = NewDevice,
                Comment = NewComment,
                TtlHours = NewTtlHours,
                ExpiresAt = expiresAt,
                CreatedAt = DateTime.UtcNow
            });
        }
        else
        {
            existing.Role = NewRole;
            existing.ClientId = NewClientId;
            existing.Device = NewDevice;
            existing.Comment = NewComment;
            existing.TtlHours = NewTtlHours;
            existing.ExpiresAt = expiresAt;
        }

        await _context.SaveChangesAsync();

        TempData["IpMessage"] =
            "Настройки IP-доступа сохранены.";

        return RedirectToPage();
    }

    // Удаление IP
    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (!await IsAdministratorAsync())
            return StatusCode(403);

        var access = await _context.IpAccesses
            .FirstOrDefaultAsync(x => x.Id == id);

        if (access == null)
        {
            TempData["IpMessage"] = "IP-адрес не найден.";
            return RedirectToPage();
        }

        var remoteIp = GetNormalizedRemoteIp();

        // Запрещаем удалять собственный административный IP.
        if (remoteIp != null &&
            access.IpAddress == remoteIp &&
            access.Role == "Администратор")
        {
            TempData["IpMessage"] =
                "Нельзя удалить собственный административный IP.";

            return RedirectToPage();
        }

        // Не позволяем удалить последнего действующего администратора.
        if (access.Role == "Администратор" &&
            (access.ExpiresAt == null ||
             access.ExpiresAt > DateTime.UtcNow))
        {
            var activeAdmins = await _context.IpAccesses
                .CountAsync(x =>
                    x.Role == "Администратор" &&
                    (x.ExpiresAt == null ||
                     x.ExpiresAt > DateTime.UtcNow));

            if (activeAdmins <= 1)
            {
                TempData["IpMessage"] =
                    "Нельзя удалить последнего действующего администратора.";

                return RedirectToPage();
            }
        }

        _context.IpAccesses.Remove(access);
        await _context.SaveChangesAsync();

        TempData["IpMessage"] = "IP-адрес удалён.";

        return RedirectToPage();
    }

    private async Task<bool> IsAdministratorAsync()
    {
        var ip = GetNormalizedRemoteIp();

        if (ip == null)
            return false;

        CurrentIp = ip;

        return await _context.IpAccesses
            .AnyAsync(x =>
                x.IpAddress == ip &&
                x.Role == "Администратор" &&
                (x.ExpiresAt == null ||
                 x.ExpiresAt > DateTime.UtcNow));
    }

    private string? GetNormalizedRemoteIp()
    {
        var remoteIp = HttpContext.Connection.RemoteIpAddress;

        if (remoteIp == null)
            return null;

        if (remoteIp.IsIPv4MappedToIPv6)
            remoteIp = remoteIp.MapToIPv4();

        if (IPAddress.IsLoopback(remoteIp))
            remoteIp = IPAddress.Loopback;

        return remoteIp.ToString();
    }

    private async Task LoadDataAsync()
    {
        AccessList = await _context.IpAccesses
            .Include(x => x.Client)
            .OrderBy(x => x.Role)
            .ThenBy(x => x.IpAddress)
            .ToListAsync();

        Clients = await _context.Clients
            .OrderBy(x => x.FullName)
            .Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = x.FullName
            })
            .ToListAsync();

        Message = TempData["IpMessage"]?.ToString();
    }
}
