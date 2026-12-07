using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Web.Data;
using VeterinerKlinik.Web.Dtos;
using VeterinerKlinik.Web.Services;

namespace VeterinerKlinik.Web.Controllers.Api
{
    // REST API: veteriner bilgileri JSON olarak döner.
    // [ApiController] model doğrulamasını otomatik yapar ve
    // hatalı istekte kendiliğinden 400 Bad Request döndürür.
    [ApiController]
    [Route("api/veterinerler")]
    public class VeterinerlerApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly RandevuService _randevuService;

        public VeterinerlerApiController(
            ApplicationDbContext context,
            RandevuService randevuService)
        {
            _context = context;
            _randevuService = randevuService;
        }

        // GET: api/veterinerler
        // Bütün veterinerler ve verdikleri hizmetler -> 200 OK
        [HttpGet]
        public async Task<ActionResult<List<VeterinerDto>>> Listele()
        {
            var veterinerler = await _context.Veterinerler
                .AsNoTracking()
                .OrderBy(v => v.Ad)
                .Select(v => new VeterinerDto(
                    v.Id,
                    v.Ad + " " + v.Soyad,
                    v.UzmanlikAlani,
                    v.Hizmetler
                        .Select(h => new HizmetOzetDto(
                            h.Id, h.Ad, h.SureDakika, h.Ucret))
                        .ToList()))
                .ToListAsync();

            return Ok(veterinerler);
        }

        // GET: api/veterinerler/5
        // Tek veteriner -> 200 OK, yoksa 404 Not Found
        [HttpGet("{id:int}")]
        public async Task<ActionResult<VeterinerDto>> Getir(int id)
        {
            var veteriner = await _context.Veterinerler
                .AsNoTracking()
                .Where(v => v.Id == id)
                .Select(v => new VeterinerDto(
                    v.Id,
                    v.Ad + " " + v.Soyad,
                    v.UzmanlikAlani,
                    v.Hizmetler
                        .Select(h => new HizmetOzetDto(
                            h.Id, h.Ad, h.SureDakika, h.Ucret))
                        .ToList()))
                .FirstOrDefaultAsync();

            if (veteriner == null)
                return NotFound(new { mesaj = "Veteriner bulunamadı." });

            return Ok(veteriner);
        }

        // GET: api/veterinerler/uygun?hizmetId=2&tarih=2026-12-10T10:00
        // Bu hizmeti veren ve o saatte boş olan hekimler
        // 400: parametre eksik/hatalı, 404: hizmet yok, 200: liste (boş olabilir)
        [HttpGet("uygun")]
        public async Task<ActionResult<List<UygunHekimDto>>> UygunHekimler(
            [FromQuery] int hizmetId,
            [FromQuery] DateTime? tarih)
        {
            if (hizmetId <= 0 || tarih == null)
            {
                return BadRequest(new
                {
                    mesaj = "hizmetId ve tarih (örn. 2026-12-10T10:00) zorunludur."
                });
            }

            var hizmet = await _context.Hizmetler
                .AsNoTracking()
                .FirstOrDefaultAsync(h => h.Id == hizmetId);

            if (hizmet == null)
                return NotFound(new { mesaj = "Hizmet bulunamadı." });

            // Sadece bu hizmeti verebilen hekimler aday
            var adaylar = await _context.Veterinerler
                .AsNoTracking()
                .Where(v => v.Hizmetler.Any(h => h.Id == hizmetId))
                .OrderBy(v => v.Ad)
                .ToListAsync();

            var sonuc = new List<UygunHekimDto>();

            foreach (var v in adaylar)
            {
                // Çalışma saati + çakışma kuralları tek yerden: RandevuService
                var hata = await _randevuService.UygunlukHatasi(
                    v.Id, hizmetId, tarih.Value);

                if (hata == null)
                {
                    sonuc.Add(new UygunHekimDto(
                        v.Id,
                        v.Ad + " " + v.Soyad,
                        v.UzmanlikAlani,
                        tarih.Value,
                        tarih.Value.AddMinutes(hizmet.SureDakika)));
                }
            }

            return Ok(sonuc);
        }

        // GET: api/veterinerler/5/uygun-saatler?hizmetId=2&tarih=2026-12-10
        // Bir hekimin o gün alınabilecek randevu saatleri
        [HttpGet("{id:int}/uygun-saatler")]
        public async Task<ActionResult<List<DateTime>>> UygunSaatler(
            int id,
            [FromQuery] int hizmetId,
            [FromQuery] DateOnly? tarih)
        {
            if (hizmetId <= 0 || tarih == null)
            {
                return BadRequest(new
                {
                    mesaj = "hizmetId ve tarih (örn. 2026-12-10) zorunludur."
                });
            }

            bool veterinerVar = await _context.Veterinerler
                .AnyAsync(v => v.Id == id);

            if (!veterinerVar)
                return NotFound(new { mesaj = "Veteriner bulunamadı." });

            var saatler = await _randevuService.UygunSaatler(
                id, hizmetId, tarih.Value);

            return Ok(saatler);
        }
    }
}
