using System.Text.Json.Nodes;
using EmlakciPlatformu.Controllers;
using EmlakciPlatformu.Models;
using Microsoft.EntityFrameworkCore;
using static EmlakciPlatformu.Data.FormKurallari;

namespace EmlakciPlatformu.Data;

public static class OrnekVeriler
{
    public static async Task Yukle(EmlakDbContext db)
    {
        const string batch = "ders-ornekleri-v1";
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (await db.OrnekVeriPaketleri.AnyAsync(x => x.Ad == batch)) return;
        if (!await db.Isyerleri.AnyAsync())
            db.Add(new Isyeri { Id=1, Bilgiler = """
                {"name":"Örnek Emlak Ofisi","officer":"Örnek Yetkili","province":"İstanbul","district":"Kadıköy","address":"Örnek ofis adresi","phone":"0000000100","fax":"","tax":"0000000001","email":"ofis@example.test","website":""}
                """ });
        Musteri Person(string first, params string[] roles) => new()
        {
            AdSoyad = first+" Örnek", Aktif=true,
            Bilgiler = new JsonObject { ["first"]=first, ["last"]="Örnek", ["roles"]=new JsonArray(roles.Select(r=>(JsonNode?)JsonValue.Create(r)).ToArray()),
                ["status"]="Aktif",["home"]="0000000199",["mobile"]="",["email"]="",["national"]="",["address"]="",["note"]="Ders için örnek kayıt" }.ToJsonString()
        };
        var owner = Person("Ayşe","Kiraya Veren","Satan");
        db.AddRange(owner,Person("Mehmet","Kiralayan (Kiracı)"),Person("Deniz","Alan (Alıcı)"));
        await db.SaveChangesAsync();
        var template = Read("""
            {"transaction":"Kiralık","type":"Daire","gross":100,"net":85,"rooms":"2+1","floor":2,"floors":5,"age":8,"heating":"Merkezi","province":"İstanbul","district":"Kadıköy","neighborhood":"Caferağa","address":"Örnek adres","price":20000,"dues":600,"furnished":false,"features":["Balkon"],"status":"Aktif","description":"Ders için örnek kayıt"}
            """);
        foreach (var (district, price, operation, status) in new[] {
            ("Caferağa",20000,"Kiralık","Aktif"),("Göztepe",24500,"Kiralık","Aktif"),
            ("Suadiye",4500000,"Satılık","Aktif"),("Fenerbahçe",18000,"Kiralık","Kiralandı")
        })
        {
            var data=template.DeepClone().AsObject();
            data["neighborhood"]=district; data["price"]=price; data["transaction"]=operation; data["status"]=status;
            var row=new Emlak();
            EmlakController.ApplyProperty(row,data,owner.Id);
            db.Add(row);
        }
        db.Add(new OrnekVeriPaketi { Ad=batch });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}



