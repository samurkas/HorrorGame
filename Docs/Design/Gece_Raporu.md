# Gece Raporu — 23/24 Aralık 2026

Çalışma `gece-calismasi` dalında, her adım GitHub'a gönderildi. `master` olduğu gibi duruyor.
Beğenirsen birleştirmek için: `git checkout master` → `git merge gece-calismasi`. Beğenmezsen hiçbir şey yapmana gerek yok.

## Önce şunu dene

1. Unity'de `Assets/_Project/Scenes/MainMenu.unity` sahnesini aç, **Play**'e bas.
2. Yeni oyun başlat. Kulaklık tak, ışığı kapat.
3. Sonunda dur ve bana üç şey söyle: nerede korktun, nerede sıkıldın, nerede ne yapacağını bilemedin.

## Ne değişti

### Hikâye
Oyun artık tek bir gece ve dedenin mutfak masasına bıraktığı **beş kural** üzerine kurulu. Beşinci kuralın üstü çizilmiş.
Her bölüm seni bir kuralı bozmaya zorluyor. Asıl soru şu: on beş yıl önce o kapıdan içeri giren kimdi?
Ayrıntı: `Docs/Lore/Zemheri_Hikaye.md`.

### Korku
- **Üç varlık** var: Karakoncolos, **Donmuş** (yaşlı adam) ve **kırmızı atkılı çocuk**.
- Zamanlayıcıyla gelen korkular kalktı. Yerine evi, bakışını ve ışığını izleyen 16 farklı karşılaşma var; nereden çıkacakları önceden belli değil.
- **Av:** Seni odadan odaya arıyorlar, sesini duyuyorlar, dolabı açabiliyorlar. İlk yakalanışta yere atıyorlar, ikincisinde gece bitiyor.
- **El aynası:** Arkandakini gösterir. Bazı şeyler yalnızca aynada görünür ve yalnızca aynayla uzaklaşır.
- **İlk anı** ve **On Beş Kış:** Karda ışıklı bir kapıya yürüyorsun, sonra on beş yılı tek bir koridorda geçiyorsun. Pencerelerdeki çocuk her kışta biraz daha yaklaşıyor.

### Sesler
- Oyunun konuşmalarının İngilizcesi üretildi ve bağlandı (ElevenLabs).
- İki istisna: `N11_UNKNOWN_01` ve `N11_UNKNOWN_02` bilerek yalnızca Türkçe.
- **Çocuğun sesi yok, yalnızca yazısı var.** ElevenLabs çocuk sesi üretmeyi reddetti; bunu aşmaya çalışmadım. Sessiz olması sahneye de yakıştı.

### Görüntü
- Lambalar, ay ışığı, pencere önündeki tozlu ışık huzmeleri, gerçek pencere boşlukları ve buzlu camlar yenilendi; ışık yeniden pişirildi.
- Ana menü artık üç boyutlu bir sahne.
- Mumlar, kâğıtlar, kasetler, bakır kâseler ve onlarca küçük ev eşyası eklendi.

## Testler

| Test | Sonuç |
|---|---|
| Sahne sağlık denetimi | 0 sorun |
| Baştan sona otomatik oynanış | 116 / 116 geçti |

Otomatik test oyunun **bitirilebildiğini** gösterir. Korkutucu, akıcı ya da dengeli olduğunu göstermez; bunu yalnızca sen oynayınca anlarız.

## Bilmen gerekenler

- **Kayıt dosyan:** Gece ilk testim, sen fark etmeden kaydının üstüne yazdı (00:53). Yedeği ondan sonra aldım. Yedekteki kayıt 3. bölümde; ilk hâlinden az da olsa farklı olabilir. Yedek: `Logs/SaveBackup_night`.
- **Asset Store'daki yaşlı adam** (`OldManZombie`) Donmuş olarak kullanılıyor.
- Çalışmayan eski olaylar duruyor: `Scare_N03_WINDOW`, `N11_WINDOW`, `N11_TOUCH` artık tetiklenmiyor. Silmedim.
- Yedinci tarak (`Item_SeventhComb`) hikâyeden çıktı ama dosyası duruyor.
