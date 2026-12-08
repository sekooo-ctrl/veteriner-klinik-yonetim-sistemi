using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Web.Data;
using VeterinerKlinik.Web.Dtos;
using VeterinerKlinik.Web.Models;

namespace VeterinerKlinik.Web.Controllers.Api
{
    // REST API: aşı geçmişi ve yaklaşan aşılar.
    // Giriş yapmamış kullanıcı 401 alır (Program.cs'teki ayar).
    [ApiController]
    [Route("api/asilar")]
    [Authorize(Roles = "Uye,Admin,Veteriner")]
    public class AsilarApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public AsilarApiController(
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: api/asilar/hayvan/3
        // Bir hayvanın aşı geçmişi (en yeni en üstte)
        // Üye sadece KENDİ hayvanını görebilir; admin ve veteriner hepsini.
        [HttpGet("hayvan/{hayvanId:int}")]
        public async Task<ActionResult<List<AsiKaydiDto>>> HayvaninAsiGecmisi(
            int hayvanId)
        {
            var hayvan = await _context.EvcilHayvanlar
                .AsNoTracking()
                .FirstOrDefaultAsync(h => h.Id == hayvanId);

            // Başkasının hayvanı da "bulunamadı" döner:
            // böylece başka hayvanların var olup olmadığı bile sızmaz.
            if (hayvan == null || !GorebilirMi(hayvan))
                return NotFound(new { mesaj = "Evcil hayvan bulunamadı." });

            var asilar = await _context.AsiKayitlari
                .AsNoTracking()
                .Where(a => a.EvcilHayvanId == hayvanId)
                .OrderByDescending(a => a.YapilmaTarihi)
                .ToListAsync();

            return Ok(asilar.Select(a => DtoyaCevir(a, hayvan.Ad)).ToList());
        }

        // GET: api/asilar/yaklasan?gun=30
        // Önümüzdeki N gün içinde sonraki dozu gelen (veya gecikmiş) aşılar.
        // Üye için sadece kendi hayvanları.
        [HttpGet("yaklasan")]
        public async Task<ActionResult<List<AsiKaydiDto>>> YaklasanAsilar(
            [FromQuery] int gun = 30)
        {
            if (gun < 1 || gun > 365)
                return BadRequest(new { mesaj = "gun 1 ile 365 arasında olmalıdır." });

            var sinir = DateTime.Today.AddDays(gun);

            var sorgu = _context.AsiKayitlari
                .AsNoTracking()
                .Include(a => a.EvcilHayvan)
                .Where(a =>
                    a.SonrakiDozTarihi != null &&
                    a.SonrakiDozTarihi <= sinir);

            if (UyeMi())
            {
                var kullaniciId = _userManager.GetUserId(User);
                sorgu = sorgu.Where(a => a.EvcilHayvan.SahipId == kullaniciId);
            }

            var asilar = await sorgu
                .OrderBy(a => a.SonrakiDozTarihi)
                .ToListAsync();

            return Ok(asilar
                .Select(a => DtoyaCevir(a, a.EvcilHayvan.Ad))
                .ToList());
        }

        // Admin ve veteriner olmayan giriş yapmış kullanıcı = üye
        private bool UyeMi() =>
            !User.IsInRole("Admin") && !User.IsInRole("Veteriner");

        private bool GorebilirMi(EvcilHayvan hayvan) =>
            !UyeMi() || hayvan.SahipId == _userManager.GetUserId(User);

        private static AsiKaydiDto DtoyaCevir(AsiKaydi a, string hayvanAdi) =>
            new(
                a.Id,
                a.EvcilHayvanId,
                hayvanAdi,
                a.AsiAdi,
                a.YapilmaTarihi,
                a.SonrakiDozTarihi,
                a.SonrakiDozTarihi != null &&
                a.SonrakiDozTarihi.Value.Date < DateTime.Today);
    }
}
