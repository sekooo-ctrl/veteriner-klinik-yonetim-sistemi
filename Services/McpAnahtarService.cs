using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Web.Data;

namespace VeterinerKlinik.Web.Services
{
    // Üyelerin MCP (yapay zekâ asistanı) erişim anahtarları.
    //
    // Asistanlar tarayıcı çerezi kullanamaz; bu yüzden her üye kendi
    // hesabından bir anahtar oluşturur ve asistan bu anahtarı
    // "Authorization: Bearer <anahtar>" başlığıyla gönderir.
    //
    // Veritabanında anahtarın kendisi DEĞİL, SHA-256 özeti tutulur
    // (şifreler gibi). Veritabanı ele geçse bile anahtarlar okunamaz.
    // Kayıt için Identity'nin hazır AspNetUserTokens tablosu kullanılır,
    // bu yüzden yeni tablo / migration gerekmez.
    public class McpAnahtarService
    {
        public const string Saglayici = "VeterinerKlinikMcp";
        private const string HashAdi = "AnahtarHash";
        private const string OlusturmaAdi = "OlusturmaTarihi";
        private const string SonKullanimAdi = "SonKullanim";
        public const string AnahtarOneki = "vk_";

        private readonly ApplicationDbContext _context;

        public McpAnahtarService(ApplicationDbContext context)
        {
            _context = context;
        }

        // Yeni anahtar üretir; varsa eskisini geçersiz kılar.
        // Düz anahtar SADECE bu dönüşte görülür, bir daha gösterilemez.
        public async Task<string> AnahtarOlustur(string kullaniciId)
        {
            var anahtar = AnahtarOneki +
                Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();

            await AnahtariSil(kullaniciId);

            _context.UserTokens.AddRange(
                Kayit(kullaniciId, HashAdi, Ozet(anahtar)),
                Kayit(kullaniciId, OlusturmaAdi, DateTime.Now.ToString("O")));

            await _context.SaveChangesAsync();

            return anahtar;
        }

        // Anahtarı iptal eder (asistan artık bağlanamaz)
        public async Task AnahtariSil(string kullaniciId)
        {
            var kayitlar = await _context.UserTokens
                .Where(t => t.UserId == kullaniciId && t.LoginProvider == Saglayici)
                .ToListAsync();

            _context.UserTokens.RemoveRange(kayitlar);
            await _context.SaveChangesAsync();
        }

        // Ekranda göstermek için anahtar bilgisi (anahtarın kendisi yok)
        public async Task<McpAnahtarDurumu?> Durum(string kullaniciId)
        {
            var kayitlar = await _context.UserTokens
                .AsNoTracking()
                .Where(t => t.UserId == kullaniciId && t.LoginProvider == Saglayici)
                .ToDictionaryAsync(t => t.Name, t => t.Value);

            if (!kayitlar.ContainsKey(HashAdi))
                return null;

            return new McpAnahtarDurumu(
                TarihOku(kayitlar.GetValueOrDefault(OlusturmaAdi)),
                TarihOku(kayitlar.GetValueOrDefault(SonKullanimAdi)));
        }

        // Gelen anahtar kime ait? Geçersizse null.
        // Başarılı her kullanımda "son kullanım" zamanı güncellenir.
        public async Task<string?> KullaniciyiBul(string anahtar)
        {
            if (string.IsNullOrWhiteSpace(anahtar) || !anahtar.StartsWith(AnahtarOneki))
                return null;

            var ozet = Ozet(anahtar);

            var kayit = await _context.UserTokens
                .AsNoTracking()
                .FirstOrDefaultAsync(t =>
                    t.LoginProvider == Saglayici &&
                    t.Name == HashAdi &&
                    t.Value == ozet);

            if (kayit == null)
                return null;

            var sonKullanim = await _context.UserTokens.FirstOrDefaultAsync(t =>
                t.UserId == kayit.UserId &&
                t.LoginProvider == Saglayici &&
                t.Name == SonKullanimAdi);

            if (sonKullanim == null)
                _context.UserTokens.Add(Kayit(kayit.UserId, SonKullanimAdi, DateTime.Now.ToString("O")));
            else
                sonKullanim.Value = DateTime.Now.ToString("O");

            await _context.SaveChangesAsync();

            return kayit.UserId;
        }

        private static IdentityUserToken<string> Kayit(string kullaniciId, string ad, string deger) =>
            new()
            {
                UserId = kullaniciId,
                LoginProvider = Saglayici,
                Name = ad,
                Value = deger
            };

        private static string Ozet(string anahtar) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(anahtar)));

        private static DateTime? TarihOku(string? deger) =>
            DateTime.TryParse(deger, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t)
                ? t
                : null;
    }

    public record McpAnahtarDurumu(DateTime? OlusturmaTarihi, DateTime? SonKullanim);
}
