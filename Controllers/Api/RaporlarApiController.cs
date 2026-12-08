using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Web.Data;
using VeterinerKlinik.Web.Dtos;
using VeterinerKlinik.Web.Models;

namespace VeterinerKlinik.Web.Controllers.Api
{
    // REST API: yönetici raporları (sadece Admin)
    [ApiController]
    [Route("api/raporlar")]
    [Authorize(Roles = "Admin")]
    public class RaporlarApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public RaporlarApiController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: api/raporlar/ciro?baslangic=2026-12-01&bitis=2026-12-31
        // Tarih verilmezse içinde bulunulan ay.
        // Ciro = "Tamamlandı" randevuların ücreti.
        // Beklenen ciro = "Onaylandı" (henüz yapılmamış) randevuların ücreti.
        [HttpGet("ciro")]
        public async Task<ActionResult<CiroRaporuDto>> Ciro(
            [FromQuery] DateOnly? baslangic,
            [FromQuery] DateOnly? bitis)
        {
            var bugun = DateOnly.FromDateTime(DateTime.Today);
            var bas = baslangic ?? new DateOnly(bugun.Year, bugun.Month, 1);
            var bit = bitis ?? bas.AddMonths(1).AddDays(-1);

            if (bit < bas)
            {
                return BadRequest(new
                {
                    mesaj = "Bitiş tarihi başlangıç tarihinden önce olamaz."
                });
            }

            var basZaman = bas.ToDateTime(TimeOnly.MinValue);
            var bitZaman = bit.AddDays(1).ToDateTime(TimeOnly.MinValue);

            // 1) Veritabanından sadece gereken randevuları çek
            var randevular = await _context.Randevular
                .AsNoTracking()
                .Include(r => r.Veteriner)
                .Include(r => r.Hizmet)
                .Where(r =>
                    r.RandevuTarihi >= basZaman &&
                    r.RandevuTarihi < bitZaman &&
                    (r.Durum == RandevuDurumu.Tamamlandi ||
                     r.Durum == RandevuDurumu.Onaylandi))
                .ToListAsync();

            // 2) Gruplama ve toplamları bellekte LINQ ile yap.
            // (SQLite decimal toplamayı veritabanında desteklemediği için)
            var tamamlananlar = randevular
                .Where(r => r.Durum == RandevuDurumu.Tamamlandi)
                .ToList();

            var veterinerBazinda = tamamlananlar
                .GroupBy(r => new
                {
                    r.VeterinerId,
                    Ad = r.Veteriner.Ad + " " + r.Veteriner.Soyad
                })
                .Select(g => new CiroKalemiDto(
                    g.Key.VeterinerId,
                    g.Key.Ad,
                    g.Count(),
                    g.Sum(r => r.Ucret)))
                .OrderByDescending(k => k.Ciro)
                .ToList();

            var hizmetBazinda = tamamlananlar
                .GroupBy(r => new { r.HizmetId, r.Hizmet.Ad })
                .Select(g => new CiroKalemiDto(
                    g.Key.HizmetId,
                    g.Key.Ad,
                    g.Count(),
                    g.Sum(r => r.Ucret)))
                .OrderByDescending(k => k.Ciro)
                .ToList();

            var rapor = new CiroRaporuDto(
                bas,
                bit,
                tamamlananlar.Count,
                tamamlananlar.Sum(r => r.Ucret),
                randevular
                    .Where(r => r.Durum == RandevuDurumu.Onaylandi)
                    .Sum(r => r.Ucret),
                veterinerBazinda,
                hizmetBazinda);

            return Ok(rapor);
        }
    }
}
