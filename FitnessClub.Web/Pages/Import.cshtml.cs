
using System.Net;
using FitnessClub.Web.Models;
using FitnessClub.Web.Services;
using FitnessClub.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessClub.Web.Pages;

public class ImportModel : PageModel
{
    private readonly ExcelImportService _importService;
    private readonly ApplicationDbContext _context;

    public ImportModel(
        ExcelImportService importService,
        ApplicationDbContext context)
    {
        _importService = importService;
        _context = context;
    }

    [BindProperty]
    public IFormFile? Upload { get; set; }

    public ImportResult? Result { get; set; }

    private async Task<bool> IsAdministratorAsync()
    {
        var remoteIp = HttpContext.Connection.RemoteIpAddress;

        if (remoteIp == null)
            return false;

        if (remoteIp.IsIPv4MappedToIPv6)
            remoteIp = remoteIp.MapToIPv4();

        if (IPAddress.IsLoopback(remoteIp))
            remoteIp = IPAddress.Loopback;

        var ip = remoteIp.ToString();

        var access = await _context.IpAccesses
            .FirstOrDefaultAsync(x => x.IpAddress == ip);

        return access != null
            && access.Role == "Администратор"
            && (!access.ExpiresAt.HasValue ||
                access.ExpiresAt.Value > DateTime.UtcNow);
    }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await IsAdministratorAsync())
            return StatusCode(403);

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await IsAdministratorAsync())
            return StatusCode(403);

        if (Upload == null || Upload.Length == 0)
        {
            ModelState.AddModelError("", "Выберите Excel-файл.");
            return Page();
        }

        if (!Path.GetExtension(Upload.FileName)
            .Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("", "Поддерживаются только файлы .xlsx.");
            return Page();
        }

        try
        {
            using var stream = Upload.OpenReadStream();

            Result = _importService.Parse(stream);

            await _importService.SaveAsync(Result);

            TempData["ImportSuccess"] =
                "Импорт завершён. Данные сохранены в базе данных.";
        }
        catch (Exception ex)
        {
            var errorMessage = ex.GetBaseException().Message;

            ModelState.AddModelError(
                "",
                $"Ошибка импорта: {errorMessage}");

            Console.WriteLine("ОШИБКА ИМПОРТА:");
            Console.WriteLine(ex);
        }

        return Page();
    }
}
