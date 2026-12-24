
using System.Net;
using FitnessClub.Web.Data;
using FitnessClub.Web.Models;

namespace FitnessClub.Web.Services;

public class AuditMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AuditMiddleware> _logger;

    public AuditMiddleware(
        RequestDelegate next,
        ILogger<AuditMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(
        HttpContext context,
        ApplicationDbContext dbContext)
    {
        var ipAddress = GetClientIp(context);
        var action = $"{context.Request.Method} {context.Request.Path}";
        var statusCode = 500;

        try
        {
            await _next(context);
            statusCode = context.Response.StatusCode;
        }
        catch
        {
            statusCode = 500;
            throw;
        }
        finally
        {
            try
            {
                dbContext.AuditLogs.Add(new AuditLog
                {
                    IpAddress = ipAddress,
                    Action = action,
                    Result = statusCode.ToString(),
                    CreatedAt = DateTime.UtcNow
                });

                await dbContext.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // Ошибка аудита не должна ломать основной запрос.
                _logger.LogError(ex, "Не удалось записать событие в журнал аудита.");
            }
        }
    }

    private static string GetClientIp(HttpContext context)
    {
        var ip = context.Connection.RemoteIpAddress;

        if (ip == null)
            return "Неизвестен";

        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();

        if (IPAddress.IsLoopback(ip))
            ip = IPAddress.Loopback;

        return ip.ToString();
    }
}
