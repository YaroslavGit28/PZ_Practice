
using ClosedXML.Excel;
using FitnessClub.Web.Data;
using FitnessClub.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FitnessClub.Tests;

public class ExcelImportServiceTests
{
    // 1. Проверка корректного импорта
    [Fact]
    public void Parse_ValidExcel_ImportsAllRecords()
    {
        using var stream = CreateExcel();
        using var db = CreateContext();

        var service = new ExcelImportService(db);
        var result = service.Parse(stream);

        Assert.Equal(1, result.ClientsImported);
        Assert.Equal(1, result.MembershipsImported);
        Assert.Equal(1, result.VisitsImported);
        Assert.Equal(0, result.TotalRejected);
        Assert.True(result.Success);
    }

    // 2. Проверка клиента без ФИО
    [Fact]
    public void Parse_ClientWithoutName_RejectsClient()
    {
        using var stream = CreateExcel(workbook =>
        {
            workbook.Worksheet("Клиенты").Cell(5, 3).Value = "";
        });

        using var db = CreateContext();
        var service = new ExcelImportService(db);

        var result = service.Parse(stream);

        Assert.Equal(0, result.ClientsImported);
        Assert.Equal(1, result.ClientsRejected);
        Assert.Contains(result.Errors, e => e.Contains("ФИО"));
    }

    // 3. Проверка даты окончания абонемента
    [Fact]
    public void Parse_EndDateEarlierThanStartDate_RejectsMembership()
    {
        using var stream = CreateExcel(workbook =>
        {
            var sheet = workbook.Worksheet("Абонементы");
            sheet.Cell(5, 5).Value = "2026-12-20";
            sheet.Cell(5, 6).Value = "2026-12-10";
        });

        using var db = CreateContext();
        var service = new ExcelImportService(db);

        var result = service.Parse(stream);

        Assert.Equal(0, result.MembershipsImported);
        Assert.Equal(1, result.MembershipsRejected);
        Assert.Contains(result.Errors, e => e.Contains("раньше даты начала"));
    }

    // 4. Проверка отрицательного остатка посещений
    [Fact]
    public void Parse_NegativeRemainingVisits_RejectsMembership()
    {
        using var stream = CreateExcel(workbook =>
        {
            workbook.Worksheet("Абонементы")
                .Cell(5, 7).Value = -3;
        });

        using var db = CreateContext();
        var service = new ExcelImportService(db);

        var result = service.Parse(stream);

        Assert.Equal(1, result.MembershipsRejected);
        Assert.Contains(result.Errors, e => e.Contains("Отрицательный остаток"));
    }

    // 5. Проверка посещения в будущем
    [Fact]
    public void Parse_FutureVisit_RejectsVisit()
    {
        using var stream = CreateExcel(workbook =>
        {
            workbook.Worksheet("Посещения")
                .Cell(5, 4).Value =
                DateTime.Today.AddDays(10).ToString("yyyy-MM-dd");
        });

        using var db = CreateContext();
        var service = new ExcelImportService(db);

        var result = service.Parse(stream);

        Assert.Equal(0, result.VisitsImported);
        Assert.Equal(1, result.VisitsRejected);
        Assert.Contains(result.Errors, e => e.Contains("будущем"));
    }

    // 6. Проверка дублирования ID клиента
    [Fact]
    public void Parse_DuplicateClientId_RejectsDuplicate()
    {
        using var stream = CreateExcel(workbook =>
        {
            var sheet = workbook.Worksheet("Клиенты");

            sheet.Cell(6, 2).Value = "U-101";
            sheet.Cell(6, 3).Value = "Другой клиент";
            sheet.Cell(6, 4).Value = "+79990000000";
            sheet.Cell(6, 5).Value = "2000-01-01";
            sheet.Cell(6, 6).Value = "2026-12-01";
        });

        using var db = CreateContext();
        var service = new ExcelImportService(db);

        var result = service.Parse(stream);

        Assert.Equal(1, result.ClientsImported);
        Assert.Equal(1, result.ClientsRejected);
        Assert.Contains(result.Errors, e => e.Contains("Дублируется ID клиента"));
    }

    // 7. Интеграционный тест:
    // Excel -> парсер -> сохранение в SQLite
    [Fact]
    public async Task Import_ValidExcel_SavesRelatedRecordsToDatabase()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        using var stream = CreateExcel();

        var service = new ExcelImportService(db);

        var result = service.Parse(stream);
        await service.SaveAsync(result);

        Assert.Equal(1, await db.Clients.CountAsync());
        Assert.Equal(1, await db.Memberships.CountAsync());
        Assert.Equal(1, await db.Visits.CountAsync());

        var membership = await db.Memberships
            .Include(m => m.Client)
            .FirstAsync();

        Assert.Equal("U-101", membership.Client!.ExternalId);
        Assert.Equal("A-101", membership.ExternalId);

        var visit = await db.Visits.FirstAsync();

        Assert.Equal(membership.Id, visit.MembershipId);
        Assert.Equal(1001, visit.ExternalId);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        return new ApplicationDbContext(options);
    }

    private static MemoryStream CreateExcel(
        Action<XLWorkbook>? modify = null)
    {
        var workbook = new XLWorkbook();

        var clients = workbook.Worksheets.Add("Клиенты");
        var memberships = workbook.Worksheets.Add("Абонементы");
        var visits = workbook.Worksheets.Add("Посещения");

        // Клиент: строка 5
        clients.Cell(5, 2).Value = "U-101";
        clients.Cell(5, 3).Value = "Тестовый Клиент";
        clients.Cell(5, 4).Value = "+79990000001";
        clients.Cell(5, 5).Value = "2000-01-01";
        clients.Cell(5, 6).Value = "2026-12-01";

        // Абонемент: строка 5
        memberships.Cell(5, 2).Value = "A-101";
        memberships.Cell(5, 3).Value = "U-101";
        memberships.Cell(5, 4).Value = "8 визитов";
        memberships.Cell(5, 5).Value =
            DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd");
        memberships.Cell(5, 6).Value =
            DateTime.Today.AddDays(30).ToString("yyyy-MM-dd");
        memberships.Cell(5, 7).Value = 5;
        memberships.Cell(5, 8).Value = 2800;

        // Посещение: строка 5
        visits.Cell(5, 2).Value = 1001;
        visits.Cell(5, 3).Value = "A-101";
        visits.Cell(5, 4).Value =
            DateTime.Today.ToString("yyyy-MM-dd");
        visits.Cell(5, 5).Value = "10:30";
        visits.Cell(5, 6).Value = "Тренажёрный зал";
        visits.Cell(5, 7).Value = "Прошёл";

        modify?.Invoke(workbook);

        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        workbook.Dispose();

        stream.Position = 0;
        return stream;
    }
}
