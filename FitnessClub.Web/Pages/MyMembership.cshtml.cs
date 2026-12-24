
using System.Net;
using FitnessClub.Web.Data;
using FitnessClub.Web.Models;
using FitnessClub.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessClub.Web.Pages;

public class MyMembershipModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly DeviceSessionService _sessionService;

    private const string SessionCookieName = "FitnessClubSession";

    public MyMembershipModel(
        ApplicationDbContext context,
        DeviceSessionService sessionService)
    {
        _context = context;
        _sessionService = sessionService;
    }

    public string? ClientName { get; set; }
    public string? ClientIp { get; set; }
    public string? Message { get; set; }

    public Membership? Membership { get; set; }
    public List<Visit> VisitHistory { get; set; } = new();

    public bool IsAccessDenied { get; set; }
    public bool IsAdministrator { get; set; }
    public bool IsMembershipActive { get; set; }

    public async Task OnGetAsync()
    {
        await LoadPageAsync();
    }

    public async Task<IActionResult> OnPostCheckInAsync()
    {
        var clientId = await GetAuthorizedClientIdAsync();

        if (clientId == null)
        {
            TempData["CheckInError"] =
                "Нет доступа к выполнению чек-ина. Проверьте IP-доступ или сессию устройства.";

            return RedirectToPage();
        }

        var today = DateOnly.FromDateTime(DateTime.Today);

        var membership = await _context.Memberships
            .Where(m => m.ClientId == clientId)
            .Where(m => m.StartDate <= today && m.EndDate >= today)
            .Where(m => m.RemainingVisits == null || m.RemainingVisits > 0)
            .OrderByDescending(m => m.EndDate)
            .FirstOrDefaultAsync();

        if (membership == null)
        {
            TempData["CheckInError"] =
                "Нет действующего абонемента с доступными посещениями.";

            return RedirectToPage();
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        try
        {
            if (membership.RemainingVisits.HasValue)
            {
                var updated = await _context.Memberships
                    .Where(m => m.Id == membership.Id)
                    .Where(m => m.RemainingVisits > 0)
                    .ExecuteUpdateAsync(setters =>
                        setters.SetProperty(
                            m => m.RemainingVisits,
                            m => m.RemainingVisits - 1));

                if (updated == 0)
                {
                    await transaction.RollbackAsync();

                    TempData["CheckInError"] =
                        "Посещения закончились. Чек-ин невозможен.";

                    return RedirectToPage();
                }
            }

            var nextExternalId = await _context.Visits
                .Select(v => (int?)v.ExternalId)
                .MaxAsync() ?? 0;

            var visit = new Visit
            {
                ExternalId = nextExternalId + 1,
                MembershipId = membership.Id,
                VisitDate = today,
                VisitTime = TimeOnly.FromDateTime(DateTime.Now),
                Zone = "Тренажёрный зал",
                Status = "Прошёл"
            };

            _context.Visits.Add(visit);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["CheckInSuccess"] =
                "Посещение успешно зарегистрировано.";
        }
        catch
        {
            await transaction.RollbackAsync();

            TempData["CheckInError"] =
                "Не удалось зарегистрировать посещение. Попробуйте ещё раз.";
        }

        return RedirectToPage();
    }

    private async Task<int?> GetAuthorizedClientIdAsync()
    {
        var ip = GetCurrentIp();

        if (ip == null)
            return null;

        ClientIp = ip;

        var access = await _context.IpAccesses
            .Include(x => x.Client)
            .FirstOrDefaultAsync(x => x.IpAddress == ip);

        // Запрещённый IP не может использовать даже действующую сессию.
        if (access?.Role == "Запрещён")
            return null;

        // Проверяем, предъявляет ли браузер cookie сессии.
        var hasSessionCookie =
            Request.Cookies.ContainsKey(SessionCookieName);

        var session = await _sessionService.ValidateSessionAsync(HttpContext);

        // Если cookie была предъявлена, но сессия недействительна,
        // запрещаем автоматическую повторную регистрацию.
        if (hasSessionCookie && session == null)
            return null;

        if (session != null)
        {
            if (access?.Role == "Администратор")
                return null;

            if (access?.Role == "Клиент" &&
                access.ClientId != session.ClientId)
            {
                return null;
            }

            return session.ClientId;
        }

        // Первоначальный вход возможен только с разрешённого IP клиента.
        if (access == null ||
            access.Role != "Клиент" ||
            access.ClientId == null ||
            access.Client == null)
        {
            return null;
        }

        if (access.ExpiresAt.HasValue &&
            access.ExpiresAt.Value <= DateTime.UtcNow)
        {
            return null;
        }

        await CreateDeviceSessionAsync(access.ClientId.Value);

        return access.ClientId.Value;
    }

    private async Task LoadPageAsync()
    {
        var ip = GetCurrentIp();

        if (ip == null)
        {
            DenyAccess("Не удалось определить IP-адрес.");
            return;
        }

        ClientIp = ip;

        var access = await _context.IpAccesses
            .Include(x => x.Client)
            .FirstOrDefaultAsync(x => x.IpAddress == ip);

        if (access?.Role == "Запрещён")
        {
            DenyAccess("Доступ с данного IP-адреса запрещён.");
            return;
        }

        if (access?.Role == "Администратор")
        {
            if (access.ExpiresAt.HasValue &&
                access.ExpiresAt.Value <= DateTime.UtcNow)
            {
                DenyAccess("Срок административного доступа истёк.");
                return;
            }

            IsAdministrator = true;
            Message = "Вы вошли с административного IP-адреса.";
            return;
        }

        var hasSessionCookie =
            Request.Cookies.ContainsKey(SessionCookieName);

        var session = await _sessionService.ValidateSessionAsync(HttpContext);

        // Не создаём новую сессию, если старая была отозвана или истекла.
        if (hasSessionCookie && session == null)
        {
            DenyAccess(
                "Сессия устройства недействительна или отозвана. Обратитесь к администратору.");
            return;
        }

        int? clientId;
        Client? client;

        if (session != null)
        {
            if (access?.Role == "Клиент" &&
                access.ClientId != session.ClientId)
            {
                DenyAccess("IP-адрес привязан к другому клиенту.");
                return;
            }

            clientId = session.ClientId;
            client = session.Client;
        }
        else
        {
            // Первая авторизация — только через зарегистрированный IP.
            if (access == null)
            {
                DenyAccess(
                    "Ваш IP отсутствует в списке разрешённых, а действующая сессия не найдена.");
                return;
            }

            if (access.ExpiresAt.HasValue &&
                access.ExpiresAt.Value <= DateTime.UtcNow)
            {
                DenyAccess("Срок доступа по вашему IP-адресу истёк.");
                return;
            }

            if (access.Role != "Клиент" ||
                access.Client == null ||
                access.ClientId == null)
            {
                DenyAccess(
                    "Для вашего IP-адреса не настроена привязка к клиенту.");
                return;
            }

            clientId = access.ClientId;
            client = access.Client;

            await CreateDeviceSessionAsync(clientId.Value);
        }

        if (clientId == null || client == null)
        {
            DenyAccess("Не удалось определить клиента.");
            return;
        }

        ClientName = client.FullName;

        var today = DateOnly.FromDateTime(DateTime.Today);

        Membership = await _context.Memberships
            .Where(m => m.ClientId == clientId)
            .OrderByDescending(m =>
                m.StartDate <= today &&
                m.EndDate >= today &&
                (m.RemainingVisits == null || m.RemainingVisits > 0))
            .ThenByDescending(m => m.EndDate)
            .FirstOrDefaultAsync();

        if (Membership != null)
        {
            IsMembershipActive =
                Membership.StartDate <= today &&
                Membership.EndDate >= today &&
                (Membership.RemainingVisits == null ||
                 Membership.RemainingVisits > 0);
        }

        VisitHistory = await _context.Visits
            .Where(v => v.Membership != null &&
                        v.Membership.ClientId == clientId)
            .OrderByDescending(v => v.VisitDate)
            .ThenByDescending(v => v.VisitTime)
            .Take(20)
            .ToListAsync();
    }

    private async Task CreateDeviceSessionAsync(int clientId)
    {
        var device = Request.Headers.UserAgent.ToString();

        if (string.IsNullOrWhiteSpace(device))
            device = "Неизвестное устройство";

        if (device.Length > 100)
            device = device[..100];

        await _sessionService.CreateSessionAsync(
            HttpContext,
            clientId,
            device,
            24);
    }

    private void DenyAccess(string message)
    {
        IsAccessDenied = true;
        Message = message;
    }

    private string? GetCurrentIp()
    {
        var remoteIp = HttpContext.Connection.RemoteIpAddress;

        if (remoteIp == null)
            return null;

        if (remoteIp.IsIPv4MappedToIPv6)
            remoteIp = remoteIp.MapToIPv4();

        if (IPAddress.IsLoopback(remoteIp))
            remoteIp = IPAddress.Loopback;

        return remoteIp.ToString();
    }
}
