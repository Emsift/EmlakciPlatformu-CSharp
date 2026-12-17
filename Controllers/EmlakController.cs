using System.Data;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json.Nodes;
using EmlakciPlatformu.Data;
using EmlakciPlatformu.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static EmlakciPlatformu.Data.FormKurallari;

namespace EmlakciPlatformu.Controllers;

[ApiController, Authorize, Route("api")]
public class EmlakController(EmlakDbContext db, FormKurallari forms) : ControllerBase
{
    private const string Advisor = "advisor";
    private const string Office = "office";
    private const string Active = "Aktif";
    private static string OwnerRole(string operation) => operation == "Satılık" ? "Satan" : "Kiraya Veren";
    private static bool Completed(string status) => status is "Satıldı" or "Kiralandı";
    private static JsonObject[] Closures(JsonObject property) => property["closures"] is JsonArray items
        ? items.OfType<JsonObject>().ToArray() : [];
    private static string Code(string prefix, int id) => $"{prefix}-{id:000000}";
    private static string Money(decimal value) => value.ToString("N2", CultureInfo.GetCultureInfo("tr-TR")) + " TL";
    private void Audit(string module, int id, string action) =>
        db.Add(new IslemKaydi { KullaniciId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
            Modul = module, KayitId = id, Islem = action, Tarih = DateTimeOffset.UtcNow });
    private async Task<IActionResult> Save<T>(T row, int id, Func<T,int> key, string module, string? prefix = null) where T : class
    {
        var national = row is Musteri customer ? Text(Read(customer.Bilgiler), "national") : "";
        await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync() : null;
        try
        {
            if (national.Length > 0)
            {
                var duplicateNational = db.Database.IsSqlServer()
                    ? await db.Database.SqlQuery<int>($"""
                        SELECT [Id] AS [Value] FROM [Musteriler]
                        WHERE [Id] <> {id} AND JSON_VALUE([Bilgiler], '$.national') = {national}
                        """).AnyAsync()
                    : (await db.Musteriler.AsNoTracking().Where(x => x.Id != id).Select(x => x.Bilgiler).ToListAsync())
                        .Any(json => Text(Read(json), "national") == national);
                if (duplicateNational)
                    return UnprocessableEntity(new { errors = new { national = "Bu T.C. kimlik numarası başka bir müşteriye kayıtlı." } });
            }
            if (id == 0) db.Add(row);
            await db.SaveChangesAsync();
            var saved = key(row);
            Audit(module, saved, id == 0 ? "Ekle" : "Güncelle");
            await db.SaveChangesAsync();
            await (transaction ?? db.Database.CurrentTransaction!).CommitAsync();
            return Ok(new { id = saved, code = prefix is null ? null : Code(prefix,saved) });
        }
        catch (Exception ex) when (ex is DbUpdateException or Microsoft.Data.SqlClient.SqlException { Number: 1205 })
        { return Conflict(new { message = "Kayıt çakıştı. Listeyi yenileyip tekrar deneyin." }); }
    }

    [HttpGet("locations")]
    public IActionResult Locations() => Ok(forms.Konumlar);

    [HttpGet("office"), Authorize(Roles = Office)]
    public async Task<IActionResult> GetOffice() => Ok(Read((await db.Isyerleri.FindAsync(1))?.Bilgiler ?? "{}"));

    [HttpPost("office"), Authorize(Roles = Office)]
    public async Task<IActionResult> SaveOffice(JsonObject input)
    {
        var (data, errors) = forms.Validate("office", input);
        if (errors.Count > 0) return UnprocessableEntity(new { errors });
        var row = await db.Isyerleri.FindAsync(1);
        var id = row?.Id ?? 0;
        row ??= new Isyeri { Id = 1 };
        row.Bilgiler = data.ToJsonString();
        return await Save(row, id, x => x.Id, "İşyeri");
    }

    private static JsonObject Customer(Musteri row, bool mask)
    {
        var result = Read(row.Bilgiler);
        result["id"] = row.Id;
        result["code"] = Code("MUS", row.Id);
        if (mask && Text(result,"national") != "") result["national"] = "***";
        return result;
    }

    [HttpGet("customers"), Authorize(Roles = Advisor + "," + Office)]
    public async Task<IActionResult> Customers(string? q, string? role)
    {
        var rows = await db.Musteriler.AsNoTracking().OrderByDescending(x => x.Id).ToListAsync();
        var comparer = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
        var query = q?.Trim() ?? "";
        var phoneQuery = System.Text.RegularExpressions.Regex.IsMatch(query, @"\A[+0-9 ().-]+\z")
            ? PhoneSearchDigits(query) : "";
        return Ok(rows.Select(x => Customer(x,true)).Where(c =>
            (string.IsNullOrEmpty(role) || Choices(c,"roles").Contains(role)) &&
            (query.Length == 0 || (phoneQuery.Length > 0
                ? PhoneSearchDigits(Text(c,"home")).Contains(phoneQuery, StringComparison.Ordinal) ||
                  PhoneSearchDigits(Text(c,"mobile")).Contains(phoneQuery, StringComparison.Ordinal)
                : comparer.IndexOf(Text(c,"first")+" "+Text(c,"last"),query,CompareOptions.IgnoreCase) >= 0))));
    }

    private static string PhoneSearchDigits(string value)
    {
        var digits = new string(value.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 12 && digits.StartsWith("90", StringComparison.Ordinal)) return digits[2..];
        return digits.Length == 11 && digits[0] == '0' ? digits[1..] : digits;
    }

    [HttpGet("customers/{id:int}"), Authorize(Roles = Advisor + "," + Office)]
    public async Task<IActionResult> GetCustomer(int id)
    {
        var row = await db.Musteriler.FindAsync(id);
        if (row is null) return NotFound(new { message = "Müşteri bulunamadı." });
        var data = Customer(row,false);
        var properties = await db.Emlaklar.AsNoTracking().Select(x => new { x.Id, x.Bilgiler }).ToListAsync();
        var history = properties.SelectMany(p => Closures(Read(p.Bilgiler))
            .Where(c => Id(c,"customer") == id || Id(c,"owner") == id)
            .Select(c => new JsonObject { ["propertyId"] = p.Id, ["code"] = Code("EML",p.Id),
                ["status"] = Text(c,"status"), ["date"] = Text(c,"date"), ["customerName"] = Text(c,"customerName") }));
        data["history"] = new JsonArray(history.OrderByDescending(c => Text(c,"date")).ToArray());
        return Ok(data);
    }

    [HttpPost("customers"), HttpPost("customers/{id:int}"), Authorize(Roles = Advisor + "," + Office)]
    public async Task<IActionResult> SaveCustomer(JsonObject input, int id = 0)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var row = id == 0 ? new Musteri() : await db.Musteriler.FindAsync(id);
        if (row is null) return NotFound(new { message = "Müşteri bulunamadı." });
        if (id == 0) input["status"] = Active;
        var (data, errors) = forms.Validate("customers", input, creating: id == 0);
        var mobile = Text(data,"mobile");
        var national = Text(data,"national");
        if (id != 0 && mobile == "" && Text(data,"home") == "") errors["mobile"] = "En az bir telefon zorunludur.";
        if (id != 0)
        {
            var previous = Read(row.Bilgiler);
            if (mobile == "" && (!string.IsNullOrWhiteSpace(row.CepTelefonu) || Text(previous,"mobile") != ""))
                errors["mobile"] = "Kayıtlı cep telefonu boş bırakılamaz.";
            if (national == "" && Text(previous,"national") != "")
                errors["national"] = "Kayıtlı T.C. kimlik numarası boş bırakılamaz.";
        }
        if (national != "" && !ValidNationalId(national)) errors["national"] = "Geçerli bir T.C. kimlik numarası girin.";
        var active = Text(data,"status") == Active;
        var duplicate = mobile == "" || !active ? 0 : await db.Musteriler.Where(x => x.Id != id && x.Aktif && x.CepTelefonu == mobile)
            .Select(x => x.Id).FirstOrDefaultAsync();
        if (duplicate != 0) errors["mobile"] = $"Bu telefon {Code("MUS",duplicate)} müşterisine ait.";
        if (id != 0 && !errors.ContainsKey("roles"))
        {
            var roles = Choices(data,"roles");
            var missingSale = !roles.Contains("Satan");
            var missingRent = !roles.Contains("Kiraya Veren");
            var blocked = await db.Emlaklar.Where(x => x.SahipId == id && x.Durum == Active &&
                ((missingSale && x.IslemTipi == "Satılık") || (missingRent && x.IslemTipi == "Kiralık")))
                .OrderBy(x => x.Id).Select(x => x.Id).Take(6).ToListAsync();
            if (blocked.Count > 0)
                errors["roles"] = $"Önce bu role bağlı aktif emlakları pasife alın: {string.Join(", ", blocked.Take(5).Select(x => Code("EML",x)))}{(blocked.Count > 5 ? " ve diğerleri" : "")}.";
        }
        if (errors.Count > 0) return UnprocessableEntity(new { errors, duplicate });
        row.AdSoyad = Text(data,"first")+" "+Text(data,"last");
        row.CepTelefonu = mobile == "" ? null : mobile;
        row.Aktif = active;
        row.Bilgiler = data.ToJsonString();
        return await Save(row,id,x=>x.Id,"Müşteri","MUS");
    }

    [HttpDelete("customers/{id:int}"), Authorize(Roles = Advisor + "," + Office)]
    public async Task<IActionResult> DeleteCustomer(int id)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var row = await db.Musteriler.FindAsync(id);
        if (row is null) return NotFound(new { message = "Müşteri bulunamadı." });
        if (await db.Emlaklar.AnyAsync(x => x.SahipId == id) || await db.AramaTalepleri.AnyAsync(x => x.MusteriId == id))
            return Conflict(new { message = "Bağlı emlak veya arama kaydı olan müşteriyi Pasif olarak güncelleyin." });
        var properties = await db.Emlaklar.AsNoTracking().Select(x => x.Bilgiler).ToListAsync();
        if (properties.Any(p => Closures(Read(p)).Any(c => Id(c,"customer") == id || Id(c,"owner") == id)))
            return Conflict(new { message = "İşlem geçmişi olan müşteriyi Pasif olarak güncelleyin." });
        db.Remove(row);
        Audit("Müşteri",id,"Sil");
        try { await db.SaveChangesAsync(); await transaction.CommitAsync(); }
        catch (Exception ex) when (ex is DbUpdateException or Microsoft.Data.SqlClient.SqlException { Number: 1205 })
        { return Conflict(new { message = "Müşteri bir kayda bağlı olduğu için silinemedi." }); }
        return Ok(new { message = "Müşteri silindi." });
    }

    private static JsonObject Property(Emlak row)
    {
        var result = ReadProperty(row.Bilgiler);
        result["id"] = row.Id;
        result["code"] = Code("EML",row.Id);
        result["ownerName"] = row.Sahip?.AdSoyad;
        result["ownerInactive"] = row.Sahip?.Aktif == false;
        return result;
    }

    [HttpGet("properties"), Authorize(Roles = Advisor + "," + Office)]
    public async Task<IActionResult> Properties(string? type, string? transaction, string? status, string? district, string? number, string? province = null)
    {
        var query = db.Emlaklar.AsNoTracking().Include(x => x.Sahip).AsQueryable();
        if (!string.IsNullOrWhiteSpace(number))
        {
            var code = number.Trim();
            if (code.StartsWith("EML-", StringComparison.OrdinalIgnoreCase)) code = code[4..];
            if (!int.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out var propertyId) || propertyId < 1)
                return BadRequest(new { message = "Emlak numarasını EML-000001 veya 1 biçiminde girin." });
            query = query.Where(x => x.Id == propertyId);
        }
        if (!string.IsNullOrEmpty(transaction)) query = query.Where(x => x.IslemTipi == transaction);
        if (!string.IsNullOrEmpty(status)) query = query.Where(x => x.Durum == status);
        if (!string.IsNullOrEmpty(district)) query = query.Where(x => x.Ilce == district);
        return Ok((await query.OrderByDescending(x => x.Id).ToListAsync()).Select(Property)
            .Where(p => (string.IsNullOrEmpty(type) || Text(p,"type") == type) &&
                (string.IsNullOrEmpty(province) || Text(p,"province") == province)));
    }

    [HttpGet("properties/{id:int}"), Authorize(Roles = Advisor + "," + Office)]
    public async Task<IActionResult> GetProperty(int id) => await db.Emlaklar.Include(x => x.Sahip).SingleOrDefaultAsync(x => x.Id == id) is { } row
        ? Ok(Property(row)) : NotFound(new { message = "Emlak bulunamadı." });

    [HttpPost("properties"), HttpPost("properties/{id:int}"), Authorize(Roles = Advisor + "," + Office)]
    public async Task<IActionResult> SaveProperty(JsonObject input, int id = 0)
    {
        await using var dbTransaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (id == 0) input["status"] = Active;
        var (data, errors) = forms.Validate("properties", input);
        var row = id == 0 ? new Emlak() : await db.Emlaklar.FindAsync(id);
        if (row is null) return NotFound(new { message = "Emlak bulunamadı." });
        var owner = Id(data,"owner");
        var transaction = Text(data,"transaction");
        var status = Text(data,"status");
        var person = await db.Musteriler.FindAsync(owner);
        var closingExisting = id != 0 && owner == row.SahipId && transaction == row.IslemTipi && status != Active;
        if (!closingExisting)
        {
            var role = OwnerRole(transaction);
            if (person?.Aktif != true) errors["owner"] = "Aktif bir müşteri seçin.";
            else if (!ValidPersonName(person.AdSoyad)) errors["owner"] = "Önce müşteri kaydındaki adı yalnızca harf ve boşluk içerecek şekilde düzeltin.";
            else if (!Choices(Read(person.Bilgiler),"roles").Contains(role))
                errors["owner"] = $"Müşterinin {role} rolü olmalıdır.";
        }
        if ((transaction == "Satılık" && status == "Kiralandı") || (transaction == "Kiralık" && status == "Satıldı"))
            errors["status"] = "Bu durum seçilen işlem tipiyle uyumlu değil.";
        if (Number(data,"net") > Number(data,"gross")) errors["net"] = "Net metrekare brüt metrekareyi aşamaz.";
        if (Number(data,"floor") > Number(data,"floors")) errors["floor"] = "Bulunduğu kat bina kat sayısını aşamaz.";
        var history = Read(row.Bilgiler)["closures"]?.DeepClone() as JsonArray ?? new JsonArray();
        var previous = history.OfType<JsonObject>().LastOrDefault();
        var closureCustomer = Id(input,"closureCustomer");
        var closureDate = Text(input,"closureDate");
        var newClosure = status != row.Durum;
        var backfillClosure = Text(previous?["status"]) != status && (closureCustomer != 0 || closureDate != "");
        if (Completed(status) && (newClosure || backfillClosure))
        {
            var role = status == "Satıldı" ? "Alan (Alıcı)" : "Kiralayan (Kiracı)";
            var counterparty = await db.Musteriler.FindAsync(closureCustomer);
            if (counterparty?.Aktif != true || closureCustomer == owner || !Choices(Read(counterparty.Bilgiler),"roles").Contains(role))
                errors["closureCustomer"] = $"Emlak sahibinden farklı, aktif bir {role} seçin.";
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow,"Europe/Istanbul").Date);
            if (!DateOnly.TryParseExact(closureDate,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date) || date > today)
                errors["closureDate"] = "Bugün veya daha önceki geçerli bir işlem tarihi girin.";
            if (errors.Count == 0)
                history.Add(new JsonObject { ["status"] = status, ["date"] = closureDate, ["customer"] = closureCustomer,
                    ["customerName"] = counterparty!.AdSoyad, ["owner"] = owner });
        }
        if (errors.Count > 0) return UnprocessableEntity(new { errors });
        if (history.Count > 0) data["closures"] = history;
        ApplyProperty(row,data,owner);
        return await Save(row,id,x=>x.Id,"Emlak","EML");
    }

    internal static void ApplyProperty(Emlak row, JsonObject data, int owner)
    {
        data["owner"] = owner;
        row.SahipId = owner;
        row.Durum = Text(data,"status");
        row.IslemTipi = Text(data,"transaction");
        row.Ilce = Text(data,"district");
        row.Fiyat = Number(data,"price")!.Value;
        row.NetMetrekare = Number(data,"net")!.Value;
        row.Bilgiler = data.ToJsonString();
    }

    private static bool Matches(JsonObject q, Emlak row, int customer)
    {
        if (!row.Sahip.Aktif || row.Durum != Active || row.IslemTipi != Text(q,"transaction") || row.SahipId == customer) return false;
        if (!Choices(Read(row.Sahip.Bilgiler),"roles").Contains(OwnerRole(row.IslemTipi))) return false;
        var data = Read(row.Bilgiler);
        if (Text(data,"type") == "Arsa" && (Choices(q,"rooms").Length > 0 || Text(q,"heating") != "" ||
            new[] { "minFloor", "maxFloor", "minFloors", "maxFloors" }.Any(key => Number(q,key) is not null))) return false;
        return new[] { "type", "rooms" }.All(k => Choices(q,k).Length == 0 || Choices(q,k).Contains(Text(data,k))) &&
            new[] { "province", "district", "heating" }.All(k => Text(q,k) == "" || Text(q,k) == Text(data,k)) &&
            new[] { ("Area","net"), ("Price","price"), ("Floor","floor"), ("Floors","floors") }.All(pair =>
                (Number(q,"min"+pair.Item1) is not decimal min || Number(data,pair.Item2) >= min) &&
                (Number(q,"max"+pair.Item1) is not decimal max || Number(data,pair.Item2) <= max));
    }

    [HttpPost("search"), Authorize(Roles = Advisor + "," + Office)]
    public async Task<IActionResult> Search(JsonObject input)
    {
        var (data,errors) = forms.Validate("search", input);
        var id = Id(data,"customer");
        var customer = await db.Musteriler.FindAsync(id);
        var roles = customer is null ? [] : Choices(Read(customer.Bilgiler),"roles");
        var canBuy = roles.Contains("Alan (Alıcı)");
        var canRent = roles.Contains("Kiralayan (Kiracı)");
        var transaction = Text(data,"transaction");
        if (customer?.Aktif != true || (!canBuy && !canRent))
            errors["customer"] = "Aktif bir alıcı veya kiracı seçin.";
        else if ((transaction == "Satılık" && !canBuy) || (transaction == "Kiralık" && !canRent))
            errors["transaction"] = canBuy ? "Bu müşteri için Satılık seçin." : "Bu müşteri için Kiralık seçin.";
        foreach (var key in new[] { "Area", "Price", "Floor", "Floors" })
            if (Number(data,"min"+key) > Number(data,"max"+key)) errors["max"+key] = "En yüksek değer en düşük değerden küçük olamaz.";
        if (Number(data,"minFloor") > Number(data,"maxFloors"))
            errors["minFloor"] = "En düşük daire katı, aranan en yüksek bina kat sayısını aşamaz.";
        if (errors.Count > 0) return UnprocessableEntity(new { errors });
        var request = new AramaTalebi { MusteriId = id, Kriterler = data.ToJsonString(), Tarih = DateTimeOffset.UtcNow };
        await using var tx = await db.Database.BeginTransactionAsync();
        db.Add(request);
        await db.SaveChangesAsync();
        Audit("Arama",request.Id,"Ekle");
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        var rows = await db.Emlaklar.AsNoTracking().Include(x => x.Sahip)
            .Where(x => x.Sahip.Aktif && x.Durum == Active && x.IslemTipi == transaction && x.SahipId != id)
            .OrderByDescending(x => x.Id).ToListAsync();
        return Ok(new { id = request.Id, results = rows.Where(p => Matches(data,p,id)).Select(Property) });
    }

    [HttpGet("report/{requestId:int}/{id:int}"), HttpGet("report/{requestId:int}/{id:int}/pdf"), Authorize(Roles = Advisor + "," + Office)]
    public async Task<IActionResult> Report(int requestId,int id)
    {
        var request = await db.AramaTalepleri.Include(x=>x.Musteri).SingleOrDefaultAsync(x=>x.Id==requestId);
        var row = await db.Emlaklar.Include(x => x.Sahip).SingleOrDefaultAsync(x => x.Id == id);
        if (request is null || !request.Musteri.Aktif || row is null || !Matches(Read(request.Kriterler),row,request.MusteriId))
            return NotFound(new { message = "Yazdırılacak sonuç bulunamadı." });
        var o = Read((await db.Isyerleri.FindAsync(1))?.Bilgiler ?? "{}");
        var p = ReadProperty(row.Bilgiler);
        string Get(string key) => Text(p,key);
        var name = Text(o,"name") is { Length: > 0 } n ? n : "Emlakçı Platformu";
        var contact = string.Join(" · ",new[]{"phone","email","website"}.Select(k=>Text(o,k)).Where(v=>v!=""));
        var address = string.Join(", ",new[]{"address","district","province"}.Select(k=>Text(o,k)).Where(v=>v!=""));
        var date = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow,"Europe/Istanbul").ToString("dd.MM.yyyy");
        var customer = request.Musteri.AdSoyad;
        var code = Code("EML",row.Id);
        string[][] entries = [
            ["İşlem / tür",row.IslemTipi+" / "+Get("type")],
            ["Konum",string.Join(", ",Get("neighborhood"),Get("district"),Get("province"))], ["Açık adres",Get("address")],
            ["Brüt / net",Get("gross")+" / "+Get("net")+" m²"], ["Oda / kat",Get("rooms")==""?"":Get("rooms")+" / "+Get("floor")],
            ["Isınma",Get("heating")], ["Fiyat / kira",Money(row.Fiyat)],
            ["Aidat",Number(p,"dues") is decimal dues ? Money(dues) : ""], ["Eşyalı",Get("type")=="Arsa"?"":Get("furnished")=="true"?"Evet":"Hayır"],
            ["Ek özellikler",string.Join(", ", Choices(p,"features"))], ["Açıklama",Get("description")]];
        var lines = new[]{name,contact,address,"Emlak Bilgi Formu","Tarih: "+date,"Talep sahibi: "+customer,"Emlak No: "+code}
            .Concat(entries.Where(e=>e[1]!="").Select(e=>e[0]+": "+e[1]));
        var (pdfLines, shortened) = PdfCikti.Layout(lines);
        if (Request.Path.Value!.EndsWith("/pdf",StringComparison.Ordinal))
            return File(PdfCikti.Create(pdfLines),"application/pdf",code+".pdf");
        return Ok(new { name,contact,address,date,customer,code,entries,pdfShortened = shortened });
    }
}








