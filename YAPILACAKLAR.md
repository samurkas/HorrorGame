# Yapılacaklar — ZEMHERİ

Durum: 26 Aralık 2026. Oyun baştan sona oynanabiliyor ve bitirilebiliyor.
Buradaki işler sırayla yazıldı; ilk üçü bitmeden yayına geçme.

Gece neyin değiştiği `Docs/Design/Gece_Raporu.md` içinde. Hikâye `Docs/Lore/Zemheri_Hikaye.md` içinde (**içinde bütün sırlar var**, önce oyunu oyna).

---

## Yeni: `gelistirme` dalı (28 Aralık)

Kod yazıldı ve derleme denetiminden geçti, ama **Unity'de henüz hiç açılmadı**. Ana dala almadan önce:

- [ ] Unity'de aç. Console'da kırmızı hata var mı?
- [ ] `Zemheri/...` sahne sağlık denetimini çalıştır: yeni metinler ve bayraklar için sorun çıkmamalı.
- [ ] Bot planları: `door_visits.txt`, `door_visits_act4.txt`, `last_act.txt`, sonra eskilerden `act2.txt`, `act4.txt`, `hunt.txt`, `firstrun.txt`.
- [ ] Kendin oyna ve bak: kapıya yeni gelenlerden hangisine cevap vereceğini anlayabiliyor musun?

Yenilikler:

| Ne | Nerede ayarlanır |
|---|---|
| Kapıya üç yeni ziyaret (2. bölümde iki, 4. bölümde bir) | `Resources/DoorVisits/` içindeki dosyalar: hangi bölüm, ne kadar sessizlikten sonra |
| Son sahne kapıda verdiğin cevapları hatırlar | `ScriptableObjects/Interrogation_Night12`: cümle ve düşünme süresi |
| Bir sonu gördükten sonra menüde "Son Bölüme Dön" | Kendiliğinden çıkar |
| Hikâye Modu ve altyazı, ilk açılışta sorulur; Ayarlar'da da var | `HuntDirector` "Story mode", `Stove`, `InterrogationSystem` |
| Her bölümün ilk yakalanması affedilir (eskiden bütün gecede bir kez) | - |
| Odun tükenip kilitlenme düzeltildi: ahırda üç odun daha, Muhtar'dan üç odun, tekrar denemede daha dolu ocak | - |

12 yeni replik iki dilde seslendirildi, ama ses dosyaları henüz bu dalda değil (Git LFS'e buluttan yüklenemedi). `kapi_sesleri.zip` proje klasörüne çıkarılınca yerlerine gelirler. O zamana kadar cümleler altyazıyla görünür, sağlık denetimi de eksik ses bağlantısı gösterebilir. Dinle: kapının arkasından gelen kısık cümleler anlaşılıyor mu? Beğenmediğin cümleyi söyle, yeniden üretilir.

---

## Kaldığımız yer (26 Aralık, ara verdik)

**Sende olanlar:**

- [ ] Oyunu oyna ve notlarını yaz (1. bölüm). En önemlisi bu.
- [ ] Yayıncı adını ve oyun simgesini seç (5. bölüm).
- [ ] Beğendiysen çalışmayı ana dala al (3. bölüm).

**Bende olanlar.** Bana "YAPILACAKLAR'dan devam et" yazman yeter:

- [ ] Yeni .exe almak. Son küçük düzeltme (etkileşim yazılarının zemini daha koyu) 14.08'deki sürümde yok.
- [ ] `Builds/Windows/Zemheri.exe` dosyasını açıp denemek. Bot yalnızca deneme sürümünü oynadı; bu dosya derlendi ama henüz hiç açılmadı.
- [ ] Steam için en az 5 ekran görüntüsü seçmek. Adaylar çekildi, listesi `Docs/Design/Steam_Sayfasi.md` içinde.
- [ ] Mağaza kapaklarını yeni ölçülerde hazırlamak. Fikir: açık kapıda duran Karakoncolos ve oyunun adı.
- [ ] Oynarken yazdığın sorunları düzeltmek.

---

## 1. Oyunu baştan sona oyna (en önemlisi)

Otomatik test oyunun **bitirilebildiğini** gösteriyor. Korkutucu mu, sıkıcı mı, ipuçları yetiyor mu, bunu ancak sen oynayınca anlarız.

1. Unity'de `Assets/_Project/Scenes/MainMenu.unity` sahnesini aç, **Play**'e bas.
2. Yeni oyun başlat. Kulaklık tak, odanın ışığını kapat.
3. Oynarken şunları not et: nerede korktun, nerede sıkıldın, nerede ne yapacağını bilemedin.

Bölümleri deneme oyuncusuyla (oyunu kendi oynayan bir program) parça parça geçtim: beş bölüm, iki anı, sekiz sonun hepsi, avlanma, soğuk, "Devam Et", gamepad ile menüler ve İngilizce hatasız bitti. O program korkmaz, sıkılmaz ve ipucu aramaz; bunları ancak sen görürsün. Oynarken özellikle bak:

- [ ] **Kuyu, ip (yeni):** İpi çekerken bir şey geri çekiyor ve aşağıdan dedenin sesi "Efendim?" diyor. Korkuttu mu?
- [ ] **Kuyu (2. bölüm):** Anahtarı çektikten sonra eve dönüş. Biri odun yığınının oradan geliyor mu, avlu kapısı takılıyor mu, içeride sobanın başında çocuk var mı?
- [ ] **Örtülü ayna (3. bölüm):** Arkana hiç dönmezsen, hemen dönersen ve odadan çıkmazsan ne oluyor? Üçünü de dene.
- [ ] **Bodrum (4. bölüm):** Kapağın çarpması, tavandaki adımlar, taşlara dokunmak, çocuğa cevap vermek.
- [ ] **Bodrumda el aynası:** Eldiveni aldıktan sonra aynayı kaldır. Omzunun arkasında çocuk, onun arkasında Karakoncolos görünmeli.
- [ ] **Yeni saklanma yerleri:** Mutfak masasının altı ve dedenin yatağının altı. Bot ikisinde de kovalamadan kurtuldu. Sen de dene: oradan bakmak korkutucu mu?
- [ ] **Kovalama:** Dolaba saklan, yakalan, bir kere daha yakalan. Süre ve hız adil mi?
- [ ] **Soğuk:** Ocak sönünce ne kadar dayanabiliyorsun?
- [ ] **Telefon:** Zili duyuyor musun, açman gerektiğini anlıyor musun?
- [ ] **Sekiz son:** Kara, Kırk Kış Daha, Ağabey, Tarak, Yusuf, Kapı, Karanlıkta, Donma.
- [ ] **Devam Et:** Bir bölümün ortasında çık, geri gir. Doğru yerden başlıyor mu?
- [ ] **Gamepad** ile menüler, kilitler ve fotoğraf bulmacası.
- [ ] **İngilizce:** Ayarlardan dili değiştir, birkaç konuşmayı dinle.

## 2. Beğenmediğin değerleri değiştir

Kod yazmana gerek yok:

1. `House_Blockout` sahnesini aç.
2. Hierarchy'nin arama kutusuna `t:` ve tablodaki bileşen adını yaz (ör. `t:HuntDirector`).
3. Çıkan nesneyi seç, Inspector'da değeri değiştir, **Ctrl+S** ile kaydet.

| Ne istiyorsun? | Bileşen | Alan | Şimdiki değer |
|---|---|---|---|
| Kovalamalar daha seyrek ya da sık olsun | `HuntDirector` | Gap | 95–185 sn (90'ın altına inmez) |
| Karakoncolos daha yavaş ya da hızlı olsun | `HuntDirector` | Kara Walk / Kara Burst | 1,55 / 3,45 |
| Donmuş daha yavaş ya da hızlı olsun | `HuntDirector` | Frozen Walk | 0,65 |
| Gürültü onları daha az çeksin | `HuntDirector` | Run / Door / Drawer / Lock Pressure | 0,015 / 0,04 / 0,035 / 0,08 |
| Korkular arasında daha çok sessizlik olsun | `EncounterDirector` | Wave Rest | 70–110 sn |
| Bir dalgada daha çok korku olsun | `EncounterDirector` | Wave Size | 3–4 |
| Fener daha güçlü olsun | `Flashlight` | Base Intensity | 22 |

**Dikkat:** `Zemheri > Rebuild All Scenes` sahneleri koddan sıfırdan kurar ve elle yaptığın değişiklikleri siler. Kalıcı olmasını istediğin değeri bana söyle, koda yazayım.

**Yazıları değiştirmek için:** `Assets/_Project/Localization/Strings.txt` dosyasını düzenle (`anahtar | İngilizce | Türkçe`), sonra Unity'de `Zemheri > Build > Localization Tables`'a tıkla.

**Bir şey değiştirdikten sonra** şu ikisini çalıştır:

1. `Zemheri > Tools > Scene Health Check` → Console'da "OK (0 problems)" yazmalı.
2. `Zemheri > Debug > Run Full Playthrough Audit` → Console'da "FAIL 0" yazmalı. Yaklaşık 2,5 dakika sürer; o sırada Unity'ye dokunma.

## 3. Çalışmayı ana dala al

Her şey `gece-calismasi` dalında, `master` eski hâliyle duruyor. Oyunu beğendiysen proje klasöründe sırayla:

1. `git checkout master`
2. `git merge gece-calismasi`
3. `git push`

## 4. Windows sürümü

**`Builds/Windows/Zemheri.exe` 26 Aralık 14.08'de alındı.** Unity'yi açmadan çift tıklayıp oynayabilirsin. Tek eksiği son küçük düzeltme: etkileşim yazılarının zemini Unity'de biraz daha koyu.

- **Ses gelmezse:** .exe'nin ayarları Unity'dekinden ayrı durur ve eski bir oyundan kalma: dört ses düzeyi de 0, altyazı kapalı, parlaklık +1,4. Ana menüde `Ayarlar`dan sesleri aç.
- Bot deneme sürümünü oynadı: beş bölüm, "Kara" sonu, kovalamalar ve İngilizce hatasız. 3., 4. ve 5. bölümü yarım saat önceki sürümde oynadı; aradaki fark yalnızca yazıların okunurluğu. Hız 1920×1080'de ortalama 142 FPS, ev yaklaşık 2 saniyede açılıyor.
- `Builds/Test` (610 MB) botun oynadığı deneme sürümü. Kimseye verme, istersen sil.

Bir şey değiştirirsen yeni sürüm al: `Zemheri > Build Windows (.exe)`. Bir iki dakika sürer; Unity o sırada donmuş gibi görünür, kapatma.

- [ ] Oyunu .exe olarak baştan sona bir kez oyna.
- [ ] Başka bir bilgisayarda da dene. Hedef: orta seviye bilgisayarda 1080p / 60 FPS. Yalnızca senin bilgisayarında denendi.

## 5. Steam

Ayrıntı ve hazır metinler: `Docs/Design/Steam_Sayfasi.md`.

- [ ] Steamworks hesabı ve AppID (100 USD, senin kararın).
- [ ] Mağaza görselleri. Eski listedeki ölçüler geçersizmiş, Steam artık daha büyüklerini istiyor: 920×430, 462×174, 1232×706, 748×896, kütüphane için 600×900 ve 3840×1240 (`Steam_Sayfasi.md` içinde).
- [ ] En az 5 gerçek ekran görüntüsü ve kısa bir oynanış fragmanı.
- [ ] **Yayıncı adı:** Proje hâlâ "DefaultCompany" diyor. Kullanmak istediğin adı bana söyle, değiştireyim. Kayıt klasörü de bu ada bağlı, o yüzden yayından önce yapılmalı.
- [ ] **Oyun simgesi:** .exe'de Unity'nin kendi simgesi görünüyor. Mağaza görsellerini yaparken bir simge de seç.
- [ ] AppID gelince bana söyle: Steamworks.NET paketini, başarımları ve bulut kaydını bağlayayım.
- [ ] Yapay zekâ beyanı: metni hazır. Yeni eklenen 36 ses efekti ve yırtık fotoğraf da ElevenLabs ile üretildi, beyana dâhil.

## 6. Bilinen küçük kusurlar

Hiçbiri oyunun bitirilmesini engellemiyor:

- [x] Kapıların açık ya da kapalı olması kaydediliyor.
- [x] Duvar saati bulmacası 1. bölümde çözülemiyor.
- [x] 3. ve 4. kaset doğru sırada.
- [ ] Kapıdaki konuşmanın ya da sahte telefonun ortasında çıkarsan, dönünce baştan oynuyor. Bilerek böyle: yarım kalan konuşma kaçmasın.
- [x] Yakalanma sahnesinin ortasında ana menüye dönüp "Devam Et"e basmak denendi: oyun yakalanmadan önceki yerden, hatasız sürüyor.
- [ ] Aynalar Deniz'i hiç göstermiyor. Bir gövde denedim, kötü durdu ve çıkardım; boş ayna hikâyeye de uyuyor.
- [x] Kod incelemesinden kalan 11 küçük bulgu düzeltildi (`Docs/Design/Kod_Incelemesi.md`).
- [x] 5. bölüm ve sekiz son botla denendi (26 Aralık öğlen), hepsi hatasız.
- [x] Bodrumdaki el aynasında çocuğun başı kesiliyor, arkasındaki Karakoncolos görünmüyordu; düzeltildi.
- [x] Kapıda ses varken etiket "Kilitli" diyordu, oysa basınca kapı açılıyor ve ölüyordun. Artık "Aç" diyor.
- [x] Defter, duvar saati ve fotoğraf ekranında gamepad tuşları yazmıyordu; eklendi.
- [x] Dedenin odasının kapısı içeri açılırken seni duvarla masa arasındaki köşeye itiyordu. Artık hiçbir kapı itmiyor, hareket ederken içinden geçebiliyorsun.
- [x] Oyunu ilk kez açana gelen ekranın yazıları masanın üstünde okunmuyordu ve gamepad ile parlaklığın "+" düğmesine ulaşılamıyordu; düzeltildi.
- [x] Oyunu gamepad ile başlatınca ilk ipucu klavye tuşlarını yazıyordu; düzeltildi.
- [x] Duvar saatini ayarlarken kapıdan ses gelirse altyazı düğmelerin üstüne biniyordu; düzeltildi.
- [x] "Aç", "Oku" gibi etkileşim yazıları aydınlık duvarda ve ekoseli örtüde okunmuyordu; arkalarına koyu zemin geldi.

## 7. İstersen: oyunu daha iyi yapacak fikirler

- [x] Kod incelemesi yapıldı; oyunu bozan hatalar düzeltildi (oyunda denenmedi).
- [x] Performans incelemesi (26 Aralık). Her karede çalışan 89 yer okundu, pahalı bir şey yok. Ölçülen hız odaya göre ortalama 71–103 FPS (Unity içinde, 4K çözünürlükte, senin bilgisayarında); en yavaş yer koridor ve tavan arası. Kalan tek konu ara sıra olan kısa takılmalar.
- [x] Bütün yazıların son yazım denetimi yapıldı (İngilizce ve Türkçe).
- [x] Gecenin korku ritmi incelemesi (26 Aralık). Oyunun gerçek değerleriyle yüzlerce gece bilgisayarda canlandırıldı. Yavaş oynanan gecede korkular 4. bölümde bitiyordu (5 dakikaya varan boşluklar). Artık bir korku, son gelişinden 15 dakika sonra geri dönebiliyor; en uzun boşluk yaklaşık 2 dakikaya indi. Bu bir hesap, gerçek oyunda ölçülmedi: Unity içinde en az 20 dakika oynarsan `playtest_log.csv` dosyasından ölçülebilir (.exe bu dosyayı yazmıyor).
- [x] 4. bölümde, telefon hattı kesildikten sonra anneden gelen bir arama.
- [ ] Avlu kapısı açık bırakılırsa rüzgâr onu çarpsın, mumlar titresin.
- [ ] Kod kilidi ve fotoğraf bulmacası ekranları düz kutu gibi duruyor, güzelleşebilir.

## 8. Temizlik

- **Kayıt yedeklerin:** `Logs/SaveBackup_user_1719` (son kaydın, şu an oyunda bu var) ve `Logs/SaveBackup_night` (geceden önceki). İkisine de ihtiyacın kalmayınca silebilirsin.
- `Logs/Shots` ve `Logs/Tour` benim deneme fotoğraflarım, silebilirsin.
- `Logs/Bot` (676 MB) botun fotoğrafları. **Steam için aday kareler burada**; ekran görüntüleri seçilmeden silme.
- `Logs/SaveBackup_1226` ve `Logs/prefs_exe_before_1226.reg`: bugünkü testlerden önceki kaydın ve .exe ayarların. Testlerden sonra ikisi de eski hâlinde, bu yedekleri silebilirsin.
- `.agents/` klasörünü ben oluşturmadım, bu yüzden dokunmadım.
