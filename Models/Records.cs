namespace EmlakciPlatformu.Models;

public class Isyeri { public int Id { get; set; } public string Bilgiler { get; set; } = "{}"; }
public class Musteri
{
    public int Id { get; set; }
    public string AdSoyad { get; set; } = "";
    public string? CepTelefonu { get; set; }
    public bool Aktif { get; set; }
    public string Bilgiler { get; set; } = "{}";
}
public class Emlak
{
    public int Id { get; set; }
    public int SahipId { get; set; }
    public Musteri Sahip { get; set; } = null!;
    public string IslemTipi { get; set; } = "";
    public string Durum { get; set; } = "";
    public string Ilce { get; set; } = "";
    public decimal Fiyat { get; set; }
    public decimal NetMetrekare { get; set; }
    public string Bilgiler { get; set; } = "{}";
}
public class AramaTalebi
{
    public int Id { get; set; }
    public int MusteriId { get; set; }
    public Musteri Musteri { get; set; } = null!;
    public string Kriterler { get; set; } = "{}";
    public DateTimeOffset Tarih { get; set; }
}
public class Kullanici
{
    public int Id { get; set; }
    public string AdSoyad { get; set; } = "";
    public string Eposta { get; set; } = "";
    public string ParolaOzeti { get; set; } = "";
    public string Rol { get; set; } = "";
}
public class IslemKaydi
{
    public int Id { get; set; }
    public int KullaniciId { get; set; }
    public string Modul { get; set; } = "";
    public int KayitId { get; set; }
    public string Islem { get; set; } = "";
    public DateTimeOffset Tarih { get; set; }
}
public class OrnekVeriPaketi { public int Id { get; set; } public string Ad { get; set; } = ""; }
