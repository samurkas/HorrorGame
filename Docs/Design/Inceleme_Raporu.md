# ZEMHERİ — Kod İncelemesi ve Hata Düzeltmeleri (2026-12-19)

Tüm oyun kodu (Core, Player, Interaction, Horror, Puzzles, UI, Audio, Phone, Editor araçları),
yerelleştirme tabloları, giriş haritası, sahne kurulumu ve kayıt sistemi incelendi. Bulunan
hatalar düzeltildi, her biri Unity'de derlenip Play modunda doğrulandı ve ayrı commit olarak kaydedildi.

## 1. Düzeltilen hatalar

| Commit | Sorun | Çözüm |
|---|---|---|
| `68f13e7` | Saklanırken ayak sesi duyuluyordu | Kontrolcü kapanınca hız sıfırlanıyor |
| `979c03f` | Ölüp yeniden denemeden sonra hikâye sırası bozulabiliyordu, olaylar çakışıyordu | Bayrak/olay sürekliliği düzeltildi |
| `457a975` | Yerelleştirilmiş metinler her karede yeniden aranıyordu; kuyu korkusu tekrar ediyordu | Metin ve çekmece envanteri önbelleği; kuyu gözleri bir kez |
| `120169e` | Lisans eksikleri (MIT/OFL bildirimleri, bazı asset atıfları) | `ThirdPartyNotices.txt`, credits tamamlandı; kilitli çekmecede "… ile aç" ipucu |
| `e667a29` | Oynanış denetimi geliştiricinin kaydını/ayarlarını siliyordu | Denetim önce yedekliyor, sonra geri yüklüyor |
| `56acec2` | Kodla üretilen parçacıklar (buhar, kan, kar) opak kare görünüyordu | Yumuşak alfa sprite malzemesi |
| `a710f33` | Saat 00 gösteriyordu; saklanma kamerası her seferinde aranıyordu | Saat 12; kamera önbelleği; kapı sesi doğru kanalda |
| `08a253b` | Alt-Tab yapınca gece arka planda akmaya devam ediyordu | Pencere odağı kaybolunca oyun duraklıyor (yalnız build'de) |
| `3b3d527` | NIGHT_* Steam başarımları tek bölüm modunda alınamıyordu | Bölüm ilerledikçe ilgili başarımlar açılıyor (eski kayıtlar da yakalanıyor) |
| `33c506b` | Kan öksürüğü görüntüyü karartıyor, parlaklık ayarını sıfırlıyordu | Efekt yalnız kendi değerlerini değiştiriyor; parlaklık korunuyor |
| `ce11039` | Gamepad: Y hem iptal hem envanterdi, Start çalışmıyordu, ipuçları hep klavye tuşu gösteriyordu, "□" yanlış glif | Start = duraklat, LB = envanter, ipuçları cihaza göre, "A / ×" |
| `a10aa0e` | Bozuk `save.json` sessizce sıfırdan başlatıyordu | Bozuk dosya `.corrupt` olarak saklanıyor, `.bak` yedeğinden devam ediliyor |
| `c71f473` | Ön kapı ses kaynağı her yüklemede Console uyarısı veriyordu | Kaynak, playOnAwake kapalıyken ekleniyor |
| `6d61a41` | Aynı adlı iki kapı/çekmece/eşya aynı kayıt bayrağını paylaşabilirdi | Scene Health Check bu çakışmayı raporluyor (şu an 0 sorun) |
| `6b4e533` | Dokunmatik kontrollerde envanter açılamıyordu; sorgu tekrar dinlenemiyordu | "Eşyalar" düğmesi; sorgu açıkken görünen "Tekrar dinle" düğmesi |
| `6ee9076` | Envanter hiç anlatılmıyordu | İlk eşya alındığında tek seferlik, cihaza göre ipucu |
| `f2c1b0e` | Ana menüde parlaklık ayarı hiçbir şey yapmıyordu | Menüye kendi pozlama hacmi eklendi |
| `90c0794` | Etkileşim aramasında her karede `GetComponentInParent` (proje kuralına aykırı) | Sonuç collider başına önbelleğe alındı |
| `09c9465` | İki kopya aynı `save.json`'a yazabilirdi; Android paket kimliği şablon değeriydi | Tek örnek zorlandı; Android kimliği `com.zemheri.game` (geçici) |
| `412c707` | Ultra kalitede TAA seçiliyordu ama URP asset'inde MSAA açıktı; URP TAA'yı iptal edip build günlüğüne her saniye uyarı basıyordu | MSAA açıksa Ultra, SMAA (High) kullanıyor; build günlüğünde TAA uyarısı kalmadı |

## 2. Düzeltilmesi gerekmeyenler / yanlış alarmlar

- **"Kullanılmayan eski olaylar" (önceki sürüm): yanlıştı.** `N03_COMB_SCRAPE`, `N11_STEPS` ve
  `N11_TOUCH` Gece 3 ve Gece 11 verisinde, bu geceler oyunda yükleniyor. Silinmedi.
- **Karakoncolos.fbx:** kasıtlı olarak tutuldu. `Docs/Credits.md` içinde "şu an sahnede kullanılmıyor"
  diye lisanslı olarak işaretli. Silmek bir içerik kararı; istersen kaldırılabilir (git geçmişinde kalır).
- **Soğuk sistemi:** ocak yanarken uzaktaki oyuncunun ısısı yavaş düşer, ama sağlık düşmez (sağlık
  kaybı yalnızca ocak sönükken). Tasarım gereği, değiştirilmedi.
- **Kayıt bayrağı isimleri (`picked_`, `unlocked_`):** kod değişikliği gerekmedi. Nesne yeniden adlandırılırsa
  eski kayıt etkilenir; Scene Health Check çakışmaları yakalıyor.
- **PlayerInteractor'da bellek ayırma:** raycast dizileri önceden ayrılmış; asıl sorun Update içindeki
  `GetComponent` çağrısıydı, o düzeltildi.

## 3. Yapılamayanlar ve nedenleri (senin tarafında kalanlar)

1. **Şirket adı (`DefaultCompany`):** Yayıncı adın gerekiyor. Değiştirirsen kayıt klasörü de değişir
   (`LocalLow/<Şirket>/Zemheri`); mevcut geliştirme kaydın eski klasörde kalır. Unity:
   Edit → Project Settings → Player → Company Name.
2. **Steamworks:** Steamworks.NET paketi ve AppID senin Steam hesabından gelir. `SteamService` hazır;
   AppID'yi `SteamService` bileşeninin alanına yazman yeterli.
3. **Script Changes While Playing:** bu bir editör tercihi (proje dosyasında değil) ve değiştirmek için
   belgelenmiş bir API yok. Unity: Edit → Preferences → General → Script Changes While Playing →
   **Recompile After Finished Playing**. Bu ayar açık değilken oyun açıkken kod değişirse intro veya gece akışı takılabilir.
4. **Tek bölüm kapsamı:** `NightManager.SingleChapterMode` sabit `true`; `Docs/Lore/Zemheri_Hikaye.md`
   ise 5 gece anlatıyor. Hangisinin esas alınacağı bir hikâye kararı; kod tarafı tek bölümde tutarlı.
5. **`GetComponent` + null → `TryGetComponent`:** yalnızca stil, davranış değiştirmez; çok dosyaya yayılır. Yapılmadı.

## 4. Bu turda doğrulananlar (Unity'de, otomatik)

- Derleme temiz; konsolda hata ya da uyarı yok.
- Ana menü parlaklığı: +1.0 EV'de pozlama 1, −0.5'te −0.5 oldu; ayar test sonunda eski değerine döndü.
- Yerelleştirme: `touch.inventory`, `touch.replay`, `tut.inventory` (+ `.pad`, `.touch`) çevrildi.
- Envanter ipucu: ilk eşya alındıktan sonra `tut_inventory` bayrağı kuruldu.
- Etkileşim önbelleği: oyun sırasında dolu; hata yok.
- Dokunmatik düğmeler (test için masaüstünde zorlandı): "Eşyalar" envanter olayını, "Tekrar dinle"
  sorgu olayını tetikliyor; "Tekrar dinle" yalnızca sorgu açıkken görünüyor.
- Sahne sağlık kontrolü: OK (0 sorun).
- Geliştirici kaydı test öncesi haline döndürüldü.

Gerçek bir telefon ya da tablette test edilmedi: "Tekrar dinle" düğmesinin yeri tahmini, sorgu panelini kapatmadığını elle kontrol et.

## 5. Elle test listesi

1. Gamepad: **Start** duraklatır; **Y** açık paneli kapatır; **LB** envanteri açar; ipuçları "A / ×" gösterir.
2. Build'de **Alt-Tab** oyunu duraklatır.
3. Ana menüde **Parlaklık** değişince ekran aydınlanmalı/kararmalı. Oyunda kan öksürüğü parlaklığı bozmamalı.
4. Bozuk kayıt: `save.json` sonunu sil → önceki kayıttan devam, yanında `save.json.corrupt`.
5. Kuymak buharı, kan damlaları, menüdeki kar yumuşak görünmeli; kuyu gözleri bir kez çıkmalı.
6. Credits ekranı açılmalı; kilitli çekmecede "… ile aç" ipucu görünmeli.
7. Konsolda "Only custom filters can be played" uyarısı çıkmamalı.
8. Zemheri → Tools → Scene Health Check → "OK (0 problems)".
9. Dokunmatik (telefon/tablet): "Eşyalar" envanteri açar; sorgu sırasında "Tekrar dinle" görünür ve soruyu tekrar çalar.
10. İlk eşya alındığında envanter ipucu bir kez çıkmalı.
11. Steam bağlanınca Bölüm 2'de NIGHT_1 açılmalı.
12. Editörde bir kez kendiliğinden açılmış bir duraklatma menüsü gördüm; tekrar üretemedim. Oyunda birkaç kez oynarken bu tekrar ederse haber ver.

## 6. Son build doğrulaması (2026-12-20)

- `Zemheri.exe` (Windows64, DX11, 362 MB) yeniden derlendi: 0 hata, 85 uyarı. 35 sn çalıştırıldı, günlükte hata/istisna yok, ~139 FPS.
- Otomatik uçtan uca oynanış denetimi (ana menü → 5 perde → son sorgu → "Hüsrev — Mühürlü Vasiyet" sonu): 0 hata, 0 çalışma zamanı istisnası.
- Sorgu/son metinlerindeki 31 yerelleştirme anahtarı TR + EN dolu; Scene Health Check: OK (0 sorun).
- Build yan etkileri (dinamik font atlası sıfırlanması, Addressables durum dosyası, bazı malzeme sürüm farkları) commit'e alınmadı, geri döndürüldü.
