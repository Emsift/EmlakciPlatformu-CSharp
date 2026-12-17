using EmlakciPlatformu.Models;
using Microsoft.EntityFrameworkCore;

namespace EmlakciPlatformu.Data;

public class EmlakDbContext(DbContextOptions<EmlakDbContext> options) : DbContext(options)
{
    public DbSet<Isyeri> Isyerleri => Set<Isyeri>();
    public DbSet<Musteri> Musteriler => Set<Musteri>();
    public DbSet<Emlak> Emlaklar => Set<Emlak>();
    public DbSet<AramaTalebi> AramaTalepleri => Set<AramaTalebi>();
    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();
    public DbSet<IslemKaydi> IslemKayitlari => Set<IslemKaydi>();
    public DbSet<OrnekVeriPaketi> OrnekVeriPaketleri => Set<OrnekVeriPaketi>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Isyeri>().Property(x => x.Id).ValueGeneratedNever();
        model.Entity<Musteri>().Property(x => x.CepTelefonu).HasMaxLength(10);
        model.Entity<Musteri>().HasIndex(x => x.CepTelefonu).IsUnique().HasFilter("[Aktif] = 1 AND [CepTelefonu] IS NOT NULL");
        model.Entity<Emlak>().Property(x => x.Fiyat).HasPrecision(18,2);
        model.Entity<Emlak>().Property(x => x.NetMetrekare).HasPrecision(18,2);
        model.Entity<Emlak>().HasOne(x => x.Sahip).WithMany().HasForeignKey(x => x.SahipId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<AramaTalebi>().ToTable("ARAMA_TALEBI").HasOne(x => x.Musteri).WithMany().HasForeignKey(x => x.MusteriId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Kullanici>().Property(x => x.Eposta).HasMaxLength(160);
        model.Entity<Kullanici>().HasIndex(x => x.Eposta).IsUnique();
        model.Entity<Kullanici>().Property(x => x.Rol).HasMaxLength(16);
        model.Entity<Kullanici>().HasIndex(x => x.Rol).IsUnique().HasFilter("[Rol] = N'office'");
        model.Entity<OrnekVeriPaketi>().Property(x => x.Ad).HasMaxLength(100);
        model.Entity<OrnekVeriPaketi>().HasIndex(x => x.Ad).IsUnique();
    }
}

