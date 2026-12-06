using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Web.Models;
using VeterinerKlinik.Web.Services;
using VeterinerKlinik.Web.ViewModels;

namespace VeterinerKlinik.Web.Controllers
{
    // Veterinerin (ve Admin'in) randevu yönetim ekranı:
    // onay, red ve muayene notu
    [Authorize(Roles = "Admin,Veteriner")]
    public class VeterinerRandevuController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RandevuService _randevuService;

        public VeterinerRandevuController(
            UserManager<IdentityUser> userManager,
            RandevuService randevuService)
        {
            _userManager = userManager;
            _randevuService = randevuService;
        }

        private bool AdminMi => User.IsInRole("Admin");

        // GET: VeterinerRandevu?durum=Bekliyor
        // Veteriner kendi randevularını, Admin tüm randevuları görür
        [HttpGet]
        public async Task<IActionResult> Index(RandevuDurumu? durum)
        {
            var kullaniciId = _userManager.GetUserId(User);

            if (kullaniciId == null)
                return Challenge();

            var sorgu = _randevuService
                .YonetilebilirRandevular(kullaniciId, AdminMi)
                .AsNoTracking()
                .Include(r => r.EvcilHayvan)
                .Include(r => r.Veteriner)
                .Include(r => r.Hizmet)
                .AsQueryable();

            if (durum.HasValue)
                sorgu = sorgu.Where(r => r.Durum == durum.Value);

            // Bekleyenler en üstte, sonra tarihe göre
            var randevular = await sorgu
                .OrderBy(r => r.Durum != RandevuDurumu.Bekliyor)
                .ThenBy(r => r.RandevuTarihi)
                .ToListAsync();

            ViewBag.SeciliDurum = durum;
            ViewBag.AdminMi = AdminMi;

            return View(randevular);
        }

        // POST: VeterinerRandevu/Onayla/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Onayla(int id)
        {
            var kullaniciId = _userManager.GetUserId(User);

            if (kullaniciId == null)
                return Challenge();

            var sonuc = await _randevuService.Onayla(id, kullaniciId, AdminMi);

            return SonucaGoreYonlendir(sonuc);
        }

        // POST: VeterinerRandevu/Reddet/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reddet(int id)
        {
            var kullaniciId = _userManager.GetUserId(User);

            if (kullaniciId == null)
                return Challenge();

            var sonuc = await _randevuService.Reddet(id, kullaniciId, AdminMi);

            return SonucaGoreYonlendir(sonuc);
        }

        // GET: VeterinerRandevu/MuayeneNotu/5
        [HttpGet]
        public async Task<IActionResult> MuayeneNotu(int id)
        {
            var kullaniciId = _userManager.GetUserId(User);

            if (kullaniciId == null)
                return Challenge();

            var randevu = await RandevuyuGetir(id, kullaniciId);

            if (randevu == null)
                return NotFound();

            if (!RandevuService.MuayeneNotuGirilebilirMi(randevu))
            {
                TempData["Error"] =
                    "Muayene notu sadece onaylanmış ve saati gelmiş " +
                    "randevulara girilebilir.";

                return RedirectToAction(nameof(Index));
            }

            return View(ViewModelOlustur(randevu, randevu.MuayeneNotu));
        }

        // POST: VeterinerRandevu/MuayeneNotu/5
        // Not kaydedilir ve randevu "Tamamlandı" olur
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MuayeneNotu(
            int id, MuayeneNotuViewModel model)
        {
            if (id != model.RandevuId)
                return BadRequest();

            var kullaniciId = _userManager.GetUserId(User);

            if (kullaniciId == null)
                return Challenge();

            if (ModelState.IsValid)
            {
                var sonuc = await _randevuService.MuayeneNotuKaydet(
                    id, kullaniciId, AdminMi, model.Not);

                if (sonuc.BulunamadiMi)
                    return NotFound();

                if (sonuc.Basarili)
                {
                    TempData["Success"] = sonuc.Mesaj;
                    return RedirectToAction(nameof(Index));
                }

                ModelState.AddModelError(string.Empty, sonuc.Mesaj);
            }

            // Hata varsa formu randevu bilgileriyle tekrar göster
            var randevu = await RandevuyuGetir(id, kullaniciId);

            if (randevu == null)
                return NotFound();

            return View(ViewModelOlustur(randevu, model.Not));
        }

        // Servis sonucunu mesaja çevirip listeye dön
        private IActionResult SonucaGoreYonlendir(IslemSonucu sonuc)
        {
            if (sonuc.BulunamadiMi)
                return NotFound();

            TempData[sonuc.Basarili ? "Success" : "Error"] = sonuc.Mesaj;

            return RedirectToAction(nameof(Index));
        }

        // Sadece yetkili olunan randevu, ilişkileriyle birlikte
        private Task<Randevu?> RandevuyuGetir(int id, string kullaniciId)
        {
            return _randevuService
                .YonetilebilirRandevular(kullaniciId, AdminMi)
                .AsNoTracking()
                .Include(r => r.EvcilHayvan)
                .Include(r => r.Hizmet)
                .FirstOrDefaultAsync(r => r.Id == id);
        }

        private static MuayeneNotuViewModel ViewModelOlustur(
            Randevu randevu, string? not)
        {
            return new MuayeneNotuViewModel
            {
                RandevuId = randevu.Id,
                HayvanAdi = randevu.EvcilHayvan.Ad,
                HayvanTuru = randevu.EvcilHayvan.Tur,
                HizmetAdi = randevu.Hizmet.Ad,
                RandevuTarihi = randevu.RandevuTarihi,
                Not = not ?? string.Empty
            };
        }
    }
}
