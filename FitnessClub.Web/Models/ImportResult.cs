namespace FitnessClub.Web.Models;

public class ImportResult
{
    // Количество корректно разобранных записей
    public int ClientsImported { get; set; }
    public int MembershipsImported { get; set; }
    public int VisitsImported { get; set; }

    // Количество отклонённых записей
    public int ClientsRejected { get; set; }
    public int MembershipsRejected { get; set; }
    public int VisitsRejected { get; set; }

    // Количество новых записей, сохранённых в БД
    public int ClientsSaved { get; set; }
    public int MembershipsSaved { get; set; }
    public int VisitsSaved { get; set; }

    // Количество записей, пропущенных из-за повторного импорта
    public int ClientsSkipped { get; set; }
    public int MembershipsSkipped { get; set; }
    public int VisitsSkipped { get; set; }

    public List<string> Errors { get; set; } = new();

    public List<ExcelClientRow> Clients { get; set; } = new();
    public List<ExcelMembershipRow> Memberships { get; set; } = new();
    public List<ExcelVisitRow> Visits { get; set; } = new();

    public int TotalImported =>
        ClientsImported + MembershipsImported + VisitsImported;

    public int TotalRejected =>
        ClientsRejected + MembershipsRejected + VisitsRejected;

    public int TotalSaved =>
        ClientsSaved + MembershipsSaved + VisitsSaved;

    public int TotalSkipped =>
        ClientsSkipped + MembershipsSkipped + VisitsSkipped;

    public bool Success => TotalRejected == 0;
}

public class ExcelClientRow
{
    public string ExternalId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public DateOnly? BirthDate { get; set; }
    public DateOnly RegistrationDate { get; set; }
}

public class ExcelMembershipRow
{
    public string ExternalId { get; set; } = string.Empty;
    public string ClientExternalId { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int? RemainingVisits { get; set; }
    public decimal Price { get; set; }
}

public class ExcelVisitRow
{
    public int ExternalId { get; set; }
    public string MembershipExternalId { get; set; } = string.Empty;
    public DateOnly VisitDate { get; set; }
    public TimeOnly VisitTime { get; set; }
    public string Zone { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}
