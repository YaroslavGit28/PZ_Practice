using ClosedXML.Excel;
using FitnessClub.Web.Data;
using FitnessClub.Web.Models;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace FitnessClub.Web.Services;

public class ExcelImportService
{
    private readonly ApplicationDbContext _db;

    public ExcelImportService(ApplicationDbContext db)
    {
        _db = db;
    }

    public ImportResult Parse(Stream file)
    {
        var result = new ImportResult();

        using var workbook = new XLWorkbook(file);

        var clientsSheet = workbook.Worksheet("Клиенты");
        var membershipsSheet = workbook.Worksheet("Абонементы");
        var visitsSheet = workbook.Worksheet("Посещения");

        var clientIds = new HashSet<string>();
        var membershipIds = new HashSet<string>();
        var visitIds = new HashSet<int>();

        // 1. Клиенты
        for (int row = 5; row <= clientsSheet.LastRowUsed()!.RowNumber(); row++)
        {
            var id = clientsSheet.Cell(row, 2).GetString().Trim();

            if (string.IsNullOrWhiteSpace(id))
                continue;

            try
            {
                var client = new ExcelClientRow
                {
                    ExternalId = id,
                    FullName = clientsSheet.Cell(row, 3).GetString().Trim(),
                    Phone = clientsSheet.Cell(row, 4).GetString().Trim(),
                    BirthDate = ParseNullableDate(clientsSheet.Cell(row, 5)),
                    RegistrationDate = ParseDate(clientsSheet.Cell(row, 6))
                };

                if (string.IsNullOrWhiteSpace(client.FullName))
                    throw new Exception("Не заполнено ФИО клиента.");

                if (!clientIds.Add(client.ExternalId))
                    throw new Exception($"Дублируется ID клиента {client.ExternalId}.");

                result.Clients.Add(client);
            }
            catch (Exception ex)
            {
                result.ClientsRejected++;
                result.Errors.Add($"Клиенты, строка {row}: {ex.Message}");
            }
        }

        // 2. Абонементы
        for (int row = 5; row <= membershipsSheet.LastRowUsed()!.RowNumber(); row++)
        {
            var id = membershipsSheet.Cell(row, 2).GetString().Trim();

            if (string.IsNullOrWhiteSpace(id))
                continue;

            bool isMembershipNote = Enumerable.Range(3, 6)
                .All(column => membershipsSheet.Cell(row, column).IsEmpty());

            if (isMembershipNote)
                continue;

            try
            {
                var membership = new ExcelMembershipRow
                {
                    ExternalId = id,
                    ClientExternalId = membershipsSheet.Cell(row, 3).GetString().Trim(),
                    Type = membershipsSheet.Cell(row, 4).GetString().Trim(),
                    StartDate = ParseDate(membershipsSheet.Cell(row, 5)),
                    EndDate = ParseDate(membershipsSheet.Cell(row, 6)),
                    RemainingVisits = ParseNullableInt(membershipsSheet.Cell(row, 7)),
                    Price = ParseDecimal(membershipsSheet.Cell(row, 8))
                };

                if (string.IsNullOrWhiteSpace(membership.ClientExternalId))
                    throw new Exception("Не указан ID клиента.");

                if (!clientIds.Contains(membership.ClientExternalId))
                    throw new Exception(
                        $"Клиент {membership.ClientExternalId} не найден или не прошёл импорт.");

                if (string.IsNullOrWhiteSpace(membership.Type))
                    throw new Exception("Не указан тип абонемента.");

                if (membership.EndDate < membership.StartDate)
                    throw new Exception("Дата окончания раньше даты начала.");

                if (membership.RemainingVisits < 0)
                    throw new Exception("Отрицательный остаток посещений.");

                if (membership.Price < 0)
                    throw new Exception("Стоимость не может быть отрицательной.");

                if (!membershipIds.Add(membership.ExternalId))
                    throw new Exception($"Дублируется ID абонемента {membership.ExternalId}.");

                result.Memberships.Add(membership);
            }
            catch (Exception ex)
            {
                result.MembershipsRejected++;
                result.Errors.Add($"Абонементы, строка {row}: {ex.Message}");
            }
        }

        // 3. Посещения
        for (int row = 5; row <= visitsSheet.LastRowUsed()!.RowNumber(); row++)
        {
            var idCell = visitsSheet.Cell(row, 2);

            if (idCell.IsEmpty())
                continue;

            bool isVisitNote = Enumerable.Range(3, 5)
                .All(column => visitsSheet.Cell(row, column).IsEmpty());

            if (isVisitNote)
                continue;

            try
            {
                var visit = new ExcelVisitRow
                {
                    ExternalId = ParseInt(idCell),
                    MembershipExternalId = visitsSheet.Cell(row, 3).GetString().Trim(),
                    VisitDate = ParseDate(visitsSheet.Cell(row, 4)),
                    VisitTime = ParseTime(visitsSheet.Cell(row, 5)),
                    Zone = visitsSheet.Cell(row, 6).GetString().Trim(),
                    Status = visitsSheet.Cell(row, 7).GetString().Trim()
                };

                if (!membershipIds.Contains(visit.MembershipExternalId))
                    throw new Exception(
                        $"Абонемент {visit.MembershipExternalId} не найден или не прошёл импорт.");

                if (visit.VisitDate > DateOnly.FromDateTime(DateTime.Today))
                    throw new Exception("Дата посещения находится в будущем.");

                if (string.IsNullOrWhiteSpace(visit.Zone))
                    throw new Exception("Не указана зона посещения.");

                if (string.IsNullOrWhiteSpace(visit.Status))
                    throw new Exception("Не указана отметка посещения.");

                if (!visitIds.Add(visit.ExternalId))
                    throw new Exception($"Дублируется ID посещения {visit.ExternalId}.");

                result.Visits.Add(visit);
            }
            catch (Exception ex)
            {
                result.VisitsRejected++;
                result.Errors.Add($"Посещения, строка {row}: {ex.Message}");
            }
        }

        result.ClientsImported = result.Clients.Count;
        result.MembershipsImported = result.Memberships.Count;
        result.VisitsImported = result.Visits.Count;

        return result;
    }

    // Сохранение всех корректных записей в одной транзакции
    public async Task SaveAsync(ImportResult result)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync();

        try
        {
            // 1. Получаем уже существующих клиентов
            var clientExternalIds = result.Clients
                .Select(c => c.ExternalId)
                .ToList();

            var existingClients = await _db.Clients
                .Where(c => clientExternalIds.Contains(c.ExternalId))
                .ToListAsync();

            var clientIdMap = existingClients.ToDictionary(
                c => c.ExternalId,
                c => c.Id);

            // Добавляем только новых клиентов
            foreach (var row in result.Clients)
            {
                if (clientIdMap.ContainsKey(row.ExternalId))
                {
                    result.ClientsSkipped++;
                    continue;
                }

                var client = new Client
                {
                    ExternalId = row.ExternalId,
                    FullName = row.FullName,
                    Phone = string.IsNullOrWhiteSpace(row.Phone)
                        ? null
                        : row.Phone,
                    BirthDate = row.BirthDate,
                    RegistrationDate = row.RegistrationDate
                };

                _db.Clients.Add(client);
                result.ClientsSaved++;
            }

            await _db.SaveChangesAsync();

            // Обновляем словарь, чтобы получить ID новых клиентов
            foreach (var client in await _db.Clients
                         .Where(c => clientExternalIds.Contains(c.ExternalId))
                         .ToListAsync())
            {
                clientIdMap[client.ExternalId] = client.Id;
            }

            // 2. Получаем существующие абонементы
            var membershipExternalIds = result.Memberships
                .Select(m => m.ExternalId)
                .ToList();

            var existingMemberships = await _db.Memberships
                .Where(m => membershipExternalIds.Contains(m.ExternalId))
                .ToListAsync();

            var membershipIdMap = existingMemberships.ToDictionary(
                m => m.ExternalId,
                m => m.Id);

            // Добавляем новые абонементы
            foreach (var row in result.Memberships)
            {
                if (membershipIdMap.ContainsKey(row.ExternalId))
                {
                    result.MembershipsSkipped++;
                    continue;
                }

                if (!clientIdMap.TryGetValue(row.ClientExternalId, out var clientId))
                    throw new InvalidOperationException(
                        $"Не найден клиент {row.ClientExternalId} для абонемента {row.ExternalId}.");

                var membership = new Membership
                {
                    ExternalId = row.ExternalId,
                    ClientId = clientId,
                    Type = row.Type,
                    StartDate = row.StartDate,
                    EndDate = row.EndDate,
                    RemainingVisits = row.RemainingVisits,
                    Price = row.Price
                };

                _db.Memberships.Add(membership);
                result.MembershipsSaved++;
            }

            await _db.SaveChangesAsync();

            // Получаем ID новых и существующих абонементов
            foreach (var membership in await _db.Memberships
                         .Where(m => membershipExternalIds.Contains(m.ExternalId))
                         .ToListAsync())
            {
                membershipIdMap[membership.ExternalId] = membership.Id;
            }

            // 3. Получаем существующие посещения
            var visitExternalIds = result.Visits
                .Select(v => v.ExternalId)
                .ToList();

            var existingVisits = await _db.Visits
                .Where(v => visitExternalIds.Contains(v.ExternalId))
                .Select(v => v.ExternalId)
                .ToListAsync();

            var existingVisitIds = existingVisits.ToHashSet();

            // Добавляем новые посещения
            foreach (var row in result.Visits)
            {
                if (existingVisitIds.Contains(row.ExternalId))
                {
                    result.VisitsSkipped++;
                    continue;
                }

                if (!membershipIdMap.TryGetValue(
                        row.MembershipExternalId, out var membershipId))
                {
                    throw new InvalidOperationException(
                        $"Не найден абонемент {row.MembershipExternalId} для посещения {row.ExternalId}.");
                }

                var visit = new Visit
                {
                    ExternalId = row.ExternalId,
                    MembershipId = membershipId,
                    VisitDate = row.VisitDate,
                    VisitTime = row.VisitTime,
                    Zone = row.Zone,
                    Status = row.Status
                };

                _db.Visits.Add(visit);
                result.VisitsSaved++;
            }

            await _db.SaveChangesAsync();

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();

            // Не показываем сохранение, если транзакция откатилась
            result.ClientsSaved = 0;
            result.MembershipsSaved = 0;
            result.VisitsSaved = 0;

            throw;
        }
    }

    private static DateOnly ParseDate(IXLCell cell)
    {
        if (cell.TryGetValue<DateTime>(out var date))
            return DateOnly.FromDateTime(date);

        if (DateOnly.TryParse(
            cell.GetString().Trim(),
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsed))
            return parsed;

        throw new Exception("Некорректная дата.");
    }

    private static DateOnly? ParseNullableDate(IXLCell cell)
    {
        if (cell.IsEmpty() || string.IsNullOrWhiteSpace(cell.GetString()))
            return null;

        return ParseDate(cell);
    }

    private static TimeOnly ParseTime(IXLCell cell)
    {
        if (cell.TryGetValue<DateTime>(out var date))
            return TimeOnly.FromDateTime(date);

        if (TimeOnly.TryParse(
            cell.GetString().Trim(),
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsed))
            return parsed;

        throw new Exception("Некорректное время.");
    }

    private static int ParseInt(IXLCell cell)
    {
        if (cell.TryGetValue<int>(out var value))
            return value;

        if (int.TryParse(cell.GetString(), out value))
            return value;

        throw new Exception("Некорректное целое число.");
    }

    private static int? ParseNullableInt(IXLCell cell)
    {
        if (cell.IsEmpty() || string.IsNullOrWhiteSpace(cell.GetString()))
            return null;

        return ParseInt(cell);
    }

    private static decimal ParseDecimal(IXLCell cell)
    {
        if (cell.TryGetValue<decimal>(out var value))
            return value;

        if (decimal.TryParse(
            cell.GetString().Trim(),
            NumberStyles.Any,
            CultureInfo.InvariantCulture,
            out value))
            return value;

        throw new Exception("Некорректная стоимость.");
    }
}
