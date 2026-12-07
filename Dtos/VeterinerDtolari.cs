namespace VeterinerKlinik.Web.Dtos
{
    // DTO (Data Transfer Object): API'nin dışarıya verdiği veri şekli.
    // Veritabanı modelini (Veteriner) doğrudan döndürmeyiz; çünkü
    // KullaniciId gibi iç bilgiler sızmasın ve ilişkiler döngüye girmesin.

    // Hizmetin API'de görünen kısa hâli
    public record HizmetOzetDto(
        int Id,
        string Ad,
        int SureDakika,
        decimal Ucret);

    // Veteriner listesi ve detayında dönen bilgi
    public record VeterinerDto(
        int Id,
        string AdSoyad,
        string UzmanlikAlani,
        List<HizmetOzetDto> Hizmetler);

    // "Uygun hekimler" sorgusunun cevabı
    public record UygunHekimDto(
        int Id,
        string AdSoyad,
        string UzmanlikAlani,
        DateTime Baslangic,
        DateTime Bitis);
}
