using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinik.Web.ViewModels
{
    // Veterinerin muayene notu girdiği form
    public class MuayeneNotuViewModel
    {
        public int RandevuId { get; set; }

        // Sadece ekranda gösterilen bilgiler (formdan geri gelmez,
        // bu yüzden nullable: zorunlu alan sayılmasınlar)
        public string? HayvanAdi { get; set; }
        public string? HayvanTuru { get; set; }
        public string? HizmetAdi { get; set; }
        public DateTime RandevuTarihi { get; set; }

        [Required(ErrorMessage = "Muayene notu boş olamaz.")]
        [StringLength(2000, ErrorMessage = "Muayene notu en fazla 2000 karakter olabilir.")]
        [Display(Name = "Muayene Notu")]
        public string Not { get; set; } = string.Empty;
    }
}
