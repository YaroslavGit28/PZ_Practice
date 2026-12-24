
using System.Net;
using FitnessClub.Web.Data;
using FitnessClub.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessClub.Web.Pages;

public class MembershipsModel : PageModel
{
    private readonly ApplicationDbContext _context;

    public MembershipsModel(ApplicationDbContext context)
    {
        _context = context;
    }

    public List<Membership> MembershipList { get; set; } = new();

    public string? Message { get; set; }

    [BindProperty]
    public int MembershipId { get; set; }

    [BindProperty]
    public int ExtensionDays { get; set; } = 30;

    [BindProperty]
    public int AddedVisits { get; set; } = 1;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await IsAdministratorAsync())
            return StatusCode(403);

        await LoadDataAsync();
        return Page();
    }

    // Продление срока действия абонемента
    public async Task<IActionResult> OnPostExtendAsync()
    {
        if (!await IsAdministratorAsync())
            return StatusCode(403);

        if (ExtensionDays < 1 || ExtensionDays > 365)
        {
            ModelState.AddModelError(
                nameof(ExtensionDays),
                "Укажите от 1 до 365 дней."
            );

            await LoadDataAsync();
            return Page();
        }

        var membership = await _context.Memberships
            .Include(x => x.Client)
            .FirstOrDefaultAsync(x => x.Id == MembershipId);

        if (membership == null)
        {
            ModelState.AddModelError(
                nameof(MembershipId),
                "Абонемент не найден."
            );

            await LoadDataAsync();
            return Page();
        }

        var today = DateOnly.FromDateTime(DateTime.Today);

        var baseDate = membership.EndDate >= today
            ? membership.EndDate
            : today;

        membership.EndDate = baseDate.AddDays(ExtensionDays);

        await _context.SaveChangesAsync();

        TempData["MembershipMessage"] =
            $"Абонемент клиента {membership.Client?.FullName} продлён до {membership.EndDate:dd.MM.yyyy}.";

        return RedirectToPage();
    }

    // Добавление посещений
    public async Task<IActionResult> OnPostAddVisitsAsync()
    {
        if (!await IsAdministratorAsync())
            return StatusCode(403);

        if (AddedVisits < 1 || AddedVisits > 100)
        {
            ModelState.AddModelError(
                nameof(AddedVisits),
                "Можно добавить от 1 до 100 посещений."
            );

            await LoadDataAsync();
            return Page();
        }

        var membership = await _context.Memberships
            .Include(x => x.Client)
            .FirstOrDefaultAsync(x => x.Id == MembershipId);

        if (membership == null)
        {
            ModelState.AddModelError(
                nameof(MembershipId),
                "Абонемент не найден."
            );

            await LoadDataAsync();
            return Page();
        }

        if (membership.RemainingVisits == null)
        {
            ModelState.AddModelError(
                nameof(AddedVisits),
                "Для безлимитного абонемента нельзя добавлять посещения."
            );

            await LoadDataAsync();
            return Page();
        }

        if (membership.RemainingVisits > int.MaxValue - AddedVisits)
        {
            ModelState.AddModelError(
                nameof(AddedVisits),
                "Получившееся количество посещений слишком велико."
            );

            await LoadDataAsync();
            return Page();
        }

        var previousVisits = membership.RemainingVisits.Value;

        membership.RemainingVisits = previousVisits + AddedVisits;

        await _context.SaveChangesAsync();

        TempData["MembershipMessage"] =
            $"Клиенту {membership.Client?.FullName} добавлено {AddedVisits} посещений. Новый остаток: {membership.RemainingVisits}.";

        return RedirectToPage();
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
            .FirstOrDefaultAsync(x =>
                x.IpAddress == remoteIp.ToString());

        return access != null
            && access.Role == "Администратор"
            && (!access.ExpiresAt.HasValue
                || access.ExpiresAt.Value > DateTime.UtcNow);
    }

    private async Task LoadDataAsync()
    {
        MembershipList = await _context.Memberships
            .Include(x => x.Client)
            .OrderBy(x => x.EndDate)
            .ToListAsync();

        Message = TempData["MembershipMessage"]?.ToString();
    }
}
