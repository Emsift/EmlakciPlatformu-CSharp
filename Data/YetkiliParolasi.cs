using System.Text;
using EmlakciPlatformu.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EmlakciPlatformu.Data;

public static class YetkiliParolasi
{
    public static async Task<bool> Yenile(EmlakDbContext db, IPasswordHasher<Kullanici> passwords)
    {
        var user = await db.Kullanicilar.SingleOrDefaultAsync(x => x.Rol == "office");
        if (user is null)
        {
            Console.WriteLine("Henüz yetkili yok. Uygulamayı açıp İlk Ofis Kurulumu formunu doldurun.");
            return false;
        }
        if (Console.IsInputRedirected)
        {
            Console.Error.WriteLine("Parola yenileme etkileşimli terminal gerektirir.");
            return false;
        }
        Console.WriteLine($"Yetkili hesabı: {user.Eposta}");
        Console.Write("Bu hesabın parolası değiştirilsin mi? (E/H): ");
        if (!string.Equals(Console.ReadLine()?.Trim(),"E",StringComparison.OrdinalIgnoreCase)) return false;
        Console.Write("Yeni parola (en az 8 karakter): ");
        var password = GizliOku();
        Console.Write("Yeni parolayı tekrar yazın: ");
        var repeated = GizliOku();
        if (password != repeated || password.Length is < 8 or > 128)
        {
            Console.Error.WriteLine("Parolalar eşleşmeli ve 8–128 karakter olmalıdır.");
            return false;
        }
        user.ParolaOzeti = passwords.HashPassword(user,password);
        await db.SaveChangesAsync();
        Console.WriteLine("Yetkili parolası yenilendi. Giriş ekranında yukarıdaki e-posta ve yeni parolayı kullanın.");
        return true;
    }

    private static string GizliOku()
    {
        var text = new StringBuilder();
        for (;;)
        {
            var key = Console.ReadKey(intercept:true);
            if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); return text.ToString(); }
            if (key.Key == ConsoleKey.Backspace) { if (text.Length > 0) text.Length--; }
            else if (!char.IsControl(key.KeyChar) && text.Length < 129) text.Append(key.KeyChar);
        }
    }
}
