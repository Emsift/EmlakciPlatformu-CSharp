using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace EmlakciPlatformu.Data;

public class FormKurallari(IWebHostEnvironment env)
{
    public JsonObject Konumlar { get; } = JsonNode.Parse(File.ReadAllText(Path.Combine(env.ContentRootPath, "locations.json")))!.AsObject();
    private readonly JsonObject _fields = JsonNode.Parse(File.ReadAllText(Path.Combine(env.ContentRootPath, "fields.json")))!.AsObject();
    private static readonly HashSet<string> LandExcluded = ["rooms", "floor", "floors", "age", "heating", "furnished", "features", "dues"];

    public static string Text(JsonNode? node) => node?.ToString().Trim() ?? "";
    public static string Text(JsonObject data, string key) => Text(data[key]);
    public static int Id(JsonObject data, string key) => int.TryParse(Text(data, key), out var id) && id > 0 ? id : 0;
    public static decimal? Number(JsonObject data, string key) => decimal.TryParse(Text(data, key), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
    public static string[] Choices(JsonObject data, string key) => data[key] is JsonArray a ? a.Select(Text).ToArray() : [];
    public static JsonObject Read(string data) => JsonNode.Parse(data)!.AsObject();
    public static JsonObject ReadProperty(string json)
    {
        var data = Read(json);
        if (Text(data,"type") == "Arsa")
            foreach (var field in LandExcluded) data.Remove(field);
        return data;
    }

    public (JsonObject Data, Dictionary<string, string> Errors) Validate(string section, JsonObject input, bool creating = false)
    {
        var data = new JsonObject();
        var errors = new Dictionary<string, string>();
        foreach (var node in _fields[section]!.AsArray())
        {
            var f = node!.AsObject();
            var id = Text(f, "id");
            if (section == "properties" && Text(input, "type") == "Arsa" && LandExcluded.Contains(id)) continue;
            var kind = Text(f, "kind");
            var required = f["required"]!.GetValue<bool>() || (creating && f["requiredOnCreate"]?.GetValue<bool>() == true);
            var value = input[id] is JsonValue ? Text(input, id) : "";
            if (kind == "multi")
            {
                var selected = Choices(input, id).Where(s => s.Length > 0).Distinct().ToArray();
                data[id] = new JsonArray(selected.Select(s => (JsonNode?)JsonValue.Create(s)).ToArray());
                if (required && selected.Length == 0) errors[id] = "En az bir seçenek seçin.";
                else if (selected.Except(Choices(f, "choices")).Any()) errors[id] = "Geçerli bir seçenek seçin.";
                continue;
            }
            if (kind == "check") { data[id] = value == "true"; continue; }
            data[id] = value;
            if (value == "")
            {
                if (required) errors[id] = "Bu alan zorunludur.";
                continue;
            }
            if (kind == "tel")
            {
                var phone = NormalizePhone(value);
                if (!ValidPhone(phone,id))
                    errors[id] = id switch
                    {
                        "mobile" => "5 ile başlayan 10 haneli bir cep telefonu girin.",
                        "home" or "fax" => "Alan koduyla birlikte 10 haneli bir sabit hat numarası girin.",
                        _ => "Alan koduyla birlikte geçerli biçimde 10 haneli bir telefon numarası girin."
                    };
                else data[id] = phone;
            }
            else if (kind == "number")
            {
                var n = Number(data, id);
                if (n is null || Math.Abs(n.Value) > 9999999999999999m ||
                    n < Number(f, "min") || n > Number(f, "max") ||
                    (Number(f, "step") == 1 && n % 1 != 0) ||
                    (Number(f, "step") == 0.01m && decimal.Round(n.Value, 2) != n))
                    errors[id] = "Geçerli bir sayı girin.";
                else data[id] = n.Value;
            }
            else if (f["choices"] is JsonArray && !Choices(f, "choices").Contains(value))
                errors[id] = "Listeden geçerli bir seçenek seçin.";
            else if (Id(f, "digits") is var digits && digits > 0 && (value.Length != digits || value.Any(c => !char.IsAsciiDigit(c))))
                errors[id] = digits + " haneli rakam girin.";
            else if (id == "tax" && value.All(c => c == '0')) errors[id] = "Vergi numarası yalnızca sıfırlardan oluşamaz.";
            else if (value.Length > (Number(f, "max") ?? 2000)) errors[id] = "Girdi izin verilen uzunluğu aşıyor.";
            else if (f["lettersOnly"]?.GetValue<bool>() == true && !ValidPersonName(value))
                errors[id] = "Yalnızca harf ve boşluk kullanın.";
            else if (kind == "email" && !Regex.IsMatch(value, @"^[^\s@]+@[^\s@]+\.[^\s@]+$")) errors[id] = "Geçerli bir e-posta girin.";
            else if (kind == "url" && (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")))
                errors[id] = "Geçerli bir web adresi girin.";
        }
        var province = Text(data, "province");
        var district = Text(data, "district");
        var neighborhood = Text(data, "neighborhood");
        if (province.Length > 0 && Konumlar[province] is null) errors["province"] = "Geçerli bir il seçin.";
        if (district.Length > 0 && Konumlar[province]?[district] is null) errors["district"] = "Seçilen ile ait bir ilçe seçin.";
        if (neighborhood.Length > 0 && !(Konumlar[province]?[district] is JsonArray options && options.Any(n => Text(n) == neighborhood)))
            errors["neighborhood"] = "Seçilen ilçeye ait bir mahalle seçin.";
        return (data, errors);
    }

    private static string NormalizePhone(string value)
    {
        if (!Regex.IsMatch(value, @"\A(?:\+90)?[0-9 ()\u00A0.-]+\z")) return "";
        var digits = new string(value.Where(char.IsAsciiDigit).ToArray());
        if (value.StartsWith('+')) return digits.Length == 12 ? digits[2..] : "";
        return digits.Length == 11 && digits[0] == '0' ? digits[1..] : digits;
    }

    public static bool ValidPhone(string digits, string field)
    {
        if (digits.Length != 10 || digits.All(c => c == digits[0])) return false;
        var landline = digits[0] is '2' or '3' or '4';
        return field switch
        {
            "mobile" => digits[0] == '5',
            "home" or "fax" => landline,
            _ => landline || digits[0] == '5' || digits.StartsWith("850", StringComparison.Ordinal)
        };
    }

    public static bool ValidPersonName(string value) =>
        Regex.IsMatch(value, @"\A\p{L}[\p{L}\p{M}]*(?: +\p{L}[\p{L}\p{M}]*)*\z");

    public static bool ValidNationalId(string value)
    {
        if (value.Length != 11 || value[0] == '0' || value.Any(c => !char.IsAsciiDigit(c))) return false;
        int D(int i) => value[i] - '0';
        var odd = D(0) + D(2) + D(4) + D(6) + D(8);
        var even = D(1) + D(3) + D(5) + D(7);
        return ((odd * 7 - even) % 10 + 10) % 10 == D(9) && value.Take(10).Sum(c => c - '0') % 10 == D(10);
    }
}



