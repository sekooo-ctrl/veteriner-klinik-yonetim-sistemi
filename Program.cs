
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Web.Data;
using VeterinerKlinik.Web.Mcp;
using VeterinerKlinik.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// MVC servisleri
builder.Services.AddControllersWithViews(options =>
{
    // Boş/hatalı sayı ve tarih alanlarında İngilizce
    // "The value '' is invalid." yerine Türkçe mesaj göster
    var mesajlar = options.ModelBindingMessageProvider;
    mesajlar.SetValueMustNotBeNullAccessor(_ => "Bu alan zorunludur.");
    mesajlar.SetMissingBindRequiredValueAccessor(alan => $"{alan} alanı zorunludur.");
    mesajlar.SetAttemptedValueIsInvalidAccessor((deger, alan) =>
        string.IsNullOrWhiteSpace(deger) ? "Bu alan zorunludur." : $"'{deger}' değeri {alan} için geçerli değil.");
    mesajlar.SetNonPropertyAttemptedValueIsInvalidAccessor(deger =>
        string.IsNullOrWhiteSpace(deger) ? "Bu alan zorunludur." : $"'{deger}' geçerli bir değer değil.");
    mesajlar.SetUnknownValueIsInvalidAccessor(alan => $"{alan} için girilen değer geçerli değil.");
    mesajlar.SetValueIsInvalidAccessor(deger =>
        string.IsNullOrWhiteSpace(deger) ? "Bu alan zorunludur." : $"'{deger}' geçerli bir değer değil.");
    mesajlar.SetValueMustBeANumberAccessor(alan => $"{alan} bir sayı olmalıdır.");
    mesajlar.SetNonPropertyValueMustBeANumberAccessor(() => "Bu alan bir sayı olmalıdır.");
});

// SQLite veritabanı bağlantısı
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

// Randevu iş kuralları (MVC, API ve MCP aynı servisi kullanır)
builder.Services.AddScoped<RandevuService>();

// MCP sunucusu: yapay zekâ asistanlarının çağırabileceği araçlar
// (Mcp/VeterinerKlinikAraclari.cs). Stateless mod: her araç çağrısı
// ayrı bir HTTP isteğidir, böylece giriş yapan kullanıcı her istekte bilinir.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<McpAnahtarService>();
builder.Services
    .AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true)
    .WithToolsFromAssembly();

// Identity kullanıcı ve rol yönetimi
builder.Services
    .AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        // Ödevdeki "sau" şifresi için
        // geliştirme ortamında geçici kurallar
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequiredLength = 3;
        options.Password.RequiredUniqueChars = 1;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// MCP ucu çerez değil, üyenin kendi anahtarıyla korunur:
// "Authorization: Bearer vk_..." (Mcp/McpAnahtarDogrulayici.cs)
builder.Services
    .AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, McpAnahtarDogrulayici>(
        McpAnahtarDogrulayici.SemaAdi, null);

builder.Services.AddAuthorization(options =>
{
    // Sadece geçerli anahtarı olan ÜYELER MCP araçlarını kullanabilir
    options.AddPolicy("McpUye", policy => policy
        .AddAuthenticationSchemes(McpAnahtarDogrulayici.SemaAdi)
        .RequireAuthenticatedUser()
        .RequireRole("Uye"));
});

// Yetkisiz kullanıcıları giriş ekranına yönlendir
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";

    // API isteklerinde giriş sayfasına yönlendirme yerine
    // doğru HTTP kodunu dön: 401 (giriş yok), 403 (yetki yok)
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        else
            context.Response.Redirect(context.RedirectUri);

        return Task.CompletedTask;
    };

    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
        else
            context.Response.Redirect(context.RedirectUri);

        return Task.CompletedTask;
    };
});

var app = builder.Build();

// HTTP istek hattı
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// Kimlik doğrulama ve yetkilendirme
app.UseAuthentication();
app.UseAuthorization();

// MVC yönlendirme
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

// MCP ucu: http://localhost:5090/mcp
app.MapMcp("/mcp").RequireAuthorization("McpUye");

// Başlangıçta kullanıcı rollerini ve Admin hesabını oluştur
using (var scope = app.Services.CreateScope())
{
    await DbInitializer.InitializeAsync(
        scope.ServiceProvider,
        app.Configuration
    );
}

// Uygulamayı başlat
app.Run();
