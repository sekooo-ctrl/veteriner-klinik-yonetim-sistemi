using VeterinerKlinik.Web.Models;

namespace VeterinerKlinik.Web.ViewModels
{
    // Ana sayfada gösterilen bilgiler; hepsi veritabanından
    // veya appsettings.json'daki "Klinik" bölümünden gelir.
    public class AnaSayfaViewModel
    {
        public string KlinikAdi { get; set; } = string.Empty;
        public string Adres { get; set; } = string.Empty;
        public string Telefon { get; set; } = string.Empty;

        // Pazartesi'den Pazar'a: (gün adı, "09:00 - 18:00" / "Kapalı")
        public List<(string Gun, string Saatler)> CalismaSaatleri { get; set; } = new();

        public List<Hizmet> Hizmetler { get; set; } = new();
        public List<Veteriner> Veterinerler { get; set; } = new();
    }
}
