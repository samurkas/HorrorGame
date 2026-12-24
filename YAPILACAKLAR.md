# Yapılacaklar — ZEMHERİ

Durum: 25 Aralık 2026. Oyun baştan sona oynanabiliyor ve bitirilebiliyor.
Buradaki işler sırayla yazıldı; ilk üçü bitmeden yayına geçme.

Gece neyin değiştiği `Docs/Design/Gece_Raporu.md` içinde. Hikâye `Docs/Lore/Zemheri_Hikaye.md` içinde (**içinde bütün sırlar var**, önce oyunu oyna).

---

## 1. Oyunu baştan sona oyna (en önemlisi)

Otomatik test oyunun **bitirilebildiğini** gösteriyor. Korkutucu mu, sıkıcı mı, ipuçları yetiyor mu, bunu ancak sen oynayınca anlarız.

1. Unity'de `Assets/_Project/Scenes/MainMenu.unity` sahnesini aç, **Play**'e bas.
2. Yeni oyun başlat. Kulaklık tak, odanın ışığını kapat.
3. Oynarken şunları not et: nerede korktun, nerede sıkıldın, nerede ne yapacağını bilemedin.

Şu sahneleri ben yalnızca kısaca ya da parça parça denedim. Oynarken bunlara özellikle bak:

- [ ] **Kuyu (2. bölüm):** Anahtarı çektikten sonra eve dönüş. Biri odun yığınının oradan geliyor mu, avlu kapısı takılıyor mu, içeride sobanın başında çocuk var mı?
- [ ] **Örtülü ayna (3. bölüm):** Arkana hiç dönmezsen, hemen dönersen ve odadan çıkmazsan ne oluyor? Üçünü de dene.
- [ ] **Bodrum (4. bölüm):** Kapağın çarpması, tavandaki adımlar, taşlara dokunmak, çocuğa cevap vermek.
- [ ] **Bodrumda el aynası:** Eldiveni aldıktan sonra aynayı kaldır. Omzunun arkasında çocuk, onun arkasında Karakoncolos görünmeli.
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
2. `Zemheri > Debug > Run Full Playthrough Audit` → Console'da "PASS 117 / FAIL 0" yazmalı. Yaklaşık 1,5 dakika sürer; o sırada Unity'ye dokunma.

## 3. Çalışmayı ana dala al

Her şey `gece-calismasi` dalında, `master` eski hâliyle duruyor. Oyunu beğendiysen proje klasöründe sırayla:

1. `git checkout master`
2. `git merge gece-calismasi`
3. `git push`

## 4. Windows sürümü

Son sahnelerle yeni bir sürüm 25 Aralık 00.52 sularında derlenmeye başladı. Bitip bitmediğini anlamak için `Builds/Windows/Zemheri_Data` klasöründeki `data.unity3d` dosyasının tarihine bak: 25 Aralık ise sürüm yenidir.

Yeni sürüm almak için: `Zemheri > Build Windows (.exe)`. Çıktı `Builds/Windows/Zemheri.exe` olur. Uzun sürebilir; Unity o sırada donmuş gibi görünür, kapatma.

- [ ] Oyunu .exe olarak baştan sona bir kez oyna.
- [ ] Başka bir bilgisayarda da dene. Hedef: orta seviye bilgisayarda 1080p / 60 FPS. Yalnızca senin bilgisayarında denendi.

## 5. Steam

Ayrıntı ve hazır metinler: `Docs/Design/Steam_Sayfasi.md`.

- [ ] Steamworks hesabı ve AppID (100 USD, senin kararın).
- [ ] Mağaza görselleri: 460×215, 616×353, 231×87, 600×900.
- [ ] En az 5 gerçek ekran görüntüsü ve kısa bir oynanış fragmanı.
- [ ] AppID gelince bana söyle: Steamworks.NET paketini, başarımları ve bulut kaydını bağlayayım.
- [ ] Yapay zekâ beyanı: metni hazır. Yeni eklenen 36 ses efekti ve yırtık fotoğraf da ElevenLabs ile üretildi, beyana dâhil.

## 6. Bilinen küçük kusurlar

Hiçbiri oyunun bitirilmesini engellemiyor:

- [ ] Kapıdaki konuşmanın ya da sahte telefonun ortasında çıkarsan, dönünce baştan oynuyor.
- [ ] Kapıların açık ya da kapalı olması kaydedilmiyor.
- [ ] Duvar saati bulmacası 1. bölümde bile çözülebiliyor.
- [ ] 3. kaset, 4. kasetten sonra bulunabiliyor.
- [ ] Yakalanma sahnesi sırasında (yaklaşık 3 saniye) oyunu kapatmak denenmedi.
- [ ] Oyuncunun gövdesi yok. Aynalar bu yüzden Deniz'i hiç göstermiyor.

## 7. İstersen: oyunu daha iyi yapacak fikirler

- [ ] Kod ve performans için ikinci bir göz: Gemini'nin kotası bittiği için son değişiklikleri inceleyemedi. "Neon'a son değişiklikleri incelet" demen yeterli.
- [ ] Bütün yazıların son yazım denetimi (Gemini Carbon).
- [ ] 4. bölümde, telefon hattı kesildikten sonra anneden gelen bir arama.
- [ ] Deniz'e aynada görünecek bir gövde.

## 8. Temizlik

- **Kayıt yedeklerin:** `Logs/SaveBackup_user_1719` (son kaydın, şu an oyunda bu var) ve `Logs/SaveBackup_night` (geceden önceki). İkisine de ihtiyacın kalmayınca silebilirsin.
- `Logs/Shots` ve `Logs/Tour` benim deneme fotoğraflarım, silebilirsin.
- `.agents/` klasörünü ben oluşturmadım, bu yüzden dokunmadım.
