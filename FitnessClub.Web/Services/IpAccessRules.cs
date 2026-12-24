
using System.Net;

namespace FitnessClub.Web.Services;

public static class IpAccessRules
{
    public static string? NormalizeIp(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return null;

        if (!IPAddress.TryParse(address, out var ip))
            return null;

        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();

        if (IPAddress.IsLoopback(ip))
            ip = IPAddress.Loopback;

        return ip.ToString();
    }

    public static bool IsAllowed(
        string? remoteIp,
        string? configuredIp,
        string? role,
        DateTime? expiresAt,
        DateTime utcNow)
    {
        var normalizedRemote = NormalizeIp(remoteIp);
        var normalizedConfigured = NormalizeIp(configuredIp);

        if (normalizedRemote == null ||
            normalizedConfigured == null)
            return false;

        if (normalizedRemote != normalizedConfigured)
            return false;

        if (role != "Администратор")
            return false;

        if (expiresAt.HasValue && expiresAt.Value <= utcNow)
            return false;

        return true;
    }
}
