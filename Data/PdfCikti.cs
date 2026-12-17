using System.Text;
using System.Text.RegularExpressions;

namespace EmlakciPlatformu.Data;

public static class PdfCikti
{
    private static readonly Dictionary<char, byte> Turkish = new()
    {
        ['Ğ']=208, ['ğ']=240, ['İ']=221, ['ı']=253, ['Ş']=222, ['ş']=254
    };

    private const int MaxLines = 47;
    private const string ShorteningNote = "Uzun metin kısaltıldı. Tam bilgi emlak kaydında.";

    public static (IReadOnlyList<string> Lines, bool Shortened) Layout(IEnumerable<string> lines)
    {
        var fields = lines.Select(line => Regex.Replace(line, @"\s+", " ").Trim())
            .Where(line => line.Length > 0)
            .Select(line => Regex.Matches(line, @".{1,72}(?=\s|$)|.{1,72}")
                .Select(part => part.Value.Trim()).Where(part => part.Length > 0).ToArray())
            .ToArray();
        if (fields.Sum(field => field.Length) <= MaxLines)
            return (fields.SelectMany(field => field).ToArray(), false);

        var visible = new List<string>(MaxLines);
        for (var i = 0; i < fields.Length; i++)
        {
            var field = fields[i];
            var remainingFields = fields.Length - i - 1;
            var available = MaxLines - visible.Count - remainingFields - 1;
            var count = Math.Min(field.Length, remainingFields == 0 ? available : Math.Min(4, available));
            visible.AddRange(field.Take(count));
            if (count < field.Length)
                visible[^1] = visible[^1][..Math.Min(69, visible[^1].Length)].TrimEnd() + "...";
        }
        visible.Add(ShorteningNote);
        return (visible, true);
    }

    public static byte[] Create(IReadOnlyList<string> lines)
    {
        var content = new StringBuilder();
        var y = 790;
        foreach (var line in lines)
        {
            var bytes = line.Select(c => Turkish.TryGetValue(c,out var b) ? b : c <= 255 ? (byte)c : (byte)'?').ToArray();
            content.AppendLine($"BT /R 11 Tf 46 {y} Td <{Convert.ToHexString(bytes)}> Tj ET");
            y -= 16;
        }
        string[] objects = [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595.28 841.89] /Resources << /Font << /R 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Courier /Encoding << /Type /Encoding /BaseEncoding /WinAnsiEncoding /Differences [208 /Gbreve 240 /gbreve 221 /Idotaccent 253 /dotlessi 222 /Scedilla 254 /scedilla] >> >>",
            $"<< /Length {content.Length} >>\nstream\n{content}endstream"];
        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<string>();
        for (int i=0;i<objects.Length;i++)
        {
            offsets.Add($"{pdf.Length:0000000000} 00000 n \n");
            pdf.Append($"{i+1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xref = pdf.Length;
        pdf.Append($"xref\n0 {objects.Length+1}\n0000000000 65535 f \n{string.Concat(offsets)}trailer\n<< /Size {objects.Length+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }
}
