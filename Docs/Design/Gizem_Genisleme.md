# Gizem ve Hikâye Genişletmesi (v1.0 ile Birleştirildi — Referans)

> Bu tasarım onaylandı ve `Docs/Lore/Zemheri_Hikaye.md` **v1.0** tek kaynağına işlenerek oyuna (`MysteryBuilder.cs`, `InterrogationSystem.cs`) aktarıldı.
> Güncel tek kaynak `Docs/Lore/Zemheri_Hikaye.md` dosyasıdır; aşağıdaki tablolar oyundaki kesinleşmiş kurguyu yansıtır.

## 1. Oyuncunun amacı (net ve her an görünür)

Defterin ilk sayfası (Gece 1) bir soru ile başlar ve oyun boyunca üç ana soru oyuncunun
"Dava Defteri"nde (yeni UI) açık durur:

1. **Dedem bu evde kırk yıldır neyden saklanıyordu?**  (Gece 1–3)
2. **Yusuf'a ne oldu?**  (Gece 7–11)
3. **Kapıdaki bana ne soracak, ben ne cevap vereceğim?**  (Gece 11–12)

Her gece sonunda bir soru kısmen cevaplanır, yeni bir soru açılır. Oyuncu "ne yapacağım" diye
değil "bunu neden sakladı" diye merak eder.

## 2. Gizem yapısı (ipucu ağı)

| Gizem sorusu | Yanlış (kırmızı) iz | Gerçek iz | Nerede |
|---|---|---|---|
| Dede neden kimseye anlatmadı? | Köylüler: "Dedeniz inatçı adamdı" | Defterde "adını ve sırrını açıkta bırakırsan O evde iz sürer" | Gece 1 defter, köylü kartları |
| Yusuf gerçekten donarak mı öldü? | Muhtarlık kaydı: "16 Ocak 1985, tipide dondu" | Doktor Raporu (`14 Ocak 1985`) ile Muhtarlık Kaydı (`16 Ocak 1985`) arasında **2 günlük tarih kayması** | Gece 7 kiler, Gece 11 bodrum |
| Taraklar neden saklanıyor? | "Hayvan kırpma aleti" | 1984 kışında dövülen 7 tarak (7 isim); 1'i 14 Ocak gecesi Yusuf'la karda kaldı, 2'si kırıldı, 4'ü Gece 3'te kilitlenir | Gece 3 kiler kutusu (`0740`), Gece 7 sandık (`1985`) |
| Bebek ağlaması kimin? | Evde bebek yok | Karakoncolos'un bu evde yıllar önce ilk taklit ettiği ses; Defter 3'te (Gece 7) açıklanır | Gece 1, 3, 7, 11 |
| Sorguda kimin adı verilmeli? | Kendi adını (Deniz) veya Yusuf'un adını vermek | Borçlu olan Hüsrev'in kendi adı — kırk yıllık borç ölünün adıyla kapanır | Gece 11 Son Sayfa / Kaset 3 / Mühürlü Vasiyet |

Her ipucu en az **iki yerden** doğrulanır; oyuncu yanlış çıkarım yapabilir (Karakoncolos "Yusuf'un
intikamı" sanılır) ve Gece 11'de bu kırılır.

## 3. Yeni içerik listesi

### Notlar ve belgeler (mevcut ~12'ye +14)
Dede defteri sayfaları (yılların gelişi), köylü mektupları, annenin eski mektubu, muhtarlık kaydı,
doktor raporu (Yusuf), çocuk resmi, ilaç/odun alışveriş defteri (tarih kayması ipucu), cenaze
zarfı, tarak ustasından makbuz, eski radyo programı notu, bodrum duvarına kazınmış yazılar,
dedenin ses kaseti dökümü (3 kaset), kapı pervazına kazınmış çizikler (kaç zemheri sayılmış).

### "Kartlar" — toplanabilir Köy Kartları (24 adet, Dava Defteri'nde koleksiyon)
Üç tür, hepsi evde saklı, bazıları bulmacayla açılır:
- **Kişi kartları** (8): Hüsrev, Yusuf, anne, muhtar, imam, komşu Gülsüm Nine… kısa biyografi.
- **İnanış kartları** (8): zemheri, Karakoncolos, yün tarağı, kuymak, kapıdan ses çağırma… gerçek
  folklor açıklaması (`Kaynaklar.md` temelli, saygılı).
- **Eşya/iz kartları** (8): fotoğraf, kaset, tarak, anahtar… "bu neden önemli?" notu.
Tamamlayan oyuncuya finalde genişletilmiş gizem varyasyonları (**"Hüsrev — Kapanan Borç"** / **"Yusuf — Karın İçine"**) ve Karakoncolos'un ek tepkisi açılır.

### Bulmacalar ve Kilitli Noktalar (v1.0 Kesinleşmiş Durum)
1. **Çatlak Ayna (`1401`)** — 14 Ocak takvim yaprağı ile açılır (Gece 1+); bodrum kasasına işaret eder.
2. **Kiler Demir Kutusu (`0740`)** — 7 tarak ve 40 kış çetelesiyle açılır (Gece 3+); Yusuf'un pirinç tarak künyesini (`YUSUF — 7`) verir.
3. **Kuzeydoğu Sandık Şifresi (`1985`)** — Dede'nin odasında; Yusuf'un kaybolduğu yıl (Gülsüm Nine'nin zarfı + Odun Defteri + Doktor Raporu) ile açılır.
4. **Duvar Saati (`0300`)** — Hüsrev'in saati durdurduğu vakit (Odun Defteri kenar notu); Vakit notu ve 4. fotoğraf parçasını açar.
5. **Fotoğraf Parçaları (4 parça)** — Farklı odalara ve kilitlere dağılmış 4 parça; 4. parçanın arkasında *"O gecenin karından"* yarım cümlesi yer alır.
6. **Ses Kasetleri (3 kaset + pilli el teybi)** — Mutfaktaki pilli teypte elektrik yokken de dinlenebilir; Kaset 3 borcun Hüsrev'in adında olduğunu söyler.
7. **Bodrum Demir Kasası (`4085`)** — Gece 11'de 40 çizik + 1985 ile açılır; Hüsrev'in Mühürlü Vasiyeti'ni verir.
8. **Destekleyici Belgeler:** Kiler kavanozları (1985 öncesi ev halkı → sonrası 40 yıl tek kişi) ve El Çizimi Mezar Haritası (Yusuf'un boş taşı). *(Not: İlk taslaktaki ayrı "tarak dizilimi" mini oyunu yerine 4 sağlam tarak toplama + `0740` kiler kutusu künyesi uygulanmıştır.)*

### Bebek ağlaması
Gece 1, 3, 7 ve 11'de duvarların/kilerin ardından ağlama; altyazı *"Bu evde bebek yok."* Hikâye bağlantısı: Karakoncolos'un bu evde yıllar önce ilk taklit ettiği ses; Defter 3'te (Gece 7) açıklanır.

## 4. Gece gece akış (v1.0 özet)

- **Gece 1:** Defter 1 + ocak/fener + anne telefonu + Kiler'de ilk bebek ağlaması + Çatlak Ayna (`1401`). Kural: kapıyı açma.
- **Gece 3:** Muhtar araması + evde kalan 4 sağlam demir tarağı kilitleme + Kiler Kutusu (`0740` → Yusuf künyesi) + pilli teyp & Kaset 1 + Kiler kavanozları (Kiler'de) + Annemin Mektubu + Kuyu notu.
- **Gece 7:** Çığ sonrası yol ve dış hat kesik; elektrik gider; kuymak + kapıda dede sesi (*"Kırk yıldır dışarıdayım"* taklit kayması) + sahte anne araması + Defter 3 (bebek ağlaması açıklaması) + yırtık sayfalar + Doktor Raporu (`14 Ocak 1985`) + Kaset 2 + Sandık (`1985`) & Saat (`0300`).
- **Gece 11:** Bodrum açılır; Köy Kayıt Defteri (`16 Ocak 1985` — 2 günlük tarih kayması), Son Sayfa, Eski Fotoğraf, 40 Çizik, Mezar Haritası, Kaset 3, Fotoğraf Parçası 3 ve Bodrum Kasası (`4085` → Mühürlü Vasiyet).
- **Gece 12:** Üç soru; cevaplar toplanan kanıtlarla açılır (kanıt eksikse seçenekler kilitli). `read_last_will && read_yusuf_tag` ikilisi en kapsamlı iyi sonu (**"Hüsrev — Mühürlü Vasiyet"**) açar.
- (Süre: gece başına 8–10 dk → toplam ~1,5 saat. Gündüz bölümleri ve ara geceler ileriki Faz 7'de.)

## 5. Durum (Tamamlandı)

1. Genişleme `Zemheri_Hikaye.md` v1.0'a işlendi.
2. Dava Defteri UI + 24 Köy Kartı + 5 şifreli nokta oyunda kuruldu.
3. TR + EN metinler `Assets/_Project/Localization/Strings.txt` içinde hizalandı.
4. ElevenLabs TR sesleri (telefonlar, kapı sesleri, sorular, kasetler ve SFX) üretildi.
