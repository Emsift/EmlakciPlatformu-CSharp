using System.Data;
using System.Text.Json.Nodes;
using EmlakciPlatformu.Controllers;
using EmlakciPlatformu.Models;
using Microsoft.EntityFrameworkCore;

namespace EmlakciPlatformu.Data;

public static class FiltreOrnekleri
{
    public static async Task<(int Musteri, int Emlak)> Yukle(EmlakDbContext db, FormKurallari forms)
    {
        const string batch = "ders-filtre-ornekleri-v1";
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (await db.OrnekVeriPaketleri.AnyAsync(x => x.Ad == batch)) return (0, 0);

        var owner = DemoCustomer("Deniz", ["Satan", "Kiraya Veren"]);
        var seeker = DemoCustomer("Ece", ["Alan (Alıcı)", "Kiralayan (Kiracı)"]);
        db.AddRange(owner, seeker);
        await db.SaveChangesAsync();

        (string City, string District, string Neighborhood)[] places =
        [
            ("Ankara", "Çankaya", "Ayrancı"), ("İzmir", "Karşıyaka", "Bostanlı"),
            ("Bursa", "Nilüfer", "Görükle"), ("Antalya", "Muratpaşa", "Fener"),
            ("Ankara", "Keçiören", "Etlik"), ("İzmir", "Konak", "Alsancak"),
            ("Bursa", "Osmangazi", "Çekirge"), ("Antalya", "Konyaaltı", "Liman"),
            ("İzmir", "Bornova", "Kazımdirik")
        ];
        string[] roomTypes = ["Ofis", "Dükkan", "Daire", "Müstakil Ev", "Müstakil Ev", "Müstakil Ev", "Villa", "Villa", "Villa"];
        string[] rooms = ["1+0", "1+1", "2+1", "3+1", "4+1", "5+1", "6+1", "7+1", "8+1 ve üzeri"];
        string[] heating = ["Doğalgaz (Kombi)", "Merkezi", "Soba", "Klima", "Yerden Isıtma"];
        string[] features = ["Asansör", "Otopark", "Balkon", "Güvenlik"];
        var count = 0;
        foreach (var operation in new[] { "Kiralık", "Satılık" })
        {
            for (var i = 0; i < rooms.Length; i++)
                Add(i, operation, roomTypes[i], "Aktif");
            Add(0, operation, "Arsa", "Aktif");
            Add(1, operation, "Daire", operation == "Kiralık" ? "Kiralandı" : "Satıldı");
            Add(2, operation, "Daire", "Pasif");
        }

        db.Add(new OrnekVeriPaketi { Ad = batch });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return (2, count);

        void Add(int i, string operation, string type, string status)
        {
            var (city, district, neighborhood) = places[(i + (operation == "Kiralık" ? 0 : 3)) % places.Length];
            var net = type == "Arsa" ? 360 : 42 + 28 * i;
            var input = new JsonObject
            {
                ["transaction"] = operation, ["owner"] = owner.Id, ["type"] = type,
                ["rooms"] = rooms[i], ["gross"] = net + 12, ["net"] = net,
                ["floor"] = type is "Arsa" or "Dükkan" ? 0 : 1, ["floors"] = type == "Arsa" ? 0 : i % 6 + 1,
                ["age"] = i + 2, ["heating"] = heating[i % heating.Length], ["furnished"] = type != "Arsa" && i % 2 == 0,
                ["features"] = type == "Arsa" ? new JsonArray() : new JsonArray(features[i % features.Length]),
                ["province"] = city, ["district"] = district, ["neighborhood"] = neighborhood,
                ["address"] = "Ders sunumu için örnek adres", ["price"] = operation == "Kiralık" ? 16000 + 4500 * i : 2450000 + 675000 * i,
                ["dues"] = type == "Arsa" ? 0 : 300 + 75 * i, ["status"] = status,
                ["description"] = "Ders sunumu için filtre örneği."
            };
            var (data, errors) = forms.Validate("properties", input);
            if (errors.Count > 0)
                throw new InvalidOperationException($"Filtre örneği geçersiz: {city}/{district}/{neighborhood}: {string.Join(", ", errors.Values)}");
            var row = new Emlak();
            EmlakController.ApplyProperty(row, data, owner.Id);
            db.Add(row);
            count++;
        }
    }

    private static Musteri DemoCustomer(string first, string[] roles) => new()
    {
        AdSoyad = first + " Sunum", Aktif = true,
        Bilgiler = new JsonObject
        {
            ["first"] = first, ["last"] = "Sunum", ["roles"] = new JsonArray(roles.Select(role => (JsonNode?)JsonValue.Create(role)).ToArray()),
            ["status"] = "Aktif", ["note"] = "Ders için kurgusal müşteri"
        }.ToJsonString()
    };
}
