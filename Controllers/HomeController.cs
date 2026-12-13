using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Web.Data;
using VeterinerKlinik.Web.Models;
using VeterinerKlinik.Web.ViewModels;

namespace VeterinerKlinik.Web.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IConfiguration _configuration;

    public HomeController(
        ApplicationDbContext context,
        IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    // Ana sayfa: klinik bilgileri, çalışma saatleri,
    // hizmetler ve veterinerler (hepsi gerçek veri)
    public async Task<IActionResult> Index()
    {
        var klinikSaatleri = await _context.KlinikCalismaSaatleri
            .AsNoTracking()
            .ToDictionaryAsync(k => k.Gun);

        var model = new AnaSayfaViewModel
        {
            // İletişim bilgileri kodda değil, ayar dosyasında
            KlinikAdi = _configuration["Klinik:Ad"] ?? "Veteriner Kliniği",
            Adres = _configuration["Klinik:Adres"] ?? string.Empty,
            Telefon = _configuration["Klinik:Telefon"] ?? string.Empty,

            // Pazartesi'den Pazar'a; admin girmediği gün "Belirtilmedi"
            CalismaSaatleri = KlinikCalismaSaatiController.Gunler
                .Select(gun =>
                {
                    klinikSaatleri.TryGetValue(gun, out var kayit);

                    string saatler =
                        kayit == null ? "Belirtilmedi" :
                        kayit.Kapali ? "Kapalı" :
                        $"{kayit.AcilisSaati:HH\\:mm} - {kayit.KapanisSaati:HH\\:mm}";

                    return (VeterinerMusaitlikController.GunAdi(gun), saatler);
                })
                .ToList(),

            Hizmetler = await _context.Hizmetler
                .AsNoTracking()
                .OrderBy(h => h.Ad)
                .ToListAsync(),

            Veterinerler = await _context.Veterinerler
                .AsNoTracking()
                .OrderBy(v => v.Ad)
                .ToListAsync()
        };

        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
