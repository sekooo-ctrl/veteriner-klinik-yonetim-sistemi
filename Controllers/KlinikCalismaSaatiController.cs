using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Web.Data;
using VeterinerKlinik.Web.Models;

namespace VeterinerKlinik.Web.Controllers
{
    // Kliniğin haftalık açılış / kapanış saatlerini admin yönetir
    [Authorize(Roles = "Admin")]
    public class KlinikCalismaSaatiController : Controller
    {
        private readonly ApplicationDbContext _context;

        // Pazartesi'den Pazar'a sıralı günler
        public static readonly DayOfWeek[] Gunler =
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
            DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday,
            DayOfWeek.Sunday
        };

        public KlinikCalismaSaatiController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: KlinikCalismaSaati
        // Haftanın 7 günü tek tabloda; kaydı olmayan gün "Tanımlanmadı"
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var kayitlar = await _context.KlinikCalismaSaatleri
                .AsNoTracking()
                .ToListAsync();

            // Gün -> kayıt sözlüğü; view her gün için buradan bakar
            ViewBag.Kayitlar = kayitlar.ToDictionary(k => k.Gun);

            return View(Gunler);
        }

        // GET: KlinikCalismaSaati/Edit?gun=Monday
        [HttpGet]
        public async Task<IActionResult> Edit(DayOfWeek gun)
        {
            if (!Enum.IsDefined(gun))
                return NotFound();

            var kayit = await _context.KlinikCalismaSaatleri
                .AsNoTracking()
                .FirstOrDefaultAsync(k => k.Gun == gun);

            // Kayıt yoksa makul varsayılanlarla boş form
            return View(kayit ?? new KlinikCalismaSaati
            {
                Gun = gun,
                AcilisSaati = new TimeOnly(9, 0),
                KapanisSaati = new TimeOnly(18, 0)
            });
        }

        // POST: KlinikCalismaSaati/Edit
        // Kayıt varsa günceller, yoksa ekler
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            [Bind("Gun,Kapali,AcilisSaati,KapanisSaati")]
            KlinikCalismaSaati model)
        {
            if (!Enum.IsDefined(model.Gun))
                return NotFound();

            // Kapalı günde saatlerin önemi yok; açık günde mantıklı olmalı
            if (!model.Kapali && model.KapanisSaati <= model.AcilisSaati)
            {
                ModelState.AddModelError(
                    nameof(KlinikCalismaSaati.KapanisSaati),
                    "Kapanış saati açılış saatinden sonra olmalıdır.");
            }

            if (!ModelState.IsValid)
                return View(model);

            var kayit = await _context.KlinikCalismaSaatleri
                .FirstOrDefaultAsync(k => k.Gun == model.Gun);

            if (kayit == null)
            {
                _context.KlinikCalismaSaatleri.Add(model);
            }
            else
            {
                kayit.Kapali = model.Kapali;
                kayit.AcilisSaati = model.AcilisSaati;
                kayit.KapanisSaati = model.KapanisSaati;
            }

            await _context.SaveChangesAsync();

            TempData["Success"] =
                $"{VeterinerMusaitlikController.GunAdi(model.Gun)} günü kaydedildi.";

            return RedirectToAction(nameof(Index));
        }
    }
}
