using System.Security.Claims;
using System.Globalization;
using EmlakciPlatformu.Data;
using EmlakciPlatformu.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("tr-TR");
var seedOnly = args.Contains("--seed-demo");
var resetOffice = args.Contains("--yetkili-parola");
var cleanOldDatabase = args.Contains("--eski-sql-temizle");
var schemaOnly = args.Contains("--sql-semasi");
var seedPresentation = args.Contains("--seed-sunum");
var builder = WebApplication.CreateBuilder(args.Where(a => a is not ("--seed-demo" or "--yetkili-parola" or "--eski-sql-temizle" or "--sql-semasi" or "--seed-sunum")).ToArray());
builder.Services.AddControllersWithViews();
builder.Logging.ClearProviders().AddConsole();
builder.Services.AddDbContext<EmlakDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("EmlakVeritabani")));
builder.Services.AddSingleton<FormKurallari>();
builder.Services.AddScoped<IPasswordHasher<Kullanici>, PasswordHasher<Kullanici>>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "EmlakciOfis.Oturum";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.Events.OnValidatePrincipal = async context =>
    {
        var principal = context.Principal;
        var db = context.HttpContext.RequestServices.GetRequiredService<EmlakDbContext>();
        var role = principal?.FindFirstValue(ClaimTypes.Role);
        if (!int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            !await db.Kullanicilar.AnyAsync(x => x.Id == id && x.Rol == role))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
        }
    };
    options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
});
var app = builder.Build();
try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<EmlakDbContext>();
    if (schemaOnly)
    {
        Console.Write(db.Database.GenerateCreateScript());
        return;
    }
    await db.Database.EnsureCreatedAsync();
    if (cleanOldDatabase)
    {
        await EskiSqlTemizligi.YedekleVeSil(db);
        return;
    }
    if (resetOffice)
    {
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Kullanici>>();
        Environment.ExitCode = await YetkiliParolasi.Yenile(db,passwords) ? 0 : 1;
        return;
    }
    if (seedOnly) await OrnekVeriler.Yukle(db);
    if (seedOnly && !seedPresentation) await OrnekMusteriBilgileri.Tamamla(db);
    if (seedPresentation)
    {
        var (musteri, emlak) = await SunumVerileri.Yukle(db);
        var sehirler = await SehirPortfoyu.Yukle(db);
        var filtreler = await FiltreOrnekleri.Yukle(db, scope.ServiceProvider.GetRequiredService<FormKurallari>());
        await OrnekMusteriBilgileri.Tamamla(db);
        Console.WriteLine($"{musteri + sehirler.Musteri + filtreler.Musteri} örnek müşteri ve {emlak + sehirler.Emlak + filtreler.Emlak} örnek emlak eklendi.");
        return;
    }
    if (!seedOnly && app.Environment.IsDevelopment())
        await OrnekMusteriBilgileri.Tamamla(db);
}
catch (Exception ex)
{
    app.Logger.LogCritical(ex, "SQL Server bağlantısı kurulamadı. SQLEXPRESS hizmetini ve EmlakVeritabani bağlantı ayarını kontrol edin.");
    Environment.ExitCode = 1;
    return;
}
if (seedOnly) return;

app.Use(async (context, next) =>
{
    var request = context.Request;
    if (!HttpMethods.IsGet(request.Method) && request.Headers.Origin.Count > 0 &&
        !string.Equals(request.Headers.Origin.ToString(), request.Scheme + "://" + request.Host, StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = 403;
        return;
    }
    if (request.Path.StartsWithSegments("/api")) context.Response.Headers.CacheControl = "no-store";
    await next(context);
});

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();








