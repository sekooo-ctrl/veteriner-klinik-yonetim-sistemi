# Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| | 1. Öğrenci | 2. Öğrenci |
|---|---|---|
| **Öğrenci No** | B241210085 | B241210065 |
| **Ad Soyad** | Serkan Osman Çakmak | Melih Eray İğrek |
| **Ders Grubu** | 1-B | 1-B |
| **GitHub** | [sekooo-ctrl](https://github.com/sekooo-ctrl) | [Meliheray25](https://github.com/Meliheray25) |

**Proje deposu:** https://github.com/sekooo-ctrl/-veteriner-klinik-yonetim-sistemi

## Proje Hakkında
Sakarya Üniversitesi Web Programlama dersi kapsamında
ASP.NET Core MVC kullanılarak geliştirilen veteriner
kliniği yönetim sistemidir.

Üyeler evcil hayvanlarını ve aşı kayıtlarını tutar, çevrimiçi randevu alır;
veterinerler randevuları onaylar ve muayene notu yazar; yönetici kliniğin
hizmetlerini, veterinerlerini ve çalışma saatlerini yönetir. Aynı iş kuralları
web arayüzü, REST API ve MCP sunucusu tarafından ortak kullanılır.

## Proje Özellikleri

| Rol | Yapabildikleri |
|---|---|
| **Üye** | Evcil hayvan ekleme/düzenleme, aşı kayıtları, randevu alma, randevularını görme ve iptal etme, MCP asistanı için anahtar oluşturma |
| **Veteriner** | Kendi randevularını görme, onaylama/reddetme, muayene notu yazarak randevuyu tamamlama |
| **Admin** | Veteriner ve hizmet yönetimi, veterinerlerin çalışma saatleri, klinik çalışma saatleri, yönetim paneli (sayaçlar, onay bekleyen randevular), ciro raporu |

- Kullanıcı ve rol yönetimi (ASP.NET Core Identity)
- Evcil hayvan ve aşı kayıtları (üye yalnızca kendi hayvanlarını görür)
- Veteriner, hizmet ve çalışma saati yönetimi
- Randevu oluşturma, onaylama, reddetme, iptal ve tamamlama
- REST API (JSON, DTO, doğru HTTP durum kodları)
- MCP entegrasyonu

## Kullanılan Teknolojiler
- .NET 10, ASP.NET Core MVC
- Entity Framework Core + SQLite
- ASP.NET Core Identity (roller: `Admin`, `Veteriner`, `Uye`)
- Bootstrap 5, Bootstrap Icons, Nunito yazı tipi
- Model Context Protocol (`ModelContextProtocol.AspNetCore`)

## Kurulum

Gerekenler: **.NET 10 SDK**.

```bash
git clone https://github.com/sekooo-ctrl/-veteriner-klinik-yonetim-sistemi
cd -veteriner-klinik-yonetim-sistemi

# İlk admin hesabı (bilgiler repoya girmez, user-secrets'ta durur)
dotnet user-secrets set "SeedAdmin:Email" "<admin e-postası>"
dotnet user-secrets set "SeedAdmin:Password" "<şifre>"

dotnet run
```

`dotnet run` paketleri indirir, ilk açılışta SQLite veritabanını oluşturup
bütün migration'ları uygular; roller ve admin hesabı da otomatik oluşturulur
(`Data/DbInitializer.cs`). Adres: `http://localhost:5090`.

Migration'ları elle uygulamak isterseniz (isteğe bağlı):

```bash
dotnet tool install --global dotnet-ef --version 10.0.0
dotnet restore
dotnet ef database update
```

Klinik adı, adres ve telefon `appsettings.json` içindeki `Klinik` bölümünden
okunur ve ana sayfada gösterilir.

## Veritabanı (ER Diyagramı)

```mermaid
erDiagram
    IdentityUser ||--o{ EvcilHayvan : "sahibi (SahipId)"
    IdentityUser ||--o| Veteriner : "hesabı (KullaniciId)"
    EvcilHayvan ||--o{ AsiKaydi : "aşıları"
    EvcilHayvan ||--o{ Randevu : "randevuları"
    Veteriner ||--o{ Randevu : "randevuları"
    Hizmet ||--o{ Randevu : "hizmet"
    Veteriner }o--o{ Hizmet : "verdiği hizmetler"
    Veteriner ||--o{ VeterinerMusaitlik : "çalışma saatleri"

    IdentityUser {
        string Id PK
        string Email
        string UserName
    }
    EvcilHayvan {
        int Id PK
        string Ad
        string Tur
        string Irk "boş olabilir"
        DateTime DogumTarihi
        decimal Kilo
        string SahipId FK
    }
    Veteriner {
        int Id PK
        string Ad
        string Soyad
        string UzmanlikAlani
        string KullaniciId FK
    }
    Hizmet {
        int Id PK
        string Ad
        string Aciklama "boş olabilir"
        int SureDakika
        decimal Ucret
    }
    VeterinerMusaitlik {
        int Id PK
        int VeterinerId FK
        DayOfWeek Gun
        TimeOnly BaslangicSaati
        TimeOnly BitisSaati
    }
    Randevu {
        int Id PK
        int EvcilHayvanId FK
        int VeterinerId FK
        int HizmetId FK
        DateTime RandevuTarihi
        int SureDakika "hizmetten kopyalanır"
        decimal Ucret "hizmetten kopyalanır"
        RandevuDurumu Durum
        string MuayeneNotu "boş olabilir"
    }
    AsiKaydi {
        int Id PK
        int EvcilHayvanId FK
        string AsiAdi
        DateTime YapilmaTarihi
        DateTime SonrakiDozTarihi "boş olabilir"
    }
    KlinikCalismaSaati {
        int Id PK
        DayOfWeek Gun UK
        bool Kapali
        TimeOnly AcilisSaati
        TimeOnly KapanisSaati
    }
```

- **Veteriner – Hizmet** çoka çok ilişkidir; EF Core ara tabloyu kendisi oluşturur.
- **Randevu.Durum**: `Bekliyor`, `Onaylandi`, `Reddedildi`, `Tamamlandi`, `IptalEdildi`.
- **Randevu.SureDakika / Ucret** randevu alındığı anda hizmetten kopyalanır;
  hizmetin fiyatı sonradan değişse de eski randevular etkilenmez.
- **KlinikCalismaSaati.Gun** tekil indekslidir: her gün için tek kayıt olabilir.

## Randevu İş Kuralları
Bütün kurallar tek yerde, `Services/RandevuService.cs` içindedir. Üye randevu
formu, REST API ve MCP araçları aynı servisi kullanır. Bir randevu ancak şu
koşulların hepsi sağlanırsa alınabilir:

1. Geçmiş bir tarih/saat olamaz.
2. Seçilen veteriner bu hizmeti veriyor olmalıdır.
3. Klinik o gün açık olmalı ve randevu (hizmet süresi dahil) kliniğin
   açılış–kapanış saatleri içinde kalmalıdır.
4. Randevu (hizmet süresi dahil) veterinerin o günkü çalışma aralıklarından
   birine tamamen sığmalıdır.
5. Veterinerin aynı saatte `Bekliyor` ya da `Onaylandi` durumunda başka bir
   randevusu olmamalıdır. Reddedilen ve iptal edilen randevular saati boşaltır.

Örnek: veteriner 09:00–12:00 çalışıyor, hizmet 45 dakika ve 10:00–10:45 arası
dolu. 10:30 reddedilir (çakışma), 10:45 kabul edilir, 11:30 reddedilir
(12:15'te biterdi).

## Ekran Görüntüleri

**Ana sayfa:** klinik bilgileri, çalışma saatleri ve hizmetler.

![Ana sayfa](docs/site-ana-sayfa.png)

![Ana sayfa - hizmetler](docs/site-ana-sayfa-hizmetler.png)

**Randevu Al (üye):** hayvan, hizmet ve veteriner seçilir; uygun saatler
iş kurallarına göre listelenir.

![Randevu Al](docs/site-randevu-al.png)

**Randevu Yönetimi (veteriner):** veteriner yalnızca kendi randevularını görür;
onaylar, reddeder ya da muayene notu girer. Saati geçen bekleyen randevular
işaretlenir.

![Veteriner randevu yönetimi](docs/site-veteriner-randevu.png)

**Yönetim Paneli (admin):** özet sayılar, bu ayın cirosu ve onay bekleyen
randevular.

![Yönetim paneli](docs/site-admin-paneli.png)

## REST API

Bütün cevaplar JSON'dur. Korumalı uçlar oturum çerezini kullanır
(tarayıcıda giriş yapılmış olmalı); giriş yoksa **401**, yetki yoksa **403** döner.

| Metot | Adres | Yetki | Açıklama | Durum kodları |
|---|---|---|---|---|
| GET | `/api/veterinerler` | Herkes | Veterinerler ve verdikleri hizmetler | 200 |
| GET | `/api/veterinerler/{id}` | Herkes | Tek veteriner | 200, 404 |
| GET | `/api/veterinerler/uygun?hizmetId=&tarih=` | Herkes | Hizmeti veren ve o saatte boş olan hekimler | 200, 400, 404 |
| GET | `/api/veterinerler/{id}/uygun-saatler?hizmetId=&tarih=` | Herkes | Hekimin o gün alınabilecek saatleri | 200, 400, 404 |
| GET | `/api/asilar/hayvan/{hayvanId}` | Üye (kendi hayvanı), Veteriner, Admin | Hayvanın aşı geçmişi | 200, 401, 404 |
| GET | `/api/asilar/yaklasan?gun=30` | Üye (kendi hayvanları), Veteriner, Admin | Sonraki dozu yaklaşan veya gecikmiş aşılar | 200, 400, 401 |
| GET | `/api/raporlar/ciro?baslangic=&bitis=` | Admin | Ciro raporu (veteriner ve hizmet bazında) | 200, 400, 401, 403 |

Üye, başkasına ait bir hayvanın aşılarını isterse **404** alır; böylece o
hayvanın var olup olmadığı bile dışarı sızmaz.

### Örnek: veteriner listesi

```bash
curl http://localhost:5090/api/veterinerler
```

```json
[
  {
    "id": 1,
    "adSoyad": "Ayşe Yılmaz",
    "uzmanlikAlani": "Dahiliye",
    "hizmetler": [
      { "id": 1, "ad": "Genel Muayene", "sureDakika": 30, "ucret": 500.00 },
      { "id": 2, "ad": "Kuduz Aşısı", "sureDakika": 15, "ucret": 350.00 }
    ]
  }
]
```

### Örnek: uygun hekimler

```bash
curl "http://localhost:5090/api/veterinerler/uygun?hizmetId=1&tarih=2026-12-21T10:00"
```

```json
[
  {
    "id": 1,
    "adSoyad": "Ayşe Yılmaz",
    "uzmanlikAlani": "Dahiliye",
    "baslangic": "2026-12-21T10:00:00",
    "bitis": "2026-12-21T10:30:00"
  }
]
```

Eksik parametre:

```bash
curl -i "http://localhost:5090/api/veterinerler/uygun?hizmetId=1"
```

```http
HTTP/1.1 400 Bad Request

{ "mesaj": "hizmetId ve tarih (örn. 2026-12-10T10:00) zorunludur." }
```

### Örnek: bir hekimin uygun saatleri

```bash
curl "http://localhost:5090/api/veterinerler/1/uygun-saatler?hizmetId=1&tarih=2026-12-21"
```

```json
[ "2026-12-21T09:00:00", "2026-12-21T09:30:00", "2026-12-21T10:30:00" ]
```

### Örnek: aşı geçmişi (üye girişi gerekir)

```http
GET /api/asilar/hayvan/3
```

```json
[
  {
    "id": 7,
    "evcilHayvanId": 3,
    "hayvanAdi": "Pamuk",
    "asiAdi": "Karma Aşı",
    "yapilmaTarihi": "2026-11-02T00:00:00",
    "sonrakiDozTarihi": "2026-12-02T00:00:00",
    "sonrakiDozGecikti": true
  }
]
```

### Örnek: ciro raporu (admin girişi gerekir)

```http
GET /api/raporlar/ciro?baslangic=2026-12-01&bitis=2026-12-31
```

```json
{
  "baslangic": "2026-12-01",
  "bitis": "2026-12-31",
  "tamamlananRandevuSayisi": 3,
  "toplamCiro": 1350.00,
  "beklenenCiro": 500.00,
  "veterinerBazinda": [
    { "id": 1, "ad": "Ayşe Yılmaz", "randevuSayisi": 3, "ciro": 1350.00 }
  ],
  "hizmetBazinda": [
    { "id": 1, "ad": "Genel Muayene", "randevuSayisi": 2, "ciro": 1000.00 },
    { "id": 2, "ad": "Kuduz Aşısı", "randevuSayisi": 1, "ciro": 350.00 }
  ]
}
```

Ciro yalnızca `Tamamlandi` randevuları sayar; `beklenenCiro` henüz yapılmamış
`Onaylandi` randevuların toplamıdır. Örneklerdeki isimler ve tutarlar örnek
veridir.

## MCP Sunucusu
Uygulama `/mcp` adresinde bir MCP (Model Context Protocol) sunucusu sunar.
Böylece Claude, VS Code gibi bir yapay zekâ asistanı üyenin hesabına
bağlanıp "Pamuk'un bir sonraki aşısı ne zaman?" gibi soruları cevaplayabilir
veya randevu talebi oluşturabilir.

- Paket: `ModelContextProtocol.AspNetCore` (resmi C# SDK), Streamable HTTP, stateless mod
- Araçlar: `Mcp/VeterinerKlinikAraclari.cs`
- Kimlik doğrulama: `Mcp/McpAnahtarDogrulayici.cs`, `Services/McpAnahtarService.cs`
- İş kuralları web arayüzü ve REST API ile aynı: `Services/RandevuService.cs`

### Araçlar

| Araç | Parametreler | Ne yapar | Tür |
|---|---|---|---|
| `hizmetleri_listele` | – | Hizmetleri (Id, ad, süre, ücret) ve her hizmeti veren veterinerleri listeler | Okuma |
| `uygun_saatler` | `hizmetId`, `tarih` (yyyy-MM-dd) | O gün hizmeti verebilecek veterinerleri ve boş başlangıç saatlerini döner | Okuma |
| `asi_takvimi` | `hayvanAdi` | Üyenin kendi hayvanının geçmiş aşılarını ve yaklaşan/gecikmiş dozlarını döner | Okuma |
| `randevu_olustur` | `hayvanAdi`, `hizmetId`, `veterinerId`, `tarihSaat` (yyyy-MM-dd HH:mm) | Üyenin hayvanı için `Bekliyor` durumunda randevu talebi oluşturur | **Yazma** |

`randevu_olustur`, web formuyla aynı `RandevuService.RandevuOlustur` metodunu
kullanır: geçmiş tarih, hizmeti vermeyen veteriner, klinik veya veteriner
çalışma saati dışı ve çakışma durumlarında randevu oluşmaz, araç nedenini
açıklayan bir hata döner.

### Yetkilendirme
- Asistanlar tarayıcı çerezi kullanamadığı için her üye **Asistan** sayfasından
  kendi anahtarını (`vk_...`) oluşturur. Anahtar yalnızca oluşturulduğu anda
  bir kez gösterilir.
- İstemci anahtarı `Authorization: Bearer vk_...` başlığıyla gönderir.
  Anahtarsız veya geçersiz istek **401** alır. Uç yalnızca `Uye` rolüne açıktır.
- Veritabanında anahtarın kendisi değil SHA-256 özeti tutulur (Identity'nin
  `AspNetUserTokens` tablosu, ek migration yok).
- Araçlar isteği yapan üyenin kimliğiyle çalışır: bir üyenin anahtarıyla başka
  bir üyenin hayvanı sorgulanırsa "bulunamadı" döner.
- Anahtar yenilendiğinde veya iptal edildiğinde eskisi hemen geçersiz olur.

### Bağlanma

**1. Anahtar alın:** Siteye üye olarak girin → menüde **Asistan** →
**Anahtar Oluştur**.

**2a. MCP Inspector ile:**

```bash
npx @modelcontextprotocol/inspector
```

Açılan sayfada *Transport Type* olarak `Streamable HTTP`, URL olarak
`http://localhost:5090/mcp` girin; *Authentication* bölümünde başlık
`Authorization`, değer `Bearer vk_...` olsun. **Connect → Tools → List Tools**.

**2b. Claude Code (VS Code) ile:**

```bash
claude mcp add --transport http veteriner-klinik http://localhost:5090/mcp \
  --header "Authorization: Bearer vk_..."
```

Ardından Claude'a doğal dille sorulabilir: *"Pamuk'un aşı takvimi nedir?"*,
*"Pazartesi genel muayene için hangi saatler boş?"*

### Örnek çağrı

```bash
curl -X POST http://localhost:5090/mcp \
  -H "Content-Type: application/json" \
  -H "Accept: application/json, text/event-stream" \
  -H "Authorization: Bearer vk_..." \
  -d '{"jsonrpc":"2.0","id":1,"method":"tools/call",
       "params":{"name":"asi_takvimi","arguments":{"hayvanAdi":"Pamuk"}}}'
```

Aracın döndürdüğü içerik:

```json
{
  "hayvan": "Pamuk",
  "tur": "Kedi",
  "gecmis": [
    { "asi": "Kuduz", "yapilmaTarihi": "2025-12-20", "sonrakiDoz": "2026-12-20" },
    { "asi": "Karma", "yapilmaTarihi": "2025-11-01", "sonrakiDoz": "2026-11-30" }
  ],
  "yaklasan": [
    { "asi": "Karma", "tarih": "2026-11-30", "kalanGun": -15, "gecikmis": true },
    { "asi": "Kuduz", "tarih": "2026-12-20", "kalanGun": 5, "gecikmis": false }
  ]
}
```

Anahtarsız istek:

```http
HTTP/1.1 401 Unauthorized
WWW-Authenticate: Bearer
```

### Ekran görüntüleri

MCP Inspector ile `asi_takvimi` aracı: üyenin anahtarıyla bağlanıldı, araç
Pamuk'un geçmiş aşılarını ve yaklaşan/gecikmiş dozlarını döndürdü.

![MCP Inspector - asi_takvimi](docs/mcp-inspector-asi-takvimi.png)

Veri yazan `randevu_olustur` aracı: Pamuk için `Bekliyor` durumunda randevu
oluşturuldu; randevu web arayüzündeki "Randevularım" ve veterinerin
"Randevu Yönetimi" sayfasında da görünür.

![MCP Inspector - randevu_olustur](docs/mcp-inspector-randevu-olustur.png)

## Proje Durumu
Web arayüzü, REST API ve MCP sunucusu çalışır durumdadır. Son kontroller ve
sunum hazırlığı yapılmaktadır.
