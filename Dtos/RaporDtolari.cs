namespace VeterinerKlinik.Web.Dtos
{
    // Aşı geçmişi / aşı takvimi satırı
    public record AsiKaydiDto(
        int Id,
        int EvcilHayvanId,
        string HayvanAdi,
        string AsiAdi,
        DateTime YapilmaTarihi,
        DateTime? SonrakiDozTarihi,
        bool SonrakiDozGecikti);

    // Ciro raporunda bir veteriner ya da hizmetin satırı
    public record CiroKalemiDto(
        int Id,
        string Ad,
        int RandevuSayisi,
        decimal Ciro);

    // Ciro raporunun tamamı
    public record CiroRaporuDto(
        DateOnly Baslangic,
        DateOnly Bitis,
        int TamamlananRandevuSayisi,
        decimal ToplamCiro,
        decimal BeklenenCiro,
        List<CiroKalemiDto> VeterinerBazinda,
        List<CiroKalemiDto> HizmetBazinda);
}
