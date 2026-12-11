using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VeterinerKlinik.Web.Services;

namespace VeterinerKlinik.Web.Mcp
{
    // MCP ucu için kimlik doğrulama:
    // "Authorization: Bearer vk_..." başlığındaki anahtarı kontrol eder,
    // geçerliyse isteği o üyenin kimliğiyle (rolleri dahil) işaretler.
    // Araçlar da HttpContext.User üzerinden bu üyeyi görür.
    public class McpAnahtarDogrulayici
        : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public const string SemaAdi = "McpAnahtar";

        private readonly McpAnahtarService _anahtarService;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IUserClaimsPrincipalFactory<IdentityUser> _principalFactory;

        public McpAnahtarDogrulayici(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder,
            McpAnahtarService anahtarService,
            UserManager<IdentityUser> userManager,
            IUserClaimsPrincipalFactory<IdentityUser> principalFactory)
            : base(options, logger, encoder)
        {
            _anahtarService = anahtarService;
            _userManager = userManager;
            _principalFactory = principalFactory;
        }

        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            string? baslik = Request.Headers.Authorization;

            if (string.IsNullOrEmpty(baslik) ||
                !baslik.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return AuthenticateResult.NoResult();
            }

            var anahtar = baslik["Bearer ".Length..].Trim();
            var kullaniciId = await _anahtarService.KullaniciyiBul(anahtar);

            if (kullaniciId == null)
                return AuthenticateResult.Fail("Geçersiz MCP anahtarı.");

            var kullanici = await _userManager.FindByIdAsync(kullaniciId);

            if (kullanici == null)
                return AuthenticateResult.Fail("Kullanıcı bulunamadı.");

            // Normal girişteki gibi kimlik + roller
            var principal = await _principalFactory.CreateAsync(kullanici);
            var kimlik = new ClaimsIdentity(principal.Claims, SemaAdi);

            return AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(kimlik), SemaAdi));
        }

        // Anahtarsız / hatalı istek: giriş sayfasına yönlendirme yerine 401
        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            Response.Headers.WWWAuthenticate = "Bearer";
            return Task.CompletedTask;
        }
    }
}
