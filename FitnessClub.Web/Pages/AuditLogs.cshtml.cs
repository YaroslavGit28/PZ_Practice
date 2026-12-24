
using System.Net;
using FitnessClub.Web.Data;
using FitnessClub.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessClub.Web.Pages;

public class AuditLogsModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public AuditLogsModel(ApplicationDbContext db)
    {
        _db = db;
    }

    public List<AuditLog> Logs { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? IpFilter { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? StatusFilter { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var ip = HttpContext.Connection.RemoteIpAddress;

        if (ip == null)
            return StatusCode(403);

        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();

        if (IPAddress.IsLoopback(ip))
            ip = IPAddress.Loopback;

        var currentIp = ip.ToString();

        var isAdmin = await _db.IpAccesses.AnyAsync(x =>
            x.IpAddress == currentIp &&
            x.Role == "Администратор" &&
            (x.ExpiresAt == null || x.ExpiresAt > DateTime.UtcNow));

        if (!isAdmin)
            return StatusCode(403);

        var query = _db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(IpFilter))
        {
            query = query.Where(x =>
                x.IpAddress.Contains(IpFilter));
        }

        if (!string.IsNullOrWhiteSpace(StatusFilter))
        {
            query = query.Where(x =>
                x.Result == StatusFilter);
        }

        Logs = await query
            .OrderByDescending(x => x.CreatedAt)
            .Take(500)
            .ToListAsync();

        return Page();
    }
}
