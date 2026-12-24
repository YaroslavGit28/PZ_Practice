
using System.Security.Cryptography;
using System.Text;
using FitnessClub.Web.Data;
using FitnessClub.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace FitnessClub.Web.Services;

public class DeviceSessionService
{
    private readonly ApplicationDbContext _context;

    private const string CookieName = "FitnessClubSession";

    public DeviceSessionService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task CreateSessionAsync(
        HttpContext httpContext,
        int clientId,
        string? device,
        int ttlHours = 24)
    {
        var tokenBytes = RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToBase64String(tokenBytes);

        var tokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(token))
        );

        var now = DateTime.UtcNow;
        var expiresAt = now.AddHours(ttlHours);

        var session = new DeviceSession
        {
            ClientId = clientId,
            TokenHash = tokenHash,
            CurrentIp = GetIpAddress(httpContext),
            Device = device,
            CreatedAt = now,
            LastActivityAt = now,
            ExpiresAt = expiresAt,
            IsRevoked = false
        };

        _context.DeviceSessions.Add(session);
        await _context.SaveChangesAsync();

        httpContext.Response.Cookies.Append(
            CookieName,
            token,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = httpContext.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Expires = expiresAt,
                IsEssential = true,
                Path = "/"
            }
        );
    }

    public async Task<DeviceSession?> ValidateSessionAsync(
        HttpContext httpContext)
    {
        if (!httpContext.Request.Cookies.TryGetValue(
                CookieName, out var token) ||
            string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var tokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(token))
        );

        var session = await _context.DeviceSessions
            .Include(s => s.Client)
            .FirstOrDefaultAsync(s => s.TokenHash == tokenHash);

        // Не удаляем cookie при отказе.
        // Это позволяет MyMembership определить,
        // что браузер предъявил недействительную сессию,
        // и запретить автоматическую повторную регистрацию.
        if (session == null ||
            session.IsRevoked ||
            session.ExpiresAt <= DateTime.UtcNow)
        {
            return null;
        }

        session.CurrentIp = GetIpAddress(httpContext);
        session.LastActivityAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return session;
    }

    public async Task RevokeSessionAsync(int sessionId)
    {
        var session = await _context.DeviceSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId);

        if (session == null || session.IsRevoked)
            return;

        session.IsRevoked = true;

        await _context.SaveChangesAsync();
    }

    private static string GetIpAddress(HttpContext httpContext)
    {
        var ip = httpContext.Connection.RemoteIpAddress;

        if (ip == null)
            return "Неизвестен";

        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();

        return ip.ToString();
    }
}
