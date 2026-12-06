using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Web.Data;
using VeterinerKlinik.Web.Models;
using VeterinerKlinik.Web.Services;

namespace VeterinerKlinik.Web.Controllers
{
    // Üyenin randevu alma ekranı
    [Authorize(Roles = "Uye")]
    public class RandevuController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RandevuService _randevuService;

        public RandevuController(
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager,
            RandevuService randevuService)
        {
            _context = context;
            _userManager = userManager;
            _randevuService = randevuService;
        }

        // GET: Randevu
        // "Randevularım": üyenin kendi hayvanlarına ait randevular
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var kullaniciId = _userManager.GetUserId(User);

            // Sadece SahipId'si bu kullanıcı olan hayvanların randevuları
            var randevular = await _context.Randevular
                .AsNoTracking()
                .Include(r => r.EvcilHayvan)
                .Include(r => r.Veteriner)
                .Include(r => r.Hizmet)
                .Where(r => r.EvcilHayvan.SahipId == kullaniciId)
                .OrderByDescending(r => r.RandevuTarihi)
                .ToListAsync();

            return View(randevular);
        }

        // POST: Randevu/Iptal/5
        // Üye kendi randevusunu iptal eder
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Iptal(int id)
        {
            var kullaniciId = _userManager.GetUserId(User);

            // Randevu hem var olmalı hem de bu kullanıcının hayvanına ait olmalı.
            // Başkasının randevusunun id'si gönderilirse NotFound döner.
            var randevu = await _context.Randevular
                .Include(r => r.EvcilHayvan)
                .FirstOrDefaultAsync(r =>
                    r.Id == id &&
                    r.EvcilHayvan.SahipId == kullaniciId);

            if (randevu == null)
                return NotFound();

            if (!IptalEdilebilirMi(randevu))
            {
                TempData["Error"] = "Bu randevu iptal edilemez.";
                return RedirectToAction(nameof(Index));
            }

            randevu.Durum = RandevuDurumu.IptalEdildi;
            await _context.SaveChangesAsync();

            TempData["Success"] = "Randevu iptal edildi.";

            return RedirectToAction(nameof(Index));
        }

        // Sadece bekleyen veya onaylanmış, henüz zamanı gelmemiş
        // randevular iptal edilebilir. View de butonu göstermek için kullanır.
        public static bool IptalEdilebilirMi(Randevu randevu) =>
            (randevu.Durum == RandevuDurumu.Bekliyor ||
             randevu.Durum == RandevuDurumu.Onaylandi) &&
            randevu.RandevuTarihi > DateTime.Now;

        // Görünümde durumları Türkçe yazmak için
        public static string DurumAdi(RandevuDurumu durum) => durum switch
        {
            RandevuDurumu.Bekliyor => "Bekliyor",
            RandevuDurumu.Onaylandi => "Onaylandı",
            RandevuDurumu.Reddedildi => "Reddedildi",
            RandevuDurumu.Tamamlandi => "Tamamlandı",
            _ => "İptal Edildi"
        };

        // GET: Randevu/Create
        // Randevu alma formu
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            await ListeleriYukle();

            return View(new Randevu
            {
                // Varsayılan: yarın saat 10:00
                RandevuTarihi = DateTime.Today.AddDays(1).AddHours(10)
            });
        }

        // POST: Randevu/Create
        // Randevu "Bekliyor" durumunda oluşur, veteriner sonra onaylar
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("EvcilHayvanId,VeterinerId,HizmetId,RandevuTarihi")]
            Randevu model)
        {
            var kullaniciId = _userManager.GetUserId(User);

            // Navigasyon nesneleri formdan gelmiyor
            ModelState.Remove(nameof(Randevu.EvcilHayvan));
            ModelState.Remove(nameof(Randevu.Veteriner));
            ModelState.Remove(nameof(Randevu.Hizmet));

            // Süre ve ücret formdan gelmez, aşağıda hizmetten kopyalanır.
            // Formda 0 olarak kaldıkları için [Range] doğrulaması
            // yanlışlıkla hata vermesin.
            ModelState.Remove(nameof(Randevu.SureDakika));
            ModelState.Remove(nameof(Randevu.Ucret));

            // Üye sadece KENDİ hayvanı için randevu alabilir (SahipId kontrolü)
            bool hayvanBenim = await _context.EvcilHayvanlar
                .AnyAsync(h =>
                    h.Id == model.EvcilHayvanId &&
                    h.SahipId == kullaniciId);

            if (!hayvanBenim)
            {
                ModelState.AddModelError(
                    nameof(Randevu.EvcilHayvanId),
                    "Geçerli bir evcil hayvan seçiniz.");
            }

            // Bütün iş kuralları serviste: hizmet, çalışma saati, çakışma
            if (ModelState.IsValid)
            {
                var hata = await _randevuService.UygunlukHatasi(
                    model.VeterinerId,
                    model.HizmetId,
                    model.RandevuTarihi);

                if (hata != null)
                    ModelState.AddModelError(string.Empty, hata);
            }

            if (!ModelState.IsValid)
            {
                await ListeleriYukle();
                return View(model);
            }

            // Süre ve ücret o anki hizmetten kopyalanır;
            // hizmet sonradan değişse de randevu etkilenmez
            var hizmet = await _context.Hizmetler
                .AsNoTracking()
                .FirstAsync(h => h.Id == model.HizmetId);

            model.SureDakika = hizmet.SureDakika;
            model.Ucret = hizmet.Ucret;
            model.Durum = RandevuDurumu.Bekliyor;

            _context.Randevular.Add(model);
            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Randevu talebiniz alındı. Veteriner onayı bekleniyor.";

            return RedirectToAction(nameof(Index));
        }

        // Açılır listeler hem GET hem hatalı POST'ta lazım
        private async Task ListeleriYukle()
        {
            var kullaniciId = _userManager.GetUserId(User);

            ViewBag.Hayvanlar = new SelectList(
                await _context.EvcilHayvanlar
                    .AsNoTracking()
                    .Where(h => h.SahipId == kullaniciId)
                    .OrderBy(h => h.Ad)
                    .ToListAsync(),
                "Id", "Ad");

            ViewBag.Veterinerler = new SelectList(
                await _context.Veterinerler
                    .AsNoTracking()
                    .OrderBy(v => v.Ad)
                    .Select(v => new
                    {
                        v.Id,
                        AdSoyad = v.Ad + " " + v.Soyad +
                                  " (" + v.UzmanlikAlani + ")"
                    })
                    .ToListAsync(),
                "Id", "AdSoyad");

            ViewBag.Hizmetler = new SelectList(
                await _context.Hizmetler
                    .AsNoTracking()
                    .OrderBy(h => h.Ad)
                    .Select(h => new
                    {
                        h.Id,
                        Bilgi = h.Ad + " - " + h.SureDakika + " dk"
                    })
                    .ToListAsync(),
                "Id", "Bilgi");
        }
    }
}
