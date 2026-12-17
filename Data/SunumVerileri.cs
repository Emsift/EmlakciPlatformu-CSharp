using EmlakciPlatformu.Controllers;
using EmlakciPlatformu.Models;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;

namespace EmlakciPlatformu.Data;

public static class SunumVerileri
{
    public static async Task<(int Musteri, int Emlak)> Yukle(EmlakDbContext db)
    {
        const string batch = "ders-portfoyu-v2";
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (await db.OrnekVeriPaketleri.AnyAsync(x => x.Ad == batch)) return (0,0);
        var people = new (string Ad,string Soyad,string[] Roles)[]
        {
            ("Selin","Örnek",["Satan","Kiraya Veren"]),("Mert","Örnek",["Satan","Kiraya Veren"]),
            ("Elif","Örnek",["Satan","Kiraya Veren"]),("Arda","Örnek",["Satan","Kiraya Veren"]),
            ("Derya","Örnek",["Satan","Kiraya Veren"]),("Ece","Örnek",["Satan","Kiraya Veren"]),
            ("Burak","Örnek",["Alan (Alıcı)"]),("Nil","Örnek",["Kiralayan (Kiracı)"]),
            ("Sena","Örnek",["Alan (Alıcı)","Kiralayan (Kiracı)"]),("Emre","Örnek",["Kiralayan (Kiracı)"]),
            ("Deniz","Demo",["Alan (Alıcı)"]),("Ada","Örnek",["Alan (Alıcı)","Kiralayan (Kiracı)"])
        };
        var customers = people.Select((person,i) => new Musteri
        {
            AdSoyad = person.Ad+" "+person.Soyad, Aktif = true,
            Bilgiler = new JsonObject {
                ["first"]=person.Ad,["last"]=person.Soyad,["roles"]=new JsonArray(person.Roles.Select(r=>(JsonNode?)JsonValue.Create(r)).ToArray()),
                ["home"]=(200+i).ToString("D10"),["mobile"]="",["status"]="Aktif",["national"]="",["email"]="",
                ["address"]="",["note"]="Ders sunumu için kurgusal müşteri"
            }.ToJsonString()
        }).ToArray();
        db.AddRange(customers);
        await db.SaveChangesAsync();

        var portfolio = new (string District,string Neighborhood,string Type,string Rooms,int Net,int Price,string Status)[]
        {
            ("Kadıköy","Moda","Daire","2+1",90,27000,"Aktif"),("Kadıköy","Caferağa","Daire","2+1",82,23500,"Aktif"),
            ("Kadıköy","Göztepe","Daire","3+1",118,32500,"Aktif"),("Kadıköy","Göztepe","Daire","1+1",58,19500,"Aktif"),
            ("Kadıköy","Suadiye","Daire","2+1",87,24500,"Kiralandı"),("Kadıköy","Koşuyolu","Daire","2+1",84,25800,"Aktif"),
            ("Üsküdar","Kuzguncuk","Daire","2+1",78,22500,"Aktif"),("Üsküdar","Acıbadem","Daire","3+1",108,29000,"Aktif"),
            ("Üsküdar","Altunizade","Ofis","2+1",94,32000,"Aktif"),("Ataşehir","İçerenköy","Daire","1+1",61,18500,"Aktif"),
            ("Ataşehir","Atatürk","Daire","2+1",88,24000,"Pasif"),("Beşiktaş","Ortaköy","Daire","2+1",85,34200,"Aktif"),
            ("Şişli","Fulya","Daire","2+1",91,28500,"Aktif"),("Bakırköy","Yeşilköy","Daire","3+1",120,34000,"Kiralandı"),
            ("Kadıköy","Fenerbahçe","Daire","2+1",92,5100000,"Aktif"),("Kadıköy","Göztepe","Daire","3+1",120,6150000,"Aktif"),
            ("Kadıköy","Suadiye","Daire","2+1",86,4800000,"Satıldı"),("Üsküdar","Acıbadem","Daire","2+1",84,4250000,"Aktif"),
            ("Ataşehir","Küçükbakkalköy","Daire","3+1",110,4900000,"Aktif"),("Beşiktaş","Levent","Ofis","3+1",126,7350000,"Aktif"),
            ("Şişli","Esentepe","Ofis","2+1",96,5600000,"Pasif"),("Bakırköy","Yeşilköy","Daire","3+1",124,6300000,"Aktif")
        };

        foreach (var (item,i) in portfolio.Select((item,i)=>(item,i)))
        {
            var rental=i<14;
            var data=new JsonObject {
                ["transaction"]=rental?"Kiralık":"Satılık",["type"]=item.Type,["gross"]=item.Net+15,["net"]=item.Net,
                ["rooms"]=item.Rooms,["floor"]=i%5+1,["floors"]=6,["age"]=i%18+2,
                ["heating"]=i%2==0?"Merkezi":"Doğalgaz (Kombi)",["province"]="İstanbul",["district"]=item.District,
                ["neighborhood"]=item.Neighborhood,["address"]="Ders sunumu için örnek adres",["price"]=item.Price,
                ["dues"]=550+(i%5)*150,["furnished"]=rental&&i%3==0,
                ["features"]=i%2==0?new JsonArray("Balkon","Asansör"):new JsonArray("Otopark"),
                ["status"]=item.Status,["description"]="Ders sunumu için örnek portföy kaydı"
            };
            var property = new Emlak();
            EmlakController.ApplyProperty(property,data,customers[i%6].Id);
            db.Add(property);
        }
        db.Add(new OrnekVeriPaketi { Ad=batch });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return (customers.Length,portfolio.Length);
    }
}


