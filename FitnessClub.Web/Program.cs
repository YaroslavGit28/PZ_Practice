
using System.Net;
using FitnessClub.Web.Data;
using FitnessClub.Web.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();

builder.Services.AddScoped<ExcelImportService>();
builder.Services.AddScoped<DeviceSessionService>();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")
    ));

// Доверяем заголовкам с IP и схемой только от нашего nginx.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto;

    options.KnownProxies.Add(IPAddress.Parse("172.30.0.10"));
});

var app = builder.Build();

// Автоматическое применение миграций PostgreSQL при запуске.
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider
        .GetRequiredService<ApplicationDbContext>();

    await dbContext.Database.MigrateAsync();
}

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment()
    && !app.Environment.IsEnvironment("Docker"))
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// В Docker nginx принимает HTTP, поэтому HTTPS-перенаправление отключено.
if (!app.Environment.IsEnvironment("Docker"))
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();

app.UseMiddleware<AuditMiddleware>();

app.UseAuthorization();

app.MapRazorPages();

app.Run();
