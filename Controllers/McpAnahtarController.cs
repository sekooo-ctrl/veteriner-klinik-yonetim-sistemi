using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Web.Services;

namespace VeterinerKlinik.Web.Controllers
{
    // Üyenin yapay zekâ asistanı (MCP) erişim anahtarını yönettiği sayfa
    [Authorize(Roles = "Uye")]
    public class McpAnahtarController : Controller
    {
        private readonly McpAnahtarService _anahtarService;
        private readonly UserManager<IdentityUser> _userManager;

        public McpAnahtarController(
            McpAnahtarService anahtarService,
            UserManager<IdentityUser> userManager)
        {
            _anahtarService = anahtarService;
            _userManager = userManager;
        }

        // GET: McpAnahtar
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var kullaniciId = _userManager.GetUserId(User);

            if (kullaniciId == null)
                return Challenge();

            ViewBag.Durum = await _anahtarService.Durum(kullaniciId);

            // Yeni oluşturulan anahtar sadece bir kez gösterilir
            ViewBag.YeniAnahtar = TempData["YeniAnahtar"] as string;
            ViewBag.McpAdresi = $"{Request.Scheme}://{Request.Host}/mcp";

            return View();
        }

        // POST: McpAnahtar/Olustur
        // Yeni anahtar üretir, eskisi geçersiz olur
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Olustur()
        {
            var kullaniciId = _userManager.GetUserId(User);

            if (kullaniciId == null)
                return Challenge();

            TempData["YeniAnahtar"] = await _anahtarService.AnahtarOlustur(kullaniciId);

            return RedirectToAction(nameof(Index));
        }

        // POST: McpAnahtar/Sil
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Sil()
        {
            var kullaniciId = _userManager.GetUserId(User);

            if (kullaniciId == null)
                return Challenge();

            await _anahtarService.AnahtariSil(kullaniciId);

            TempData["Success"] = "MCP anahtarı iptal edildi. Asistanlar artık bağlanamaz.";

            return RedirectToAction(nameof(Index));
        }
    }
}
