using EmlakciPlatformu.Controllers;
using EmlakciPlatformu.Models;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;

namespace EmlakciPlatformu.Data;

public static class SehirPortfoyu
{
    public static async Task<(int Musteri, int Emlak)> Yukle(EmlakDbContext db)
    {
        const string batch = "ders-sehir-portfoyu-v1";
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (await db.OrnekVeriPaketleri.AnyAsync(x => x.Ad == batch)) return (0, 0);

        string[] names = ["Aylin", "Doruk", "Cemre", "Onur", "İpek", "Barış", "Pelin", "Kaan"];
        var owners = names.Select((name, i) => new Musteri
        {
            AdSoyad = name + " Demo", Aktif = true,
            Bilgiler = new JsonObject
            {
                ["first"] = name, ["last"] = "Demo", ["roles"] = new JsonArray("Satan", "Kiraya Veren"),
                ["home"] = (300 + i).ToString("D10"), ["mobile"] = "", ["status"] = "Aktif",
                ["national"] = "", ["email"] = "", ["address"] = "", ["note"] = "Ders için kurgusal müşteri"
            }.ToJsonString()
        }).ToArray();
        db.AddRange(owners);
        await db.SaveChangesAsync();

        var portfolio = new (string City, string District, string Neighborhood, string Type, string Rooms, int Net, int Price, string Operation, string Status)[]
        {
            ("Ankara","Çankaya","Ayrancı","Daire","2+1",84,22000,"Kiralık","Aktif"),
            ("Ankara","Çankaya","Bahçelievler","Daire","2+1",91,24500,"Kiralık","Aktif"),
            ("Ankara","Keçiören","Etlik","Daire","1+1",62,15500,"Kiralık","Kiralandı"),
            ("Ankara","Yenimahalle","Batıkent","Daire","3+1",116,3650000,"Satılık","Aktif"),
            ("Ankara","Çankaya","Kızılay","Ofis","2+1",88,4200000,"Satılık","Satıldı"),
            ("Ankara","Keçiören","Ovacık","Daire","3+1",108,3250000,"Satılık","Aktif"),
            ("İzmir","Karşıyaka","Bostanlı","Daire","2+1",90,25900,"Kiralık","Aktif"),
            ("İzmir","Karşıyaka","Aksoy","Daire","2+1",78,22750,"Kiralık","Aktif"),
            ("İzmir","Bornova","Kazımdirik","Daire","1+1",58,18800,"Kiralık","Aktif"),
            ("İzmir","Konak","Alsancak","Ofis","2+1",96,5200000,"Satılık","Aktif"),
            ("İzmir","Karşıyaka","Mavişehir","Daire","3+1",118,6300000,"Satılık","Aktif"),
            ("İzmir","Bornova","Erzene","Daire","2+1",83,3750000,"Satılık","Pasif"),
            ("Bursa","Nilüfer","Görükle","Daire","2+1",78,16900,"Kiralık","Aktif"),
            ("Bursa","Nilüfer","İhsaniye","Daire","2+1",91,19900,"Kiralık","Aktif"),
            ("Bursa","Osmangazi","Çekirge","Daire","3+1",105,21000,"Kiralık","Pasif"),
            ("Bursa","Nilüfer","Balat","Daire","3+1",120,4450000,"Satılık","Aktif"),
            ("Bursa","Osmangazi","Altıparmak","Daire","2+1",86,2780000,"Satılık","Aktif"),
            ("Bursa","Osmangazi","Çekirge","Daire","3+1",101,3150000,"Satılık","Satıldı"),
            ("Antalya","Konyaaltı","Arapsuyu","Daire","2+1",86,23750,"Kiralık","Aktif"),
            ("Antalya","Konyaaltı","Hurma","Daire","2+1",93,25750,"Kiralık","Aktif"),
            ("Antalya","Muratpaşa","Fener","Daire","1+1",64,19900,"Kiralık","Kiralandı"),
            ("Antalya","Konyaaltı","Liman","Daire","3+1",122,5700000,"Satılık","Aktif"),
            ("Antalya","Muratpaşa","Bahçelievler","Daire","2+1",88,4100000,"Satılık","Aktif"),
            ("Antalya","Muratpaşa","Fener","Daire","3+1",117,5300000,"Satılık","Pasif")
        };

        foreach (var (item, i) in portfolio.Select((item, i) => (item, i)))
        {
            var row = new Emlak();
            var data = new JsonObject
            {
                ["transaction"] = item.Operation, ["type"] = item.Type, ["rooms"] = item.Rooms,
                ["gross"] = item.Net + 14, ["net"] = item.Net, ["floor"] = i % 5 + 1, ["floors"] = 6,
                ["age"] = i % 13 + 2, ["heating"] = item.City == "Antalya" ? "Klima" : i % 2 == 0 ? "Merkezi" : "Doğalgaz (Kombi)",
                ["province"] = item.City, ["district"] = item.District, ["neighborhood"] = item.Neighborhood,
                ["address"] = "Ders sunumu için örnek adres", ["price"] = item.Price, ["dues"] = 450 + 100 * (i % 7),
                ["furnished"] = item.Operation == "Kiralık" && i % 2 == 0, ["features"] = i % 2 == 0 ? new JsonArray("Balkon", "Asansör") : new JsonArray("Otopark"),
                ["status"] = item.Status, ["description"] = "Ders sunumu için şehir portföyü"
            };
            EmlakController.ApplyProperty(row, data, owners[(i / 6) * 2 + i % 2].Id);
            db.Add(row);
        }
        db.Add(new OrnekVeriPaketi { Ad = batch });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return (owners.Length, portfolio.Length);
    }
}


