using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EmlakciPlatformu.Data;

public static class EskiSqlTemizligi
{
    public static async Task YedekleVeSil(EmlakDbContext db)
    {
        const string oldDatabase = "EmlakciPlatformuDb";
        var connection = new SqlConnectionStringBuilder(db.Database.GetConnectionString());
        if (string.Equals(connection.InitialCatalog,oldDatabase,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Uygulama hâlâ eski veritabanına bağlı. Temizleme durduruldu.");

        connection.InitialCatalog = "master";
        await using var sql = new SqlConnection(connection.ConnectionString);
        await sql.OpenAsync();
        await using var exists = new SqlCommand("SELECT DB_ID(N'EmlakciPlatformuDb')",sql);
        if (await exists.ExecuteScalarAsync() is null or DBNull)
        {
            Console.WriteLine("Eski EmlakciPlatformuDb veritabanı bulunamadı.");
            return;
        }
        Console.WriteLine("Yeni veritabanı hazır. Eski EmlakciPlatformuDb önce yedeklenecek, sonra silinecek.");
        Console.Write("Devam etmek için SIL yazın: ");
        if (!string.Equals(Console.ReadLine()?.Trim(),"SIL",StringComparison.Ordinal)) return;

        await using var folder = new SqlCommand("SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'))",sql);
        if (await folder.ExecuteScalarAsync() is not string backupFolder || string.IsNullOrWhiteSpace(backupFolder))
            throw new InvalidOperationException("SQL Server yedek dizini bulunamadı. Eski veritabanı korundu.");

        var file = Path.Combine(backupFolder,$"{oldDatabase}-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.bak");
        await using var backup = new SqlCommand("""
            BACKUP DATABASE [EmlakciPlatformuDb] TO DISK = @file WITH COPY_ONLY, CHECKSUM;
            RESTORE VERIFYONLY FROM DISK = @file WITH CHECKSUM;
            """,sql) { CommandTimeout = 300 };
        backup.Parameters.Add("@file",System.Data.SqlDbType.NVarChar,4000).Value = file;
        await backup.ExecuteNonQueryAsync();
        Console.WriteLine($"Yedek doğrulandı: {file}");

        await using var drop = new SqlCommand("DROP DATABASE [EmlakciPlatformuDb];",sql);
        await drop.ExecuteNonQueryAsync();
        Console.WriteLine("Eski veritabanı silindi.");
    }
}
