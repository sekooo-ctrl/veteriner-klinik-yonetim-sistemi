using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Web.Data;
using VeterinerKlinik.Web.Models;

namespace VeterinerKlinik.Web.Services
{
    // Randevu ile ilgili iş kuralları tek yerde durur.
    // MVC ekranları, REST API ve MCP araçları bu servisi kullanacak;
    // böylece aynı kural üç yerde ayrı ayrı yazılmaz.
    public class RandevuService
    {
        // Uygun saatler listelenirken kaç dakikada bir
        // aday başlangıç saati üretileceği
        public const int SaatAdimiDakika = 30;

        // Saati "dolu" sayılan randevu durumları.
        // Reddedilen, iptal edilen veya tamamlanan randevular
        // yeni randevuya engel olmaz.
        private static readonly RandevuDurumu[] AktifDurumlar =
        {
            RandevuDurumu.Bekliyor,
            RandevuDurumu.Onaylandi
        };

        private readonly ApplicationDbContext _context;

        public RandevuService(ApplicationDbContext context)
        {
            _context = context;
        }

        // Veteriner bu hizmeti veriyor mu?
        // (Veteriner - Hizmet çoka çok ilişkisi üzerinden bakılır)
        public async Task<bool> HizmetiVeriyorMu(int veterinerId, int hizmetId)
        {
            return await _context.Veterinerler
                .AnyAsync(v =>
                    v.Id == veterinerId &&
                    v.Hizmetler.Any(h => h.Id == hizmetId));
        }

        // Randevunun başlangıcından bitişine kadar olan süre,
        // veterinerin o günkü çalışma aralıklarından birinin
        // TAMAMEN içinde mi? (hizmet süresi dahil)
        public async Task<bool> CalismaSaatiIcindeMi(
            int veterinerId,
            DateTime baslangic,
            int sureDakika)
        {
            var bitis = baslangic.AddMinutes(sureDakika);

            // Randevu gece yarısını geçemez
            if (bitis.Date != baslangic.Date)
                return false;

            var baslangicSaati = TimeOnly.FromDateTime(baslangic);
            var bitisSaati = TimeOnly.FromDateTime(bitis);

            // O günün çalışma aralıklarını çek
            var araliklar = await _context.VeterinerMusaitlikleri
                .AsNoTracking()
                .Where(m =>
                    m.VeterinerId == veterinerId &&
                    m.Gun == baslangic.DayOfWeek)
                .ToListAsync();

            // Örnek: aralık 09:00-12:00, hizmet 45 dk
            // 11:00 -> 11:45 bitiyor, sığar
            // 11:30 -> 12:15 bitiyor, sığmaz
            return araliklar.Any(m =>
                m.BaslangicSaati <= baslangicSaati &&
                bitisSaati <= m.BitisSaati);
        }

        // Veterinerin verilen gündeki aktif (Bekliyor / Onaylandı)
        // randevuları. Hem tek saat kontrolünde hem de uygun saat
        // listesinde kullanılır; böylece veritabanına günde bir kez gidilir.
        private async Task<List<Randevu>> GununAktifRandevulari(
            int veterinerId,
            DateOnly tarih)
        {
            var gunBaslangici = tarih.ToDateTime(TimeOnly.MinValue);
            var ertesiGun = gunBaslangici.AddDays(1);

            return await _context.Randevular
                .AsNoTracking()
                .Where(r =>
                    r.VeterinerId == veterinerId &&
                    AktifDurumlar.Contains(r.Durum) &&
                    r.RandevuTarihi >= gunBaslangici &&
                    r.RandevuTarihi < ertesiGun)
                .ToListAsync();
        }

        // İki zaman aralığı çakışıyor mu?
        // Kural: yeniBaslangic < eskiBitis VE eskiBaslangic < yeniBitis
        // Örnek: mevcut randevu 10:00-10:45
        //   10:30-11:00 -> çakışır
        //   10:45-11:15 -> çakışmaz (biri bitince öbürü başlıyor)
        private static bool Cakisiyor(
            DateTime yeniBaslangic,
            DateTime yeniBitis,
            Randevu mevcut)
        {
            var mevcutBitis = mevcut.RandevuTarihi
                .AddMinutes(mevcut.SureDakika);

            return yeniBaslangic < mevcutBitis &&
                   mevcut.RandevuTarihi < yeniBitis;
        }

        // Veterinerin bu saatte (hizmet süresi dahil)
        // başka bir aktif randevusu var mı?
        public async Task<bool> CakismaVarMi(
            int veterinerId,
            DateTime baslangic,
            int sureDakika)
        {
            var bitis = baslangic.AddMinutes(sureDakika);

            var randevular = await GununAktifRandevulari(
                veterinerId, DateOnly.FromDateTime(baslangic));

            return randevular.Any(r => Cakisiyor(baslangic, bitis, r));
        }

        // ---------------------------------------------------------
        // Klinik çalışma saatleri (admin, KlinikCalismaSaati ekranından girer)
        // ---------------------------------------------------------

        // Verilen günün klinik saati kaydı; admin o günü hiç
        // tanımlamadıysa null döner (o zaman klinik kısıtı uygulanmaz).
        private async Task<KlinikCalismaSaati?> GununKlinikSaati(DayOfWeek gun)
        {
            return await _context.KlinikCalismaSaatleri
                .AsNoTracking()
                .FirstOrDefaultAsync(k => k.Gun == gun);
        }

        // Randevu (başlangıç - bitiş) kliniğin o günkü açık saatleri
        // içinde mi? Kayıt yoksa kısıt yok; kapalı günde hiçbir saat olmaz.
        private static bool KlinikSaatiIcindeMi(
            KlinikCalismaSaati? klinikSaati,
            DateTime baslangic,
            DateTime bitis)
        {
            if (klinikSaati == null)
                return true;

            if (klinikSaati.Kapali)
                return false;

            return klinikSaati.AcilisSaati <= TimeOnly.FromDateTime(baslangic) &&
                   TimeOnly.FromDateTime(bitis) <= klinikSaati.KapanisSaati;
        }

        // Randevu alınabilir mi?
        // Uygun değilse kullanıcıya gösterilecek hata mesajını,
        // uygunsa null döner.
        public async Task<string?> UygunlukHatasi(
            int veterinerId,
            int hizmetId,
            DateTime baslangic)
        {
            if (baslangic <= DateTime.Now)
                return "Geçmiş bir tarih veya saat için randevu alınamaz.";

            var hizmet = await _context.Hizmetler
                .AsNoTracking()
                .FirstOrDefaultAsync(h => h.Id == hizmetId);

            if (hizmet == null)
                return "Seçilen hizmet bulunamadı.";

            if (!await HizmetiVeriyorMu(veterinerId, hizmetId))
                return "Seçilen veteriner bu hizmeti vermiyor.";

            // Önce kliniğin kendisi açık mı? (veterinerden bağımsız)
            var klinikSaati = await GununKlinikSaati(baslangic.DayOfWeek);

            if (klinikSaati?.Kapali == true)
                return "Klinik bu gün kapalıdır.";

            if (!KlinikSaatiIcindeMi(
                    klinikSaati,
                    baslangic,
                    baslangic.AddMinutes(hizmet.SureDakika)))
            {
                return "Seçilen saat, kliniğin çalışma saatleri " +
                       $"({klinikSaati!.AcilisSaati:HH\\:mm} - " +
                       $"{klinikSaati.KapanisSaati:HH\\:mm}) dışında kalıyor " +
                       "(hizmet süresi dahil).";
            }

            if (!await CalismaSaatiIcindeMi(
                    veterinerId, baslangic, hizmet.SureDakika))
            {
                return "Seçilen saat, veterinerin çalışma saatleri " +
                       "dışında kalıyor (hizmet süresi dahil).";
            }

            if (await CakismaVarMi(
                    veterinerId, baslangic, hizmet.SureDakika))
            {
                return "Veterinerin bu saatte başka bir randevusu var. " +
                       "Lütfen başka bir saat seçin.";
            }

            return null;
        }

        // ---------------------------------------------------------
        // Randevu oluşturma (MVC formu ve MCP aracı birlikte kullanır)
        // ---------------------------------------------------------

        // Üyenin kendi hayvanı için "Bekliyor" durumunda randevu oluşturur.
        // Uygun değilse nedenini Hata mesajında döner.
        public async Task<(IslemSonucu Sonuc, Randevu? Randevu)> RandevuOlustur(
            string kullaniciId,
            int evcilHayvanId,
            int veterinerId,
            int hizmetId,
            DateTime baslangic)
        {
            // Üye sadece KENDİ hayvanı için randevu alabilir
            bool hayvanBenim = await _context.EvcilHayvanlar
                .AnyAsync(h =>
                    h.Id == evcilHayvanId &&
                    h.SahipId == kullaniciId);

            if (!hayvanBenim)
                return (IslemSonucu.Hata("Geçerli bir evcil hayvan seçiniz."), null);

            var hata = await UygunlukHatasi(veterinerId, hizmetId, baslangic);

            if (hata != null)
                return (IslemSonucu.Hata(hata), null);

            // Süre ve ücret o anki hizmetten kopyalanır;
            // hizmet sonradan değişse de randevu etkilenmez
            var hizmet = await _context.Hizmetler
                .AsNoTracking()
                .FirstAsync(h => h.Id == hizmetId);

            var randevu = new Randevu
            {
                EvcilHayvanId = evcilHayvanId,
                VeterinerId = veterinerId,
                HizmetId = hizmetId,
                RandevuTarihi = baslangic,
                SureDakika = hizmet.SureDakika,
                Ucret = hizmet.Ucret,
                Durum = RandevuDurumu.Bekliyor
            };

            _context.Randevular.Add(randevu);
            await _context.SaveChangesAsync();

            return (IslemSonucu.Tamam(
                "Randevu talebiniz alındı. Veteriner onayı bekleniyor."), randevu);
        }

        // ---------------------------------------------------------
        // Onay / red / muayene notu
        // ---------------------------------------------------------

        // Kullanıcının yönetebileceği randevular:
        // Admin hepsini, veteriner sadece kendisine ait olanları görür.
        // Başka bir veterinerin randevu id'si gönderilirse sorgu boş döner.
        public IQueryable<Randevu> YonetilebilirRandevular(
            string kullaniciId,
            bool adminMi)
        {
            var sorgu = _context.Randevular.AsQueryable();

            if (!adminMi)
                sorgu = sorgu.Where(r => r.Veteriner.KullaniciId == kullaniciId);

            return sorgu;
        }

        // Bekleyen randevuyu onaylar.
        public Task<IslemSonucu> Onayla(
            int randevuId, string kullaniciId, bool adminMi)
        {
            return DurumDegistir(
                randevuId, kullaniciId, adminMi,
                RandevuDurumu.Onaylandi,
                "Randevu onaylandı.");
        }

        // Bekleyen randevuyu reddeder; saat tekrar boşa çıkar.
        public Task<IslemSonucu> Reddet(
            int randevuId, string kullaniciId, bool adminMi)
        {
            return DurumDegistir(
                randevuId, kullaniciId, adminMi,
                RandevuDurumu.Reddedildi,
                "Randevu reddedildi.");
        }

        // Onay ve red sadece "Bekliyor" durumundaki randevuya yapılır.
        private async Task<IslemSonucu> DurumDegistir(
            int randevuId,
            string kullaniciId,
            bool adminMi,
            RandevuDurumu yeniDurum,
            string basariMesaji)
        {
            var randevu = await YonetilebilirRandevular(kullaniciId, adminMi)
                .FirstOrDefaultAsync(r => r.Id == randevuId);

            if (randevu == null)
                return IslemSonucu.Bulunamadi();

            if (randevu.Durum != RandevuDurumu.Bekliyor)
                return IslemSonucu.Hata(
                    "Sadece bekleyen randevular onaylanabilir veya reddedilebilir.");

            // Saati geçmiş bir randevuyu onaylamak anlamsız; sadece reddedilebilir
            if (yeniDurum == RandevuDurumu.Onaylandi && SaatiGectiMi(randevu))
                return IslemSonucu.Hata(
                    "Saati geçmiş bir randevu onaylanamaz, sadece reddedilebilir.");

            randevu.Durum = yeniDurum;
            await _context.SaveChangesAsync();

            return IslemSonucu.Tamam(basariMesaji);
        }

        // Bekleyen ama saati geçmiş randevu (veteriner zamanında onaylamamış).
        // Ekranlarda "Saati geçti" olarak gösterilir.
        public static bool SaatiGectiMi(Randevu randevu) =>
            randevu.Durum == RandevuDurumu.Bekliyor &&
            randevu.RandevuTarihi <= DateTime.Now;

        // Muayene notu girilebilir mi?
        // Onaylanmış ve saati gelmiş randevuya ilk not girilir,
        // tamamlanmış randevunun notu sonradan düzeltilebilir.
        public static bool MuayeneNotuGirilebilirMi(Randevu randevu) =>
            randevu.Durum == RandevuDurumu.Tamamlandi ||
            (randevu.Durum == RandevuDurumu.Onaylandi &&
             randevu.RandevuTarihi <= DateTime.Now);

        // Muayene notunu kaydeder ve randevuyu "Tamamlandı" yapar.
        public async Task<IslemSonucu> MuayeneNotuKaydet(
            int randevuId,
            string kullaniciId,
            bool adminMi,
            string? not)
        {
            var randevu = await YonetilebilirRandevular(kullaniciId, adminMi)
                .FirstOrDefaultAsync(r => r.Id == randevuId);

            if (randevu == null)
                return IslemSonucu.Bulunamadi();

            if (!MuayeneNotuGirilebilirMi(randevu))
                return IslemSonucu.Hata(
                    "Muayene notu sadece onaylanmış ve saati gelmiş " +
                    "randevulara girilebilir.");

            not = not?.Trim();

            if (string.IsNullOrWhiteSpace(not))
                return IslemSonucu.Hata("Muayene notu boş olamaz.");

            if (not.Length > 2000)
                return IslemSonucu.Hata(
                    "Muayene notu en fazla 2000 karakter olabilir.");

            randevu.MuayeneNotu = not;
            randevu.Durum = RandevuDurumu.Tamamlandi;
            await _context.SaveChangesAsync();

            return IslemSonucu.Tamam("Muayene notu kaydedildi.");
        }

        // Verilen gün için, hizmet süresinin sığdığı
        // aday başlangıç saatlerini listeler.
        public async Task<List<DateTime>> UygunSaatler(
            int veterinerId,
            int hizmetId,
            DateOnly tarih)
        {
            var sonuc = new List<DateTime>();

            var hizmet = await _context.Hizmetler
                .AsNoTracking()
                .FirstOrDefaultAsync(h => h.Id == hizmetId);

            if (hizmet == null ||
                !await HizmetiVeriyorMu(veterinerId, hizmetId))
            {
                return sonuc;
            }

            // Klinik o gün kapalıysa hiç saat yok
            var klinikSaati = await GununKlinikSaati(tarih.DayOfWeek);

            if (klinikSaati?.Kapali == true)
                return sonuc;

            var araliklar = await _context.VeterinerMusaitlikleri
                .AsNoTracking()
                .Where(m =>
                    m.VeterinerId == veterinerId &&
                    m.Gun == tarih.DayOfWeek)
                .ToListAsync();

            // O günün dolu saatlerini bir kez çek
            var randevular = await GununAktifRandevulari(veterinerId, tarih);

            foreach (var aralik in araliklar.OrderBy(m => m.BaslangicSaati))
            {
                var aday = tarih.ToDateTime(aralik.BaslangicSaati);
                var aralikBitis = tarih.ToDateTime(aralik.BitisSaati);

                // Hizmet bitişi aralığın sonunu geçmediği sürece
                // SaatAdimiDakika aralıklarla ilerle
                while (aday.AddMinutes(hizmet.SureDakika) <= aralikBitis)
                {
                    var adayBitis = aday.AddMinutes(hizmet.SureDakika);

                    // Geçmiş, dolu ve klinik saatleri dışındaki saatleri gösterme
                    bool dolu = randevular.Any(r =>
                        Cakisiyor(aday, adayBitis, r));

                    bool klinikAcik = KlinikSaatiIcindeMi(
                        klinikSaati, aday, adayBitis);

                    if (aday > DateTime.Now && !dolu && klinikAcik)
                        sonuc.Add(aday);

                    aday = aday.AddMinutes(SaatAdimiDakika);
                }
            }

            return sonuc;
        }
    }

    // Servis işlemlerinin sonucu: MVC, API ve MCP aynı sonucu
    // kendi biçimine çevirir (TempData, HTTP kodu, araç cevabı).
    public record IslemSonucu(bool Basarili, bool BulunamadiMi, string Mesaj)
    {
        public static IslemSonucu Tamam(string mesaj) =>
            new(true, false, mesaj);

        public static IslemSonucu Hata(string mesaj) =>
            new(false, false, mesaj);

        public static IslemSonucu Bulunamadi() =>
            new(false, true, "Randevu bulunamadı.");
    }
}
