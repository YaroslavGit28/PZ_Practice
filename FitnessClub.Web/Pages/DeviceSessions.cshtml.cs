
using System.Net;
using FitnessClub.Web.Data;
using FitnessClub.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessClub.Web.Pages;

public class DeviceSessionsModel : PageModel
{
    private readonly ApplicationDbContext _context;

    public DeviceSessionsModel(ApplicationDbContext context)
    {
        _context = context;
    }

    public List<DeviceSession> Sessions { get; set; } = new();

    public string? CurrentIp { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await IsAdministratorAsync())
            return StatusCode(403);

        Sessions = await _context.DeviceSessions
            .Include(s => s.Client)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();

        return Page();
    }

    public async Task<IActionResult> OnPostRevokeAsync(int sessionId)
    {
        if (!await IsAdministratorAsync())
            return StatusCode(403);

        var session = await _context.DeviceSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId);

        if (session == null)
        {
            TempData["SessionMessage"] = "Сессия не найдена.";
            return RedirectToPage();
        }

        if (session.IsRevoked)
        {
            TempData["SessionMessage"] = "Эта сессия уже отозвана.";
            return RedirectToPage();
        }

        session.IsRevoked = true;
        await _context.SaveChangesAsync();

        TempData["SessionMessage"] =
            $"Доступ устройства отозван. ID сессии: {session.Id}.";

        return RedirectToPage();
    }

    private async Task<bool> IsAdministratorAsync()
    {
        var ip = HttpContext.Connection.RemoteIpAddress;

        if (ip == null)
            return false;

        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();

        if (IPAddress.IsLoopback(ip))
            ip = IPAddress.Loopback;

        CurrentIp = ip.ToString();

        var access = await _context.IpAccesses
            .FirstOrDefaultAsync(x => x.IpAddress == CurrentIp);

        return access != null
            && access.Role == "Администратор"
            && (!access.ExpiresAt.HasValue
                || access.ExpiresAt.Value > DateTime.UtcNow);
    }
}
