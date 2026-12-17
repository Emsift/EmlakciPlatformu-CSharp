using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using static EmlakciPlatformu.Data.FormKurallari;

namespace EmlakciPlatformu.Data;

public static class OrnekMusteriBilgileri
{
    private static readonly HashSet<string> Notes =
    [
        "Ders için örnek kayıt",
        "Ders sunumu için kurgusal müşteri",
        "Ders için kurgusal müşteri"
    ];

    public static async Task<int> Tamamla(EmlakDbContext db)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var records = (await db.Musteriler.OrderBy(x => x.Id).ToListAsync())
            .Select(row => (Row: row, Data: Read(row.Bilgiler))).ToList();
        var nationalNumbers = records.Select(x => Text(x.Data, "national")).ToHashSet(StringComparer.Ordinal);
        var mobileNumbers = records.SelectMany(x => new[] { x.Row.CepTelefonu ?? "", Text(x.Data, "mobile") })
            .ToHashSet(StringComparer.Ordinal);
        var nationalSequence = 999000001;
        var mobileSequence = 5000000201L;
        var updated = 0;

        foreach (var (row, data) in records.Where(x => Notes.Contains(Text(x.Data, "note"))))
        {
            var national = Text(data, "national");
            var mobile = Text(data, "mobile");
            var home = Text(data, "home");
            var oldDemoHome = home.Length == 10 && home.StartsWith("0000000", StringComparison.Ordinal);
            if (national.Length > 0 && mobile.Length > 0 && !oldDemoHome) continue;
            if (oldDemoHome) data["home"] = "2160000" + home[7..];
            if (national.Length == 0)
            {
                do { national = DemoNationalNumber(nationalSequence++); } while (!nationalNumbers.Add(national));
                data["national"] = national;
            }
            if (mobile.Length == 0)
            {
                mobile = row.CepTelefonu ?? "";
                if (mobile.Length == 0)
                    do { mobile = (mobileSequence++).ToString(CultureInfo.InvariantCulture); } while (!mobileNumbers.Add(mobile));
                data["mobile"] = mobile;
                row.CepTelefonu = mobile;
            }
            row.Bilgiler = data.ToJsonString();
            updated++;
        }
        var office = await db.Isyerleri.FindAsync(1);
        if (office is not null)
        {
            var data = Read(office.Bilgiler);
            if (Text(data, "name") == "Örnek Emlak Ofisi" && Text(data, "phone") == "0000000100")
            {
                data["phone"] = "2160000100";
                office.Bilgiler = data.ToJsonString();
            }
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return updated;
    }

    private static string DemoNationalNumber(int prefix)
    {
        var first = prefix.ToString("D9", CultureInfo.InvariantCulture);
        int Digit(int i) => first[i] - '0';
        var odd = Digit(0) + Digit(2) + Digit(4) + Digit(6) + Digit(8);
        var even = Digit(1) + Digit(3) + Digit(5) + Digit(7);
        var tenth = ((7 * odd - even) % 10 + 10) % 10;
        var last = (odd + even + tenth) % 10;
        return first + tenth.ToString(CultureInfo.InvariantCulture) + last.ToString(CultureInfo.InvariantCulture);
    }
}

