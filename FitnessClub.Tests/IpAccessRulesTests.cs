
using FitnessClub.Web.Services;

namespace FitnessClub.Tests;

public class IpAccessRulesTests
{
    private readonly DateTime _now =
        new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void NormalizeIp_ValidIpv4_ReturnsSameAddress()
    {
        var result = IpAccessRules.NormalizeIp("192.168.1.24");

        Assert.Equal("192.168.1.24", result);
    }

    [Fact]
    public void NormalizeIp_Loopback_ReturnsIpv4Loopback()
    {
        var result = IpAccessRules.NormalizeIp("::1");

        Assert.Equal("127.0.0.1", result);
    }

    [Fact]
    public void NormalizeIp_InvalidAddress_ReturnsNull()
    {
        var result = IpAccessRules.NormalizeIp("999.999.999.999");

        Assert.Null(result);
    }

    [Fact]
    public void IsAllowed_ValidAdministratorIp_ReturnsTrue()
    {
        var result = IpAccessRules.IsAllowed(
            "127.0.0.1",
            "127.0.0.1",
            "Администратор",
            null,
            _now
        );

        Assert.True(result);
    }

    [Fact]
    public void IsAllowed_ClientRole_ReturnsFalse()
    {
        var result = IpAccessRules.IsAllowed(
            "192.168.1.24",
            "192.168.1.24",
            "Клиент",
            null,
            _now
        );

        Assert.False(result);
    }

    [Fact]
    public void IsAllowed_ExpiredAccess_ReturnsFalse()
    {
        var result = IpAccessRules.IsAllowed(
            "127.0.0.1",
            "127.0.0.1",
            "Администратор",
            _now.AddHours(-1),
            _now
        );

        Assert.False(result);
    }

    [Fact]
    public void IsAllowed_DifferentIp_ReturnsFalse()
    {
        var result = IpAccessRules.IsAllowed(
            "192.168.1.24",
            "192.168.1.25",
            "Администратор",
            null,
            _now
        );

        Assert.False(result);
    }
}
