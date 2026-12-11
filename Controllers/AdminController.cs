using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Web.Data;
using VeterinerKlinik.Web.Models;
using VeterinerKlinik.Web.ViewModels;

namespace VeterinerKlinik.Web.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        // Panelde gösterilecek bekleyen randevu sayısı
        private const int BekleyenListeBoyutu = 10;

        private readonly ApplicationDbContext _context;

        public AdminController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var bugun = DateTime.Today;
            var yarin = bugun.AddDays(1);
            var ayBasi = new DateTime(bugun.Year, bugun.Month, 1);
            var sonrakiAyBasi = ayBasi.AddMonths(1);

            var model = new AdminPanelViewModel
            {
                HayvanSayisi = await _context.EvcilHayvanlar.CountAsync(),
                VeterinerSayisi = await _context.Veterinerler.CountAsync(),
                RandevuSayisi = await _context.Randevular.CountAsync(),
                HizmetSayisi = await _context.Hizmetler.CountAsync(),

                // Geçmişte kalmış bekleyenler de sayılır: admin bunları görmeli
                BekleyenRandevuSayisi = await _context.Randevular
                    .CountAsync(r => r.Durum == RandevuDurumu.Bekliyor),

                // Bugünkü aktif randevular (iptal/red hariç)
                BugunkuRandevuSayisi = await _context.Randevular
                    .CountAsync(r =>
                        r.RandevuTarihi >= bugun &&
                        r.RandevuTarihi < yarin &&
                        (r.Durum == RandevuDurumu.Bekliyor ||
                         r.Durum == RandevuDurumu.Onaylandi ||
                         r.Durum == RandevuDurumu.Tamamlandi)),

                // Önümüzdeki 7 gün içinde (veya gecikmiş) sonraki doz
                YaklasanAsiSayisi = await _context.AsiKayitlari
                    .CountAsync(a =>
                        a.SonrakiDozTarihi != null &&
                        a.SonrakiDozTarihi < bugun.AddDays(8)),

                BekleyenRandevular = await _context.Randevular
                    .AsNoTracking()
                    .Include(r => r.EvcilHayvan)
                    .Include(r => r.Veteriner)
                    .Include(r => r.Hizmet)
                    .Where(r => r.Durum == RandevuDurumu.Bekliyor)
                    .OrderBy(r => r.RandevuTarihi)
                    .Take(BekleyenListeBoyutu)
                    .ToListAsync()
            };

            // SQLite decimal toplamayı veritabanında yapamadığı için
            // ücretleri çekip toplamı bellekte alıyoruz
            var buAyUcretler = await _context.Randevular
                .Where(r =>
                    r.Durum == RandevuDurumu.Tamamlandi &&
                    r.RandevuTarihi >= ayBasi &&
                    r.RandevuTarihi < sonrakiAyBasi)
                .Select(r => r.Ucret)
                .ToListAsync();

            model.BuAyCiro = buAyUcretler.Sum();

            return View(model);
        }
    }
}
