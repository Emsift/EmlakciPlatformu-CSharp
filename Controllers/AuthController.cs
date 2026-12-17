using System.Data;
using System.Security.Claims;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EmlakciPlatformu.Data;
using EmlakciPlatformu.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static EmlakciPlatformu.Data.FormKurallari;

namespace EmlakciPlatformu.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(EmlakDbContext db, IPasswordHasher<Kullanici> passwords) : ControllerBase
{
    private static object Public(Kullanici u) => new { u.Id, name = u.AdSoyad, email = u.Eposta, role = u.Rol };
    private async Task<bool> First() => !await db.Kullanicilar.AnyAsync(x => x.Rol == "office");

    [HttpGet("session")]
    public async Task<IActionResult> Session()
    {
        var user = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? await db.Kullanicilar.FindAsync(id) : null;
        return Ok(new { user = user is null ? null : Public(user), first = await First() });
    }

    [HttpPost("register")]
    public Task<IActionResult> Register(JsonObject input) => CreateAccount(input, true);

    [HttpGet("team"), Authorize(Roles = "office")]
    public async Task<IActionResult> Team() =>
        Ok((await db.Kullanicilar.AsNoTracking().Where(x => x.Rol == "advisor").OrderBy(x => x.AdSoyad).ToListAsync()).Select(Public));

    [HttpPost("team"), Authorize(Roles = "office")]
    public Task<IActionResult> CreateAdvisor(JsonObject input) => CreateAccount(input, false);

    [HttpDelete("team/{id:int}"), Authorize(Roles = "office")]
    public async Task<IActionResult> DeleteAdvisor(int id)
    {
        var advisor = await db.Kullanicilar.SingleOrDefaultAsync(x => x.Id == id && x.Rol == "advisor");
        if (advisor is null) return NotFound(new { message = "Danışman hesabı bulunamadı." });
        db.Kullanicilar.Remove(advisor);
        db.IslemKayitlari.Add(new IslemKaydi {
            KullaniciId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
            Modul = "Danışman", KayitId = id, Islem = "Sil", Tarih = DateTimeOffset.UtcNow
        });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return NotFound(new { message = "Danışman hesabı bulunamadı." }); }
        return Ok(new { message = "Danışman hesabı silindi." });
    }

    private async Task<IActionResult> CreateAccount(JsonObject input, bool setup)
    {
        var name = Text(input, "name");
        var email = Text(input, "email").ToLowerInvariant();
        var password = input["password"] is JsonValue v && v.TryGetValue<string>(out var p) ? p : "";
        if (name.Length is 0 or > 100 || email.Length > 160 || !Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$") || password.Length is < 8 or > 128)
            return BadRequest(new { message = "Ad soyad, geçerli e-posta ve 8–128 karakterlik parola girin." });
        if (!ValidPersonName(name))
            return BadRequest(new { message = "Ad soyad yalnızca harf ve boşluk içerebilir." });
        var user = new Kullanici { AdSoyad = name, Eposta = email };
        user.ParolaOzeti = passwords.HashPassword(user, password);
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if (setup && !await First())
                return StatusCode(403, new { message = "Yeni danışman hesaplarını emlak yetkilisi oluşturur." });
            if (await db.Kullanicilar.AnyAsync(x => x.Eposta == email))
                return Conflict(new { message = "Bu e-posta adresi zaten kayıtlı." });
            user.Rol = setup ? "office" : "advisor";
            db.Add(user);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException) { return Conflict(new { message = "Kayıt sırasında çakışma oluştu. Tekrar deneyin." }); }
        return setup ? await SignIn(user) : Ok(new { user = Public(user) });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(JsonObject input)
    {
        var email = Text(input, "email").ToLowerInvariant();
        var password = input["password"] is JsonValue v && v.TryGetValue<string>(out var p) ? p : "";
        if (email.Length > 160 || password.Length is < 8 or > 128) return Unauthorized(new { message = "E-posta veya parola hatalı." });
        var user = await db.Kullanicilar.SingleOrDefaultAsync(x => x.Eposta == email);
        if (user is null || passwords.VerifyHashedPassword(user, user.ParolaOzeti, password) == PasswordVerificationResult.Failed)
            return Unauthorized(new { message = "E-posta veya parola hatalı." });
        return await SignIn(user);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return Ok(new { });
    }

    private async Task<IActionResult> SignIn(Kullanici user)
    {
        var scheme = CookieAuthenticationDefaults.AuthenticationScheme;
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.AdSoyad),
            new Claim(ClaimTypes.Role, user.Rol)
        ], scheme);
        await HttpContext.SignInAsync(scheme, new ClaimsPrincipal(identity));
        return Ok(new { user = Public(user) });
    }
}


