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
| `ce11039` | Gamepad: Y hem iptal hem envanterdi, Start çalışmıyordu, ipuçları hep klavye tuşu gösteriyordu, "□" yanlış glif | Start = duraklat, LB = envanter, ipuçları cihaza göre (gamepad/dokunmatik) değişiyor, "A / ×" |
| `a10aa0e` | Bozuk `save.json` sessizce sıfırdan başlatıyordu | Bozuk dosya `.corrupt` olarak saklanıyor, `.bak` yedeğinden devam ediliyor |
| `c71f473` | Ön kapı ses kaynağı her yüklemede Console uyarısı veriyordu | Kaynak, playOnAwake kapalıyken ekleniyor |
| `6d61a41` | Aynı adlı iki kapı/çekmece/eşya aynı kayıt bayrağını paylaşabilirdi | Scene Health Check artık bu çakışmayı raporluyor (şu an 0 sorun) |

## 2. İncelenip sorun olmadığı görülenler

Işık bütçesi, korku yönetmeni (ScareDirector), lamba titremesi, ayarlar paneli, ipucu/etkileşim
arayüzü, halüsinasyon yönetmeni, intro sineması, ses yönlendirme, oda/iç mekân sesi, can ve soğuk
arayüzü, ayna, arşiv galerisi (10 son ve 24 kartın hepsi ulaşılabilir), event abonelikleri (hepsi
kaldırılıyor), `Update` içinde arama yok, kodda geçen tüm yerelleştirme anahtarları tabloda var (548 anahtar),
fontta eksik karakter yok.

## 3. Kalan riskler ve öneriler (öncelik sırasıyla)

**Yayından önce mutlaka**
1. **Şirket adı:** Player Settings → Company Name hâlâ `DefaultCompany`. Kayıt yolu buna bağlı
   (`AppData/LocalLow/DefaultCompany/Zemheri`); yayından *sonra* değişirse oyuncuların kayıtları kaybolur. Şimdi ayarla.
2. **Android paket adı** `com.Unity-Technologies.URP-Blank`; mobil aşamadan önce değiştirilmeli.
3. **Steamworks:** Steamworks.NET paketi + AppID bekliyor; NIGHT_* başarımlarının görünen adları Steam panelinde girilecek.

**Geliştirme ortamı**
4. Unity → Preferences → General → *Script Changes While Playing* → **Recompile After Finished Playing**.
   Şu anki ayar Play sırasında kod değişince intro/gece akışını kilitleyebiliyor (oyun hatası değil, editör davranışı).

**Oynanış / arayüz**
5. Ana menüde parlaklık ayarının görünür etkisi yok (menü sahnesinde post-process volume yok).
6. Envanter için öğretici ipucu yok.
7. Dokunmatikte sorgu sırasında "tekrar dinle" düğmesi yok.
8. Soğuk dengesi: ocak yanarken ondan uzun süre uzak kalan oyuncunun ısısı 0'a inebilir; bilinçli değilse ayarlanmalı.
9. `Zemheri_Hikaye.md` 5 gece anlatıyor, oyun tek bölüm (act) modunda; doküman ile kapsam eşitlenmeli.

**Temizlik**
10. Kullanılmayan eski olaylar (N03_COMB_SCRAPE, N11_TOUCH, N11_STEPS …) ve kullanılmayan `Karakoncolos.fbx`.
11. Kayıt bayrakları nesne adından üretiliyor (`picked_`, `unlocked_`): sahnedeki bir eşyayı yeniden adlandırmak
    eski kayıtlarda onu "alınmamış" yapar. Yeniden adlandırmadan kaçın; çakışmaları Scene Health Check yakalıyor.
12. Küçük stil/performans: `PlayerInteractor` içinde küçük bellek ayırmaları; `GetComponent` + null yerine `TryGetComponent`.
13. Pencere ayarları: `resizableWindow` kapalı, `forceSingleInstance` kapalı; Steam için gözden geçir.

## 4. Elle test listesi

1. Gamepad: **Start** duraklatma menüsünü açar; **Y** açık paneli kapatır; **LB** envanteri açar;
   ekrandaki ipuçlarında "A / ×", "X / □" görünür.
2. Build'de oyun sırasında **Alt-Tab**: oyun duraklamalı.
3. Ayarlar'da parlaklığı artır, kan öksürüğünü bekle: görüntü kararmamalı.
4. Kayıt kurtarma: oyunu kapat, `save.json` dosyasının sonunu sil, oyunu aç → önceki gecenin
   kaydından devam etmeli, yanında `save.json.corrupt` oluşmalı.
5. Kuymak buharı, kan damlaları, menüdeki kar yumuşak görünmeli (kare değil); kuyu gözleri bir kez çıkmalı.
6. Credits ekranı açılmalı; kilitli çekmecede "… ile aç" ipucu görünmeli.
7. Console'da "Only custom filters can be played" uyarısı çıkmamalı.
8. Zemheri → Tools → Scene Health Check → "OK (0 problems)".
9. Steam bağlanınca: Bölüm 2'ye geçince NIGHT_1 başarımı açılmalı.
