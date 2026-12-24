
using System.Net;
using FitnessClub.Web.Data;
using FitnessClub.Web.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessClub.Web.Pages;

public class IndexModel : PageModel
{
    private readonly ApplicationDbContext _context;

    public IndexModel(ApplicationDbContext context)
    {
        _context = context;
    }

    public bool IsAdmin { get; set; }
    public bool IsClient { get; set; }

    public string ClientName { get; set; } = string.Empty;

    public Membership? ClientMembership { get; set; }

    public int TotalClients { get; set; }
    public int TotalMemberships { get; set; }
    public int TotalVisits { get; set; }
    public int ActiveMemberships { get; set; }

    public List<AuditLog> RecentLogs { get; set; } = new();

    public async Task OnGetAsync()
    {
        var remoteIp = HttpContext.Connection.RemoteIpAddress;

        if (remoteIp == null)
            return;

        if (remoteIp.IsIPv4MappedToIPv6)
            remoteIp = remoteIp.MapToIPv4();

        if (IPAddress.IsLoopback(remoteIp))
            remoteIp = IPAddress.Loopback;

        var currentIp = remoteIp.ToString();

        var access = await _context.IpAccesses
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.IpAddress == currentIp &&
                (x.ExpiresAt == null || x.ExpiresAt > DateTime.UtcNow));

        if (access == null)
            return;

        // Администратор
        if (access.Role == "Администратор")
        {
            IsAdmin = true;

            var today = DateOnly.FromDateTime(DateTime.Today);

            TotalClients = await _context.Clients.CountAsync();

            TotalMemberships = await _context.Memberships.CountAsync();

            TotalVisits = await _context.Visits.CountAsync();

            ActiveMemberships = await _context.Memberships
                .CountAsync(m =>
                    m.StartDate <= today &&
                    m.EndDate >= today &&
                    (m.RemainingVisits == null || m.RemainingVisits > 0));

            RecentLogs = await _context.AuditLogs
                .AsNoTracking()
                .OrderByDescending(log => log.CreatedAt)
                .Take(5)
                .ToListAsync();

            return;
        }

        // Клиент
        if (access.Role == "Клиент" && access.ClientId.HasValue)
        {
            IsClient = true;

            var client = await _context.Clients
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == access.ClientId.Value);

            if (client == null)
                return;

            ClientName = client.FullName;

            var today = DateOnly.FromDateTime(DateTime.Today);

            ClientMembership = await _context.Memberships
                .AsNoTracking()
                .Where(m => m.ClientId == client.Id)
                .OrderByDescending(m =>
                    m.StartDate <= today && m.EndDate >= today &&
                    (m.RemainingVisits == null || m.RemainingVisits > 0))
                .ThenByDescending(m => m.EndDate)
                .FirstOrDefaultAsync();
        }
    }
}
