
using System.Net;
using System.Data;
using FitnessClub.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessClub.Web.Pages;

public class AnalyticsModel : PageModel
{
    private readonly ApplicationDbContext _context;

    public AnalyticsModel(ApplicationDbContext context)
    {
        _context = context;
    }

    public List<AnalyticsRow> Revenue { get; set; } = new();

    public List<AnalyticsRow> Occupancy { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await IsAdministratorAsync())
            return StatusCode(403);

        await LoadAnalyticsAsync();

        return Page();
    }

    private async Task<bool> IsAdministratorAsync()
    {
        var remoteIp = HttpContext.Connection.RemoteIpAddress;

        if (remoteIp == null)
            return false;

        if (remoteIp.IsIPv4MappedToIPv6)
            remoteIp = remoteIp.MapToIPv4();

        if (IPAddress.IsLoopback(remoteIp))
            remoteIp = IPAddress.Loopback;

        var access = await _context.IpAccesses
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.IpAddress == remoteIp.ToString());

        return access != null
            && access.Role == "Администратор"
            && (!access.ExpiresAt.HasValue
                || access.ExpiresAt.Value > DateTime.UtcNow);
    }

    private async Task LoadAnalyticsAsync()
    {
        const string sql = """
            SELECT
                "MetricType",
                "PeriodLabel",
                "TotalAmount",
                "TotalCount"
            FROM
            (
                SELECT
                    1 AS "SortGroup",
                    (
                        EXTRACT(YEAR FROM DATE_TRUNC('month', "StartDate")) * 100
                        + EXTRACT(MONTH FROM DATE_TRUNC('month', "StartDate"))
                    )::integer AS "SortKey",
                    'Выручка' AS "MetricType",
                    TO_CHAR(DATE_TRUNC('month', "StartDate"), 'MM.YYYY') AS "PeriodLabel",
                    SUM("Price")::numeric AS "TotalAmount",
                    COUNT(*)::bigint AS "TotalCount"
                FROM "Memberships"
                GROUP BY DATE_TRUNC('month', "StartDate")

                UNION ALL

                SELECT
                    2 AS "SortGroup",
                    EXTRACT(ISODOW FROM "VisitDate")::integer AS "SortKey",
                    'Посещения' AS "MetricType",
                    CASE EXTRACT(ISODOW FROM "VisitDate")::integer
                        WHEN 1 THEN 'Понедельник'
                        WHEN 2 THEN 'Вторник'
                        WHEN 3 THEN 'Среда'
                        WHEN 4 THEN 'Четверг'
                        WHEN 5 THEN 'Пятница'
                        WHEN 6 THEN 'Суббота'
                        WHEN 7 THEN 'Воскресенье'
                    END AS "PeriodLabel",
                    COUNT(*)::numeric AS "TotalAmount",
                    COUNT(*)::bigint AS "TotalCount"
                FROM "Visits"
                WHERE "Status" = 'Прошёл'
                GROUP BY EXTRACT(ISODOW FROM "VisitDate")
            ) AS report
            ORDER BY "SortGroup", "SortKey";
            """;

        var connection = _context.Database.GetDbConnection();

        var wasClosed = connection.State == ConnectionState.Closed;

        if (wasClosed)
            await connection.OpenAsync();

        try
        {
            await using var command = connection.CreateCommand();

            command.CommandText = sql;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var row = new AnalyticsRow
                {
                    MetricType = reader.GetString(0),
                    PeriodLabel = reader.GetString(1),
                    TotalAmount = reader.GetDecimal(2),
                    TotalCount = reader.GetInt64(3)
                };

                if (row.MetricType == "Выручка")
                {
                    Revenue.Add(row);
                }
                else if (row.MetricType == "Посещения")
                {
                    Occupancy.Add(row);
                }
            }
        }
        finally
        {
            if (wasClosed)
                await connection.CloseAsync();
        }
    }

    public class AnalyticsRow
    {
        public string MetricType { get; set; } = "";

        public string PeriodLabel { get; set; } = "";

        public decimal TotalAmount { get; set; }

        public long TotalCount { get; set; }
    }
}
