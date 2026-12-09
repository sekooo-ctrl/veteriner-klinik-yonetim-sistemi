using System;
using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinik.Web.Models
{
    // Kliniğin haftanın bir günündeki genel açılış / kapanış saati.
    // Veterinerlerin kendi çalışma saatlerinden ayrıdır:
    // randevu hem klinik açıkken hem de veteriner çalışırken alınabilir.
    public class KlinikCalismaSaati
    {
        public int Id { get; set; }

        // Her gün için en fazla bir kayıt olur (veritabanında tekil indeks)
        [Required]
        public DayOfWeek Gun { get; set; }

        // Klinik o gün tamamen kapalı mı? (ör. Pazar)
        public bool Kapali { get; set; }

        [Required(ErrorMessage = "Açılış saati zorunludur.")]
        [DataType(DataType.Time)]
        public TimeOnly AcilisSaati { get; set; }

        [Required(ErrorMessage = "Kapanış saati zorunludur.")]
        [DataType(DataType.Time)]
        public TimeOnly KapanisSaati { get; set; }
    }
}
