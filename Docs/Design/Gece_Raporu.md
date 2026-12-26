# Gece Raporu — 23–26 Aralık 2026

**Sırada ne var?** Kalan işler ve senin yapabileceğin adımlar: proje klasöründeki `YAPILACAKLAR.md`.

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
- Zamanlayıcıyla gelen korkular kalktı. Yerine evi, bakışını ve ışığını izleyen 24 farklı karşılaşma var; nereden çıkacakları önceden belli değil. Dalga dalga geliyorlar: giderek sıklaşıyor, en kötüsünden sonra ev susuyor.
- **Üç büyük sahne** eklendi: 2. bölümde kuyudan eve dönüş, 3. bölümde örtülü ayna (o yalnızca camda görünüyor), 4. bölümde bodrum (tavanda yürüyen, cevabını duyunca susuyor).
- **Yaşayan ev:** Sen bakmazken ev değişiyor. Üçüncü bir kaşık beliriyor, duvardaki fotoğraf ters dönüyor, tabure duvara yanaşıyor (13 değişiklik).
- **Av:** Artık gürültüyle çağırıyorsun: koşmak, kapı çarpmak, çekmece karıştırmak ve sönük ocak onları yaklaştırıyor. Seni odadan odaya arıyorlar, sesini duyuyorlar, dolabı açabiliyorlar. İlk yakalanışta yere atıyorlar, ikincisinde gece bitiyor.
- **El aynası:** Arkandakini gösterir. Bazı şeyler yalnızca aynada görünür ve yalnızca aynayla uzaklaşır.
- **Elektrik** artık aynanın örtüsü düştükten sonra kesiliyor; lambalar o anda sönüyor.
- **İlk anı** ve **On Beş Kış:** Karda ışıklı bir kapıya yürüyorsun, sonra on beş yılı tek bir koridorda geçiyorsun. Pencerelerdeki çocuk her kışta biraz daha yaklaşıyor.

### Sesler
- Oyunun konuşmalarının İngilizcesi üretildi ve bağlandı (ElevenLabs).
- İki istisna: `N11_UNKNOWN_01` ve `N11_UNKNOWN_02` bilerek yalnızca Türkçe.
- Bütün seslerin düzeyi eşitlendi; el sesleri (kâğıt, demir, kâse, anahtar) ve çarpan kapılar eklendi.
- **Telefon** senin 17.15'teki oyununda fark edilmemişti: zil yükseltildi, ipucu sen açana kadar her çalışta yineleniyor.
- 36 yeni ses efekti (ElevenLabs): fener düğmesi, ahize, kilit tekerleri, kuyu ipi, kibrit, merdiven, toprakta ve halıda adımlar, menü sesleri.
- **Çocuğun sesi yok, yalnızca yazısı var.** ElevenLabs çocuk sesi üretmeyi reddetti; bunu aşmaya çalışmadım. Sessiz olması sahneye de yakıştı.

### Görüntü
- Lambalar, ay ışığı, pencere önündeki tozlu ışık huzmeleri, gerçek pencere boşlukları ve buzlu camlar yenilendi; ışık yeniden pişirildi.
- Ana menü artık üç boyutlu bir sahne.
- Mumlar, kâğıtlar, kasetler, bakır kâseler ve onlarca küçük ev eşyası eklendi.
- Bahçe, ahır, soba ve mobilyalar yeniden modellendi. Kilerde artık gerçek un çuvalı, tereyağı ve peynir var.
- Duvarlar gerçek eski sıva, kapılar menteşeli ve mandallı tahta kapı, ahır ve tavan arası dik tahta kaplama oldu.
- Yırtık fotoğraf artık çizim değil, gerçek görünümlü bir baskı. Bulmacada dört parçayı elinle yerine oturtuyorsun. Görsel yapay zekâ ile üretildi (ElevenLabs); Credits ve Steam beyanına yazıldı.
- Eller yeniden yapıldı: deri, tırnak, yün kazak kolu. Aynalarda havada duran el artık görünmüyor.
- Avluya dağlar, uzakta köy evleri, karlı çamlar, taze bir mezar ve taş kuyu geldi. Tavandan gerçek lambalar sarkıyor.
- Odalara kilimler, sedir, perdeler, asılı paltolar, bakır raf ve takvim eklendi.
- Dedenin odasındaki yıldız kalktı; yerine hikâyeye uyan, kırk çentikli kül halkası çizildi.

### 26 Aralık gecesi eklenenler
- **Kuyu:** İpi çekerken yarı yolda bir şey geri çekiyor ve aşağıdan dedenin sesi "Efendim?" diyor (TR + EN).
- **İki yeni saklanma yeri:** Mutfak masasının altı ve dedenin yatağının altı.
- **Avcılar** artık kendilerine en yakın kapıyı kullanıyor.
- **Aynalar** odayı gerçekten yansıtıyor. Deniz görünmüyor; gövde denendi, kötü durduğu için çıkarıldı.
- **Kâğıtlar** el yazısıyla yazıldı; ev telefonu, duvar saati paneli ve hatıra eşyaları yeniden modellendi.
- **Donmuş'un** derisi ve giysisi yeniden boyandı.
- **Fener** çok yakındaki taşı bembeyaz yakmıyor (kuyuda görüldü).
- **Kayıt:** Açık kapılar ve durduğun yer de kaydediliyor.

### Düzeltilen hatalar (öne çıkanlar)
- **Devam Et:** Her basışta bölüm başı kaydının üstüne yazıyordu; ölünce bölüm doğru yerden başlamıyordu.
- Oyunu ölüm ekranında kapatınca başarısız deneme kayıtta kalıyordu.
- Ocağa atılan odun, hemen çıkılırsa boşa gidiyordu.
- Bir kez olması gereken korkular her "Devam Et"te yeniden başlıyordu.
- Dava defteri daha ilk dakikada bodrumu ve kasayı ele veriyordu.
- Yırtık fotoğrafın parçaları, birleşince görünen resme uymuyordu.
- Hedef yazıları bazen yanlış yeri gösteriyordu (ahır anahtarı, kiler kutusu, bodrum).
- Gamepad'de B tuşu menüleri kapatırken aynı anda eğiltiyordu.
- Kapıda ses varken ön kapının etiketi "Kilitli" diyordu, oysa basınca kapı açılıyor ve gece bitiyordu. Artık "Aç" diyor.
- Bodrumda kasaya eğilmişken el aynası çocuğun başını kesiyor, arkasındaki Karakoncolos'u hiç göstermiyordu.
- Defter, duvar saati ve fotoğraf ekranları gamepad'de klavye tuşlarını yazıyordu. Oyunu gamepad ile başlatınca gelen ilk ipucu da öyleydi.
- Dedenin odasının kapısı içeri açılırken oyuncuyu duvarla masa arasındaki köşeye süpürüyordu. Kapılar artık hareket ederken oyuncuyu itmiyor.
- İlk açılış ekranının yazıları masanın üstünde okunmuyordu; gamepad ile parlaklığın "+" düğmesine ulaşılamıyordu.
- Duvar saati ayarlanırken kapıdan gelen sesin altyazısı düğmeleri örtüyordu.
- Etkileşim yazısı ("Aç", "Oku", "Cevap ver") fenerin aydınlattığı duvarda ve ekoseli örtüde okunmuyordu; koyu zemin eklendi. Girişteki kartların arkasına da yumuşak gölge geldi.
- Girişte ve saklanırken ekranın ortasındaki nişan noktası yazıların içinde duruyordu; artık yalnızca nişan alabildiğin zaman görünüyor.
- Saklanma ipucunun zemini yoktu ve altyazıyla çakışabiliyordu.
- Kayıt dosyası ana döngüde yazılıyor, her kapıda ve eşyada kısa bir takılma yapıyordu. Artık arka planda yazılıyor.

## Testler

| Test | Sonuç | Ne zaman |
|---|---|---|
| Baştan sona otomatik oynanış | 129 / 129 geçti | 26 Aralık 14.05; ondan sonra yalnızca iki yazı zemininin koyuluğu değişti |
| Bot, 5. bölüm (`act5.txt`) | 0 hata: eldiven, On Beş Kış, üç soru, "Kara" sonu | 26 Aralık 11.56 |
| Bot, sekiz sonun hepsi (`ending_*.txt`) | 0 hata; ölünce bölüm başına, bitince ana menüye dönüyor | 26 Aralık 12.03–12.13 |
| Bot, avlanma (`hunt.txt`) | 0 hata: dolapta iki avdan kurtuldu, sonra yakalandı ve kontrol geri geldi | 26 Aralık 12.13 |
| Bot, soğuk (`cold.txt`) | 0 hata: dört aşama sırayla geldi, sonunda "Donma" | 26 Aralık 12.15 |
| Bot, "Devam Et" (`continue.txt`) | 0 hata: aynı oda, aynı yer, kapılar bıraktığın gibi | 26 Aralık 12.18 |
| Bot, İngilizce (`english.txt`) | 0 hata: telefon, kaset ve kuyudaki ses İngilizce | 26 Aralık 12.20 |
| Bot, bodrumda el aynası (`cellar_mirror.txt`) | 0 hata: camda çocuğun yüzü, arkasında Karakoncolos | 26 Aralık 12.29 |
| Bot, yakalanırken oyundan çıkma (`quit_caught.txt`) | 0 hata: "Devam Et" yakalanmadan önceki yerden sürüyor | 26 Aralık 12.30 |
| Bot, gamepad ile menüler (`menus.txt`) | 0 hata: ayarlar, arşiv, envanter, defter, kod kilidi, fotoğraf | 26 Aralık 12.31 |
| Sahne sağlık denetimi | 0 sorun | 26 Aralık 12.56, son sahnelerle |
| Bot, yeni saklanma yerleri (`hide_new.txt`) | 0 hata: yatağın ve masanın altında birer kovalamadan kurtuldu | 26 Aralık 13.26 |
| Bot, 4. bölüm (`act4.txt`) | 0 hata: ahır, bodrum, tavan arası, fotoğraf; masanın altında Donmuş'tan kurtuldu | 26 Aralık 13.11 |
| Bot, aynanın tuttuğu kapı (`mirror_door.txt`) | 0 hata: tutulan kapının içinden geçilemiyor | 26 Aralık 13.22 |
| Kuyudaki çekişme, oyun içinde | Çekiş, ses, yazı ve anahtar çalıştı | 26 Aralık 02.46 |
| Ayna sahnesi, oyun içinde | Yazı, camdaki adam, dedenin sesi ve kovalama çalıştı | 25 Aralık |
| Bodrum sahnesi, oyun içinde | Soru, cevap, taşların düşmesi ve ay ışığı çalıştı | 25 Aralık |
| Bot, kuyudan dönüş (`well.txt`) | 0 hata: odun yığınının oradan gelen figür ve karda bıraktığı izler, sonra sobanın başındaki çocuk | 26 Aralık 13.02 |
| Bot, 3. bölüm (`act3.txt`) | 0 hata: sandık, örtülü ayna, duvar saati, kuymak, ahır kapısı | 26 Aralık 13.01 |
| Bot, içeri açılan kapı (`door_corner.txt`) | 0 hata: aynı köşeden iki kez çıktı | 26 Aralık 12.51 |
| Bot, ilk açılış ekranı (`firstrun.txt`) | 0 hata: dil, parlaklık ve "Devam", hepsi gamepad ile | 26 Aralık 12.56 |
| Bot, duvar saati (`clock.txt`) | 0 hata: ses gelirken düğmeler açıkta | 26 Aralık 13.06 |
| Bot, .exe içinde (1920×1080) | 0 hata: 1. ve 2. bölüm, kovalamalar, menüler, "Devam Et" | 26 Aralık 14.08–14.18, 14.06'daki deneme sürümü |
| Bot, .exe içinde (1920×1080) | 0 hata: 3., 4. ve 5. bölüm, "Kara" sonu, yeni saklanma yerleri, ilk açılış, İngilizce | 26 Aralık 13.39–14.02, 13.39'daki deneme sürümü (aradaki fark yalnızca yazıların okunurluğu) |
| .exe'nin hızı | Ortalama 142 FPS (ekranın sınırı 144); arada kısa takılmalar var: 20 saniyelik dilimlerde en uzun karenin ortancası 62 ms, ev açılırken bir kez 330–410 ms; ev yaklaşık 2 saniyede açılıyor | 26 Aralık, aynı koşular |
| Kodun derlenmesi | 0 hata | Her değişiklikten sonra |

Otomatik test oyunun **bitirilebildiğini** gösterir. Korkutucu, akıcı ya da dengeli olduğunu göstermez; bunu yalnızca sen oynayınca anlarız.

## Bilmen gerekenler

- **Kayıt dosyan:** Gece ilk testim, sen fark etmeden kaydının üstüne yazdı (00:53). Yedeği ondan sonra aldım. Yedekteki kayıt 3. bölümde; ilk hâlinden az da olsa farklı olabilir. Yedek: `Logs/SaveBackup_night`.
- **Asset Store'daki yaşlı adam** (`OldManZombie`) Donmuş olarak kullanılıyor.
- Çalışmayan eski olaylar duruyor: `Scare_N03_WINDOW`, `N11_WINDOW`, `N11_TOUCH` artık tetiklenmiyor. Silmedim.
- Yedinci tarak (`Item_SeventhComb`) hikâyeden çıktı ama dosyası duruyor.
- **Unity donması:** Işık pişirme 24 Aralık'ta birkaç kez Unity'yi kilitledi. Nedeni, bazı modellerin ışık haritası koordinatlarının ara sıra bozuk üretilmesi. Artık her pişirmeden önce denetleniyor ve pişirme yaklaşık 30 saniyede sorunsuz bitiyor.
- **Windows sürümü eskisinin üstüne yazıldı** (`Builds/Windows`) ve yalnızca Direct3D 11 kullanıyor.
- **.exe'nin ayarları Unity'dekinden ayrı.** Eski bir oyundan kalma: dört ses düzeyi 0, altyazı kapalı, parlaklık +1,4. Onları değiştirmedim; ses gelmezse `Ayarlar`dan aç.
- **Hub erişim anahtarı:** Unity'nin komut satırına bakarken Unity Hub'ın geçici erişim anahtarı bir kez bu oturumun çıktısında göründü. İçin rahat etsin istersen Hub'da çıkış yapıp yeniden gir.
- 09.51'de oyunun penceresini deneme için açtım; tuşa basmadığım hâlde giriş sahnesi başladı. O sırada sen oynadıysan pencereyi kapatan bendim.

## Kaldığımız yer (26 Aralık)

- Sahneler son hâliyle kuruldu, ışık pişirildi, sağlık denetimi temiz.
- Oynanış denemesi İsmail'de.
- `Builds/Windows/Zemheri.exe` 14.08'de derlendi, henüz hiç açılmadı. Bot deneme sürümünü (`Builds/Test`) oynadı. Sonraki tek değişiklik (yazı zeminlerinin koyuluğu) iki sürümde de yok.
- Sıradaki işler `YAPILACAKLAR.md` dosyasının başında.
- Performans incelendi: her karede çalışan kodda pahalı bir iş yok. Botun ölçtüğü hız Unity içinde (4K) ortalama 71–103 FPS, .exe'de (1080p) 142 FPS.
- Korku ritmi hesaplandı: yavaş oynanan gecede korkular tükeniyordu. Kullanılmış bir korku artık son gelişinden 15 dakika sonra geri dönebiliyor (`EncounterDirector`, Renew Seconds). Gecede bir kez olması gerekenler dönmüyor.
- Kalan her şey `YAPILACAKLAR.md` içinde.
