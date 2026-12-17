# Emlakçı Platformu

StokPilot ile aynı teknoloji ailesi: ASP.NET Core MVC, C#, Entity Framework Core ve Microsoft SQL Server Express.

## Çalıştırma

1. Windows Hizmetler uygulamasında **SQL Server (SQLEXPRESS)** hizmetini başlatın.
2. Visual Studio'da **EmlakciPlatformu.sln** dosyasını açın. .NET 10 ve ASP.NET ve web geliştirme iş yükü gerekir.
3. F5 ile başlatın. SQL Server bağlantısı açılınca EF Core, EmlakciOfisDb adlı boş veritabanını ilk çalıştırmada oluşturur.
4. İlk Ofis Kurulumu ekranında yetkili hesabını oluşturun. Yetkili müşteri ve emlak işlemlerini kendisi yapabilir. Ekip varsa Danışman Hesapları ekranından çalışanlara hesap açar.

Bağlantı adresi appsettings.json dosyasındaki EmlakVeritabani ayarıdır. Windows hesabının veritabanı oluşturma yetkisi gerekir. EmlakciOfisDb'yi SQL Server Management Studio'da .\SQLEXPRESS sunucusunu seçerek inceleyebilirsiniz.

Yetkili hesabı önceden açılmışsa giriş ekranı gelir. Parolayı bilmiyorsanız Visual Studio'da çalışan uygulamayı durdurup **YetkiliParolaYenile.cmd** dosyasını açın. Araç yetkili e-postasını gösterir ve onay verirseniz yeni parola belirlemenizi sağlar. İş kayıtları ve diğer hesaplar korunur.

Önceki EmlakciPlatformuDb veritabanını temizlemek için eski uygulamayı durdurup **EskiSqlTemizle.cmd** dosyasını açın. Araç yalnızca bu veritabanını hedefler, yeni veritabanının hazır olduğunu kontrol eder ve eski veriyi yedekleyip yedeği doğruladıktan sonra siler.

## Başka bir kuruma kurulum

Uygulama kurulumu tek bir ofise hizmet verir. Yeni kurum için kaynak kodu veya yayımlanmış uygulamayı kurun ve appsettings.json içindeki EmlakVeritabani bağlantısını kurumun boş SQL Server veritabanına yönlendirin. Farklı kurumlar aynı SQL Server kullanıyorsa her biri için ayrı veritabanı ve ayrı uygulama kurulumu kullanın. Aynı tarayıcıda iki kurulum kullanılacaksa her kurulumu kendi ana bilgisayar adıyla açın. Eski kurumun veritabanı ile oturum anahtarlarını taşımayın. İlk açılışta kurum yetkilisi kendi hesabını oluşturur, sonra gerekirse danışmanlara hesap açar.

## SQL Server Management Studio ile örnek kurulum

Uygulamayı ilk kez açmadan önce SQL Server Management Studio'da .\SQLEXPRESS sunucusuna bağlanın. Paketteki EmlakciOfisDb-OrnekVeri.sql dosyasını açıp çalıştırın. Betik EmlakciOfisDb veritabanını, tabloları ve kurgusal örnek kayıtları oluşturur. Uygulamayı daha önce başlattıysanız mevcut veritabanına örnek eklemek için bunun yerine OrnekVeriYukle.cmd dosyasını kullanın.

## Kayıt kuralları

İşyeri Tanımı formunda 10 haneli vergi numarası zorunludur. Yeni kurulumdaki kurgusal işyeri kaydında vergi numarası örnek amaçlıdır.

Yetkili, Danışman Hesapları ekranından bir danışmanı silebilir. Silinen hesapla yeniden giriş yapılamaz. Açık oturum, danışmanın sonraki isteğinde kapatılır. Yeni müşteri kaydında T.C. kimlik numarası ve cep telefonu zorunludur. T.C. kimlik numarası başka bir müşteri kaydında kullanılamaz. Önceki müşteri kayıtları mevcut bilgileriyle düzenlenebilir.

## Sunum akışı

Örnek verileri eklemek isterseniz uygulamayı durdurup **OrnekVeriYukle.cmd** dosyasını çalıştırın. Temiz bir kurulumda 23 kurgusal müşteri ve 50 emlak yüklenir. İşletme kaydı varsa korunur. Kayıtlar ikinci çalıştırmada çoğalmaz. Bu adım yetkili veya danışman hesabı oluşturmaz.

Danışman hesabıyla Emlak Arama ekranını açın. Mehmet Örnek, Kiralık ve en fazla 22.000 TL seçildiğinde 20.000 TL'lik aktif daire gelir. Sonuçtan Yazdır ve PDF İndir seçeneklerini açabilirsiniz. Müşteri ve Emlak ekranlarından yeni kayıt oluşturabilir ve Emlak Listesi'nden durumu değiştirebilirsiniz.

## Kod

- Controllers: C# kayıt, giriş, roller, müşteri ve emlak işlemleri, arama ve çıktı.
- Data/EmlakDbContext.cs: SQL Server tabloları, ilişkiler ve indeksler.
- Data/OrnekVeriler.cs: örnek ofis, üç müşteri ve dört emlak.
- Models: iş kayıtlarının modelleri. Sık kullanılan ilişki ve filtre alanları SQL sütunlarında, kalan form alanları Bilgiler sütununda JSON olarak tutulur.
- Views/Home ve wwwroot: Razor ana ekranı, tarayıcı formları, stil.

SQLite sürümündeki kullanıcı kayıtları ve parolalar C# sürümüne aktarılmaz. SQL Server sürümü örnek kayıtları kendi veritabanında oluşturur.









