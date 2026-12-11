using VeterinerKlinik.Web.Models;

namespace VeterinerKlinik.Web.ViewModels
{
    // Yönetim panelinin ihtiyaç duyduğu her şey tek nesnede.
    // ViewBag yerine tipli model: yazım hatası derleme anında yakalanır.
    public class AdminPanelViewModel
    {
        // Genel sayaçlar
        public int HayvanSayisi { get; set; }
        public int VeterinerSayisi { get; set; }
        public int RandevuSayisi { get; set; }
        public int HizmetSayisi { get; set; }

        // Günlük iş takibi
        public int BekleyenRandevuSayisi { get; set; }
        public int BugunkuRandevuSayisi { get; set; }
        public int YaklasanAsiSayisi { get; set; }

        // Bu ay "Tamamlandı" randevuların toplam ücreti
        public decimal BuAyCiro { get; set; }

        // Onay bekleyen en yakın randevular
        public List<Randevu> BekleyenRandevular { get; set; } = new();
    }
}
