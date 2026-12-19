# Steam Sayfası Metinleri (yayın hazırlığı)

> Oyun adı: **ZEMHERİ**. Aşağıdaki metinler İngilizce; Türkçe karşılıkları altta.
> **Seslendirme notu:** Oyun otantik Türkçe seslendirme + tam İngilizce/Türkçe altyazı ile sunulur (Ayarlar'da "Türkçe Ses + Altyazı" varsayılandır).

## Kısa açıklama (EN, ≤300 karakter)
Winter locks the village in. Your grandfather is buried, the storm will not stop, and something at the door
speaks in the voices of the people you love. A first-person folk horror set in one house over five nights,
inspired by the Anatolian legend of the Karakoncolos.

## Uzun açıklama (EN)
**ZEMHERİ** is a first-person psychological horror game built on Anatolian folklore. You are Deniz, home for
your grandfather's funeral, snowed into the old village house. In the coldest nights of winter, the
Karakoncolos comes to the door and calls you in the voices of your family.

- **One house, five nights.** The same rooms change every night: a barn, a cellar, a door that was locked.
- **Decide whether to answer.** Listening, answering and opening the door all have lasting consequences across nights.
- **Keep the stove alive.** Cold is a clock. Leave the fire and the night leaves you.
- **Piece together a forty-year-old secret** from notes, photographs, cassettes, and a village register.
- **Four endings** (plus secret mystery variations), decided by what you say when the creature asks your name.
- Rituals instead of weapons: combs, kuymak, a bowl on the threshold.
- Authentic Turkish voice acting with full English and Turkish interface & subtitles.

## Kısa açıklama (TR)
Kış köyü kapattı. Dedenin cenazesi kalktı, tipi dinmiyor ve kapıdaki şey sevdiklerinin sesiyle sesleniyor.
Karakoncolos inanışından esinlenen, tek evde geçen, birinci şahıs bir halk korkusu oyunu.

## Etiketler
Horror, Psychological Horror, Atmospheric, First-Person, Singleplayer, Folklore, Story Rich, Survival Horror

## Steam Cloud yapılandırması
- **Kayıt dosyası:** `Application.persistentDataPath/save.json`
- **Windows Steam Cloud yolu (Auto-Cloud):** `WinAppDataLocalLow/<CompanyName>/ZEMHERI/save.json`
- **Ayrım:** Oturum ilerlemesi (`NightIndex`, `Flags`) Yeni Oyun'da sıfırlanır; açılan sonlar (`UnlockedEndings`) ve toplanan Köy Kartları (`CollectedCards`) kalıcı profilde korunur.

## Başarımlar (Steamworks ID'leri)
| ID | Koşul |
|---|---|
| `NIGHT_1`, `NIGHT_3`, `NIGHT_7`, `NIGHT_11` | İlgili geceyi atlatmak — tek bölüm modunda: 2./3./4./5. perdeye ulaşmak (ID'ler aynı kalır; Steamworks'teki görünen adları "Perde I–IV atlatıldı" gibi güncellenebilir) |
| `ENDING_GOOD` | İyi son ("Hüsrev") |
| `ENDING_DENIZ` | Kötü son ("Deniz") |
| `ENDING_YUSUF` | Gizli döngü sonu ("Yusuf") |
| `ENDING_COMB` | Tarak sonu (yanlış 2./3. cevap) |
| `ENDING_DOOR` | Kapıyı sese açmak |
| `ENDING_FROZEN` | Soğuktan donmak |
| `SILENT_HOUSE` | Hiçbir gece kapıya cevap vermeden finali iyi sonla bitirmek |
| `MOTHER_CHECK` | Gece 1'de kapıdaki ses sırasında anneni sabit telefondan arayıp doğrulamak |
| `ALL_TAPES` | 3 kasetin tamamını bulup dinlemek |
| `ALL_CARDS` | 24 Köy Kartının tamamını toplamak |

## Yapay zekâ içerik beyanı (Steam "AI Generated Content Disclosure")
> This game uses AI-generated voice performances (ElevenLabs) for character voices and some sound effects.
> The voices were designed from scratch (no real person's voice was cloned). Story, code, level design and all
> other content were created by the developer.

(Not: Steam formunda "pre-generated content" olarak işaretlenir. Oyun içi çalışma anında üretim yoktur.)

## Sistem gereksinimleri (hedef)
Windows 10/11 64-bit, orta seviye PC, 1080p / 60 FPS hedefi. Gereksinim tablosu build ölçümünden sonra doldurulacak.

## Yapılacaklar (İsmail)
1. Steamworks hesabı + AppID (100 USD Steam Direct ücreti — **parayla ilgili, senin kararın**).
2. Capsule görselleri (header 460x215, capsule 616x353, 231x87, library 600x900), 5+ gerçek ekran görüntüsü, kısa oynanış fragmanı.
3. Steamworks.NET paketini ekle, `STEAMWORKS_NET` define'ını aç, `SteamService._appId` ve `steam_appid.txt` değerini gir, yukarıdaki 14 başarımı ve Auto-Cloud `save.json` yolunu Steamworks panelinde tanımla.
