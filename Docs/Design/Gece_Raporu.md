# Gece Raporu — 23/24 Aralık 2026

Çalışma `gece-calismasi` dalında, her adım GitHub'a gönderildi. `master` olduğu gibi duruyor.
Beğenirsen birleştirmek için: `git checkout master` → `git merge gece-calismasi`. Beğenmezsen hiçbir şey yapmana gerek yok.

## Önce şunu dene

1. Unity'de `Assets/_Project/Scenes/MainMenu.unity` sahnesini aç, **Play**'e bas.
2. Yeni oyun başlat. Kulaklık tak, ışığı kapat.
3. Sonunda dur ve bana üç şey söyle: nerede korktun, nerede sıkıldın, nerede ne yapacağını bilemedin.

## Ne değişti

### Hikâye
Oyun artık tek bir gece ve dedenin mutfak masasına bıraktığı **beş kural** üzerine kurulu. Beşinci kural kâğıttan kazınmış.
Her bölüm seni bir kuralı bozmaya zorluyor. Asıl soru şu: on beş yıl önce o kapıdan içeri giren kimdi?
Ayrıntı: `Docs/Lore/Zemheri_Hikaye.md`.

### Korku
- **Üç varlık** var: Karakoncolos, **Donmuş** (yaşlı adam) ve **kırmızı atkılı çocuk**.
- Zamanlayıcıyla gelen korkular kalktı. Yerine evi, bakışını ve ışığını izleyen 20 farklı karşılaşma var; nereden çıkacakları önceden belli değil. Son eklenen dördü: halıların üstünden uzanan kırmızı ip, kapı aralığındaki yüz, camın dibinde bekleyenler ve senden sonra gelen ayak sesleri.
- **Yaşayan ev:** Sen bakmazken ev değişiyor. Üçüncü bir kaşık beliriyor, duvardaki fotoğraf ters dönüyor, tabure duvara yanaşıyor (13 değişiklik).
- **Av:** Seni odadan odaya arıyorlar, sesini duyuyorlar, dolabı açabiliyorlar. İlk yakalanışta yere atıyorlar, ikincisinde gece bitiyor.
- **El aynası:** Arkandakini gösterir. Bazı şeyler yalnızca aynada görünür ve yalnızca aynayla uzaklaşır.
- **İlk anı** ve **On Beş Kış:** Karda ışıklı bir kapıya yürüyorsun, sonra on beş yılı tek bir koridorda geçiyorsun. Pencerelerdeki çocuk her kışta biraz daha yaklaşıyor.

### Sesler
- Oyunun konuşmalarının İngilizcesi üretildi ve bağlandı (ElevenLabs).
- İki istisna: `N11_UNKNOWN_01` ve `N11_UNKNOWN_02` bilerek yalnızca Türkçe.
- Bütün seslerin düzeyi eşitlendi; el sesleri (kâğıt, demir, kâse, anahtar) ve çarpan kapılar eklendi.
- **Telefon** senin 17.15'teki oyununda fark edilmemişti: zil yükseltildi, ipucu sen açana kadar her çalışta yineleniyor.
- **Çocuğun sesi yok, yalnızca yazısı var.** ElevenLabs çocuk sesi üretmeyi reddetti; bunu aşmaya çalışmadım. Sessiz olması sahneye de yakıştı.

### Görüntü
- Lambalar, ay ışığı, pencere önündeki tozlu ışık huzmeleri, gerçek pencere boşlukları ve buzlu camlar yenilendi; ışık yeniden pişirildi.
- Ana menü artık üç boyutlu bir sahne.
- Mumlar, kâğıtlar, kasetler, bakır kâseler ve onlarca küçük ev eşyası eklendi.
- Bahçe, ahır, soba ve mobilyalar yeniden modellendi. Kilerde artık gerçek un çuvalı, tereyağı ve peynir var.
- Duvarlar gerçek eski sıva, kapılar menteşeli ve mandallı tahta kapı, ahır ve tavan arası dik tahta kaplama oldu.
- Yırtık fotoğraf artık çizim değil, gerçek görünümlü bir baskı. Bulmacada dört parçayı elinle yerine oturtuyorsun. Görsel yapay zekâ ile üretildi (ElevenLabs); Credits ve Steam beyanına yazıldı.
- Dedenin odasındaki yıldız kalktı; yerine hikâyeye uyan, kırk çentikli kül halkası çizildi.

### Düzeltilen hatalar (öne çıkanlar)
- **Devam Et:** Her basışta bölüm başı kaydının üstüne yazıyordu; ölünce bölüm doğru yerden başlamıyordu.
- Oyunu ölüm ekranında kapatınca başarısız deneme kayıtta kalıyordu.
- Ocağa atılan odun, hemen çıkılırsa boşa gidiyordu.
- Bir kez olması gereken korkular her "Devam Et"te yeniden başlıyordu.
- Dava defteri daha ilk dakikada bodrumu ve kasayı ele veriyordu.
- Yırtık fotoğrafın parçaları, birleşince görünen resme uymuyordu.
- Hedef yazıları bazen yanlış yeri gösteriyordu (ahır anahtarı, kiler kutusu, bodrum).
- Gamepad'de B tuşu menüleri kapatırken aynı anda eğiltiyordu.

## Testler

| Test | Sonuç | Ne zaman |
|---|---|---|
| Baştan sona otomatik oynanış | 116 / 116 geçti | 24 Aralık 06.26. **Sonraki değişiklikler için yinelenmedi.** |
| Sahne sağlık denetimi | 0 sorun | 24 Aralık 10.07. Sonraki değişiklikler için yinelenmedi. |
| Windows sürümü | Açıldı, 144 FPS, kayıtta hata yok | 06.24'teki sahnelerle. Son hâliyle yeniden alınmadı. |
| Kodun derlenmesi | 0 hata | Her değişiklikten sonra |

Otomatik test oyunun **bitirilebildiğini** gösterir. Korkutucu, akıcı ya da dengeli olduğunu göstermez; bunu yalnızca sen oynayınca anlarız.

## Bilmen gerekenler

- **Kayıt dosyan:** Gece ilk testim, sen fark etmeden kaydının üstüne yazdı (00:53). Yedeği ondan sonra aldım. Yedekteki kayıt 3. bölümde; ilk hâlinden az da olsa farklı olabilir. Yedek: `Logs/SaveBackup_night`.
- **Asset Store'daki yaşlı adam** (`OldManZombie`) Donmuş olarak kullanılıyor.
- Çalışmayan eski olaylar duruyor: `Scare_N03_WINDOW`, `N11_WINDOW`, `N11_TOUCH` artık tetiklenmiyor. Silmedim.
- Yedinci tarak (`Item_SeventhComb`) hikâyeden çıktı ama dosyası duruyor.
- **Unity donması:** Işık pişirme 24 Aralık'ta birkaç kez Unity'yi kilitledi. Nedeni, bazı modellerin ışık haritası koordinatlarının ara sıra bozuk üretilmesi. Artık her pişirmeden önce denetleniyor ve pişirme yaklaşık 30 saniyede sorunsuz bitiyor.
- **Windows sürümü eskisinin üstüne yazıldı** (`Builds/Windows`, 13–18 Aralık tarihli dosyalar) ve yalnızca Direct3D 11 kullanıyor.
- **Hub erişim anahtarı:** Unity'nin komut satırına bakarken Unity Hub'ın geçici erişim anahtarı bir kez bu oturumun çıktısında göründü. İçin rahat etsin istersen Hub'da çıkış yapıp yeniden gir.
- 09.51'de oyunun penceresini deneme için açtım; tuşa basmadığım hâlde giriş sahnesi başladı. O sırada sen oynadıysan pencereyi kapatan bendim.
- **Gemini kotası** 24 Aralık'ta 16.00 sularında doldu. Dört denetim yarım kaldı (son düzeltmelerin incelemesi, performans, görsel eleştiri, eksik sesler), yazım denetimi de yapılamadı.

## Kaldığımız yer (24 Aralık 18.00)

- Sahneler yeni sıva, kapı, fotoğraf, pençe izleri ve korku temposuyla kuruldu; ışık pişirildi, sağlık denetimi 0 sorun.
- **Henüz yapılmadı:** bu hâliyle otomatik oynanış testi, oyun içi denemeler (fotoğraf panosu, notlardaki resimler, yeni tempo, telefon, kapılar) ve yeni Windows sürümü.
- Gemini kotası 20.50 sularında açılıyor; yarım kalan dört denetim ona verilecek.
