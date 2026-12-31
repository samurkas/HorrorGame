# Unity'de deneme listesi (`gelistirme` dalı, 31 Aralık 2026)

Bu daldaki kod derleme denetiminden geçti, kurallar ve müzik Unity'nin dışında denendi. **Oyun bu hâliyle Unity'de hiç açılmadı.** Sırayla git, bir adım beklediğin gibi çıkmazsa orada dur ve ne gördüğünü yaz.

## A. Dalı al (Unity kapalıyken, proje klasöründe terminal)

1. `git status`
   - **Beklenen:** `nothing to commit, working tree clean`.
   - Kırmızı dosya listesi çıkarsa dur, hiçbir şeyi silme, listeyi gönder.
2. `git fetch origin`
   - **Beklenen:** hata yok. Hiçbir şey yazmaması da normal.
3. `git switch gelistirme`
   - **Beklenen:** `Switched to` ile başlayan bir satır.
4. `kapi_sesleri.zip` dosyasını proje klasörüne çıkar (`Assets` klasörünün yanına).
   - **Beklenen:** `Assets/_Project/Audio/Voice/tr` içinde `N03_DOOR_MUHTAR_01.mp3` görünür.

## B. İlk açılış

5. Unity'yi aç, içe aktarmanın bitmesini bekle.
   - **Beklenen:** Console'da kırmızı hata yok. Kırmızı satır varsa ilkini gönder.
6. `Zemheri > Debug > Self Test Rules`
   - **Beklenen:** `[RulesSelfTest] PASS`.
7. `Zemheri > Build > Game Icon`
   - **Beklenen:** `[Icon] The game's icon is ...`. Kendi simgeni istersen `Assets/_Project/Textures/Icon/Zemheri_Icon.png` dosyasını 512 × 512 bir resimle değiştir.
8. `House_Blockout` sahnesi açıkken `Zemheri > Tools > Scene Health Check`
   - **Beklenen:** `OK (0 problems)`.
9. `Zemheri > Tools > Release Check`
   - **Beklenen:** üç açık madde: şirket adı, sürüm numarası, Steam. Başka madde çıkarsa yaz.

## C. Menü ve ayarlar (`MainMenu` sahnesi, Play)

10. **Müzik:** Menüde bir iki saniye sonra yavaşça başlıyor mu? Rüzgârı bastırıyor mu? Yeni oyuna basınca sönüyor mu?
11. **Müzik Sesi:** Ayarlar'da 0 yapınca kesiliyor mu?
12. **Tuşlar:** Ayarlar'ın altında "Tuş: kullan" satırına tıkla, G'ye bas. Satır G yazmalı. Oyunda "[G] Aç" gibi görünmeli ve G çalışmalı.
13. **Aynı tuş:** "Tuş: el feneri" için de G'yi seç. İki tuş yer değiştirmeli.
14. **Vazgeçme:** Bir satır tuş beklerken Esc'ye bas. Yalnızca bekleme bitmeli, Ayarlar açık kalmalı.
15. **Varsayılan tuşlar:** En alttaki satır hepsini eski hâline döndürmeli.
16. **Kontrol İpuçları:** Kapatıp yeni oyun başlat. "Yürü: W A S D" gibi yazılar çıkmamalı.
17. **Kalite:** Düşük ile Orta arasında artık fark var mı? Düşük daha bulanık ve daha hızlı olmalı, ama karanlıkta yolunu görebilmelisin.

## D. Deneme oyuncusu (bot)

18. Proje klasöründeki `Logs/Bot/queue.txt` dosyasına (yoksa oluştur) şu satırları yaz:

    ```
    Tools/PlayBot/door_visits.txt
    Tools/PlayBot/door_visits_act4.txt
    Tools/PlayBot/last_act.txt
    Tools/PlayBot/act2.txt
    Tools/PlayBot/act4.txt
    Tools/PlayBot/hunt.txt
    Tools/PlayBot/firstrun.txt
    Tools/PlayBot/menus.txt
    ```

    Sonra her biri için bir kez `Zemheri > Debug > Play Bot`. Sıradaki planı kendisi alır.
    - **Beklenen:** her birinin sonunda 0 hata. Bot oynarken klavyeye ve fareye dokunma.
    - Bot varsayılan tuşlarla oynar; önce Ayarlar'dan varsayılan tuşlara dön.

## E. Kendin oyna (en önemlisi)

19. Yeni oyun başlat, baştan sona bir kez bitir. Not al: nerede korktun, nerede sıkıldın, nerede takıldın.
    - Kapıya gelenlerin sesi anlaşılıyor mu, kısık olanlar duyuluyor mu?
    - Odun yetiyor mu?
    - Yakalanınca haksızlık gibi geliyor mu?
    - Son yazısının altındaki müzik sahneye yakışıyor mu?
20. Bir sonu gördükten sonra menüde "Son Bölüme Dön" çıkıyor mu, doğru yerden başlıyor mu?

## F. Kaydet ve sürüm al

21. `git status` ile yeni dosyalara bak: 24 ses, onların `.meta` dosyaları, simge ve Unity'nin değiştirdiği ayarlar olmalı.
22. Hepsi buysa gönder: `git add -A`, sonra `git commit -m "Door voices and icon"`, sonra `git push`.
    - Büyük dosyalar senin bilgisayarından yüklenir.
23. `Zemheri > Build Windows (.exe)`, sonra .exe'yi baştan sona bir kez oyna. Mümkünse başka bir bilgisayarda da aç.
24. Beğendiysen ana dala al: `git switch master`, sonra `git merge gelistirme`, sonra `git push`.
