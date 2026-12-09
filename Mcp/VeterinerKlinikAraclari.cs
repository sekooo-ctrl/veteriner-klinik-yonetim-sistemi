using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VeterinerKlinik.Web.Data;
using VeterinerKlinik.Web.Models;
using VeterinerKlinik.Web.Services;

namespace VeterinerKlinik.Web.Mcp
{
    // MCP sunucusunun araçları.
    // Bir yapay zekâ asistanı (Claude Desktop, VS Code, MCP Inspector)
    // bu metotları "araç" olarak görür ve çağırır.
    // İş kuralları burada DEĞİL, RandevuService'te: MVC ekranı ve
    // REST API ile aynı kurallar geçerli olur.
    [McpServerToolType]
    public class VeterinerKlinikAraclari
    {
        private readonly ApplicationDbContext _context;
        private readonly RandevuService _randevuService;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public VeterinerKlinikAraclari(
            ApplicationDbContext context,
            RandevuService randevuService,
            IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            _randevuService = randevuService;
            _httpContextAccessor = httpContextAccessor;
        }

        // ---------------------------------------------------------
        // 1) hizmetleri_listele: asistan hizmet ve veteriner Id'lerini
        //    bilmeden diğer araçları çağıramaz, bu yüzden yardımcı araç.
        // ---------------------------------------------------------
        [McpServerTool(Name = "hizmetleri_listele", ReadOnly = true)]
        [Description("Klinikteki hizmetleri (Id, ad, süre, ücret) ve her hizmeti veren veterinerleri listeler.")]
        public async Task<List<HizmetBilgisi>> HizmetleriListele(
            CancellationToken cancellationToken)
        {
            return await _context.Hizmetler
                .AsNoTracking()
                .OrderBy(h => h.Ad)
                .Select(h => new HizmetBilgisi(
                    h.Id,
                    h.Ad,
                    h.SureDakika,
                    h.Ucret,
                    h.Veterinerler
                        .OrderBy(v => v.Ad)
                        .Select(v => new VeterinerBilgisi(
                            v.Id, v.Ad + " " + v.Soyad, v.UzmanlikAlani))
                        .ToList()))
                .ToListAsync(cancellationToken);
        }

        // ---------------------------------------------------------
        // 2) uygun_saatler(hizmetId, tarih)
        // ---------------------------------------------------------
        [McpServerTool(Name = "uygun_saatler", ReadOnly = true)]
        [Description("Seçilen hizmet için, verilen günde boş olan veterinerleri ve başlangıç saatlerini listeler. Hizmet süresi ve mevcut randevular hesaba katılır.")]
        public async Task<object> UygunSaatler(
            [Description("Hizmetin Id'si (hizmetleri_listele aracından alınır)")] int hizmetId,
            [Description("Tarih, yyyy-MM-dd biçiminde. Örnek: 2026-12-15")] string tarih,
            CancellationToken cancellationToken)
        {
            if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun))
            {
                return new HataCevabi("Tarih yyyy-MM-dd biçiminde olmalı. Örnek: 2026-12-15");
            }

            var hizmet = await _context.Hizmetler
                .AsNoTracking()
                .FirstOrDefaultAsync(h => h.Id == hizmetId, cancellationToken);

            if (hizmet == null)
                return new HataCevabi("Bu Id ile bir hizmet bulunamadı.");

            // Bu hizmeti veren veterinerler
            var veterinerler = await _context.Veterinerler
                .AsNoTracking()
                .Where(v => v.Hizmetler.Any(h => h.Id == hizmetId))
                .OrderBy(v => v.Ad)
                .ToListAsync(cancellationToken);

            var sonuc = new List<UygunHekimSaatleri>();

            foreach (var v in veterinerler)
            {
                // Çalışma saati ve çakışma kuralı serviste
                var saatler = await _randevuService.UygunSaatler(v.Id, hizmetId, gun);

                if (saatler.Count > 0)
                {
                    sonuc.Add(new UygunHekimSaatleri(
                        v.Id,
                        v.Ad + " " + v.Soyad,
                        saatler.Select(s => s.ToString("HH:mm")).ToList()));
                }
            }

            return new UygunSaatlerCevabi(
                hizmet.Ad,
                hizmet.SureDakika,
                gun.ToString("yyyy-MM-dd"),
                sonuc,
                sonuc.Count == 0
                    ? "Bu gün için uygun saat bulunamadı. Başka bir gün deneyin."
                    : null);
        }

        // ---------------------------------------------------------
        // 3) asi_takvimi(hayvanAdi): sadece giriş yapan üyenin hayvanları
        // ---------------------------------------------------------
        [McpServerTool(Name = "asi_takvimi", ReadOnly = true)]
        [Description("Kullanıcının evcil hayvanının geçmiş aşılarını ve yaklaşan (veya gecikmiş) aşılarını döner. Sadece kullanıcının kendi hayvanlarına bakar.")]
        public async Task<object> AsiTakvimi(
            [Description("Evcil hayvanın adı. Örnek: Pamuk")] string hayvanAdi,
            CancellationToken cancellationToken)
        {
            var kullaniciId = KullaniciId();

            if (kullaniciId == null)
                return new HataCevabi("Bu araç için giriş yapmış bir üye gerekir.");

            var hayvan = await KendiHayvaniniBul(kullaniciId, hayvanAdi, cancellationToken);

            if (hayvan == null)
                return new HataCevabi($"'{hayvanAdi}' adında bir evcil hayvanınız bulunamadı.");

            var asilar = await _context.AsiKayitlari
                .AsNoTracking()
                .Where(a => a.EvcilHayvanId == hayvan.Id)
                .OrderByDescending(a => a.YapilmaTarihi)
                .ToListAsync(cancellationToken);

            var bugun = DateTime.Today;

            var gecmis = asilar
                .Select(a => new AsiBilgisi(
                    a.AsiAdi,
                    a.YapilmaTarihi.ToString("yyyy-MM-dd"),
                    a.SonrakiDozTarihi?.ToString("yyyy-MM-dd")))
                .ToList();

            // Her aşının sadece EN SON kaydının sonraki dozu önemlidir
            var yaklasan = asilar
                .GroupBy(a => a.AsiAdi.Trim().ToLowerInvariant())
                .Select(g => g.First())
                .Where(a => a.SonrakiDozTarihi != null)
                .OrderBy(a => a.SonrakiDozTarihi)
                .Select(a => new YaklasanAsi(
                    a.AsiAdi,
                    a.SonrakiDozTarihi!.Value.ToString("yyyy-MM-dd"),
                    (a.SonrakiDozTarihi.Value.Date - bugun).Days,
                    a.SonrakiDozTarihi.Value.Date < bugun))
                .ToList();

            return new AsiTakvimiCevabi(hayvan.Ad, hayvan.Tur, gecmis, yaklasan);
        }

        // ---------------------------------------------------------
        // 4) randevu_olustur(...): VERİ YAZAN araç
        // ---------------------------------------------------------
        [McpServerTool(Name = "randevu_olustur")]
        [Description("Kullanıcının evcil hayvanı için 'Bekliyor' durumunda randevu talebi oluşturur. Veteriner onaylayınca kesinleşir. Saat uygun değilse (çalışma saati dışı, çakışma vb.) nedenini açıklar.")]
        public async Task<object> RandevuOlustur(
            [Description("Evcil hayvanın adı. Örnek: Pamuk")] string hayvanAdi,
            [Description("Hizmetin Id'si (hizmetleri_listele aracından)")] int hizmetId,
            [Description("Veterinerin Id'si (uygun_saatler aracından)")] int veterinerId,
            [Description("Randevu başlangıcı, yyyy-MM-dd HH:mm biçiminde. Örnek: 2026-12-15 10:30")] string tarihSaat,
            CancellationToken cancellationToken)
        {
            var kullaniciId = KullaniciId();

            if (kullaniciId == null)
                return new HataCevabi("Bu araç için giriş yapmış bir üye gerekir.");

            if (!DateTime.TryParseExact(tarihSaat, "yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var baslangic))
            {
                return new HataCevabi("Tarih-saat yyyy-MM-dd HH:mm biçiminde olmalı. Örnek: 2026-12-15 10:30");
            }

            var hayvan = await KendiHayvaniniBul(kullaniciId, hayvanAdi, cancellationToken);

            if (hayvan == null)
                return new HataCevabi($"'{hayvanAdi}' adında bir evcil hayvanınız bulunamadı.");

            // Kuralların hepsi (sahiplik, hizmet, çalışma saati, çakışma)
            // MVC formuyla aynı servis metodunda
            var (sonuc, randevu) = await _randevuService.RandevuOlustur(
                kullaniciId, hayvan.Id, veterinerId, hizmetId, baslangic);

            if (!sonuc.Basarili || randevu == null)
                return new HataCevabi(sonuc.Mesaj);

            return new RandevuCevabi(
                randevu.Id,
                hayvan.Ad,
                randevu.RandevuTarihi.ToString("yyyy-MM-dd HH:mm"),
                randevu.SureDakika,
                randevu.Ucret,
                "Bekliyor",
                sonuc.Mesaj);
        }

        // İsteği yapan kullanıcının Id'si (giriş yoksa null)
        private string? KullaniciId()
        {
            var user = _httpContextAccessor.HttpContext?.User;

            if (user?.Identity?.IsAuthenticated != true)
                return null;

            return user.FindFirstValue(ClaimTypes.NameIdentifier);
        }

        // Ada göre SADECE kullanıcının kendi hayvanını bulur.
        // Başkasının hayvanının adı yazılsa da bulunamaz.
        // Karşılaştırma bellekte yapılır: SQLite'ın lower() fonksiyonu
        // Türkçe harfleri (Ş, İ, Ç...) küçültmediği için.
        private async Task<EvcilHayvan?> KendiHayvaniniBul(
            string kullaniciId, string hayvanAdi, CancellationToken cancellationToken)
        {
            var ad = (hayvanAdi ?? string.Empty).Trim();

            var hayvanlar = await _context.EvcilHayvanlar
                .AsNoTracking()
                .Where(h => h.SahipId == kullaniciId)
                .ToListAsync(cancellationToken);

            var tr = CultureInfo.GetCultureInfo("tr-TR");

            return hayvanlar.FirstOrDefault(h =>
                string.Compare(h.Ad.Trim(), ad, tr, CompareOptions.IgnoreCase) == 0);
        }
    }

    // Araçların döndürdüğü cevaplar (entity yerine sade kayıtlar)
    public record HataCevabi(string Hata);
    public record VeterinerBilgisi(int Id, string AdSoyad, string UzmanlikAlani);
    public record HizmetBilgisi(int Id, string Ad, int SureDakika, decimal Ucret, List<VeterinerBilgisi> Veterinerler);
    public record UygunHekimSaatleri(int VeterinerId, string Veteriner, List<string> BosSaatler);
    public record UygunSaatlerCevabi(string Hizmet, int SureDakika, string Tarih, List<UygunHekimSaatleri> Hekimler, string? Not);
    public record AsiBilgisi(string Asi, string YapilmaTarihi, string? SonrakiDoz);
    public record YaklasanAsi(string Asi, string Tarih, int KalanGun, bool Gecikmis);
    public record AsiTakvimiCevabi(string Hayvan, string Tur, List<AsiBilgisi> Gecmis, List<YaklasanAsi> Yaklasan);
    public record RandevuCevabi(int RandevuId, string Hayvan, string TarihSaat, int SureDakika, decimal Ucret, string Durum, string Mesaj);
}
