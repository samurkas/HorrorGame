# İlerleme Günlüğü

Yeni bir oturum buradan devam eder. Önce `CLAUDE.md`, `Docs/Lore/Zemheri_Hikaye.md`, sonra bu dosya.

## Aşama 1 — Temel oynanış (gri kutu): TAMAMLANDI

Plan: `Docs/Design/Plan_Asama1.md`

### Yapılanlar
- Cinemachine paketi kuruldu (`com.unity.cinemachine`), TMP Essential Resources içe aktarıldı.
- Girdi: `Assets/_Project/Input/Zemheri_Input.inputactions` (Move, Look, Sprint, Crouch,
  Interact [E], Flashlight [F], Cancel [Esc]; klavye-fare + gamepad).
- Oyuncu (`Scripts/Player/`): `PlayerInputReader`, `FirstPersonController`, `PlayerLook`,
  `PlayerInteractor`, `Flashlight`, `Inventory`.
- Etkileşim (`Scripts/Interaction/`): `IInteractable`, `Door` (kilit + anahtar), `Drawer`
  (çekmece ya da sandık kapağı), `NoteInteractable`, `PickupItem`, `NoteData`/`ItemData` (SO).
- UI (`Scripts/UI/`): `InteractionPromptUI`, `NoteReaderUI`; nişangâh + ipucu + not paneli.
- Sahne: `Assets/_Project/Scenes/House_Blockout.unity` (Build Settings'te tek sahne).
  5 oda + koridor: oturma odası (ocak), mutfak (masa/not, çekmece+anahtar), yatak odası,
  kiler (tarak), dede odası (sandık+yırtık sayfa). Ön kapı kilitli, kiler kapısı anahtarlı.
- Sahne üreticileri (Editor, tekrar çalıştırılabilir; sahneyi sıfırdan kurar):
  menü `Zemheri/Build/House Blockout`, sonra `Zemheri/Build/Player, Props and HUD`.
  Dosyalar: `Assets/_Project/Editor/HouseBlockoutBuilder.cs`, `PlayerAndPropsBuilder.cs`.
  Not: sahneyi elle değiştirdiysen bu menüleri çalıştırma, değişiklikler silinir.

### Doğrulama (MCP ile)
- Console'da hata/uyarı yok. Play modunda: kilitli kapı reddediyor, anahtarla kiler açılıyor,
  çekmece/not/eşya/fener çağrıları beklenen sonucu veriyor, not açılınca hareket kilitleniyor.
- Gerçek klavye/fare hissi (hız, bakış hassasiyeti) henüz insan elinden test edilmedi.

### Bilinen eksikler / notlar
- Ses yok (kapı sesleri vb. Aşama 2-3). Malzemeler düz renk; gerçek doku Aşama 3.
- UI metinleri (ipuçları, not içerikleri) şimdilik asset/sahne içinde İngilizce; Aşama 3'te
  Localization tablosuna taşınacak.
- Çok sayıda gölgeli ışık atlas uyarısı verebilir; Aşama 2'de atmosfer/URP ayarında çözülecek.
- Ekran görüntüleri `Assets/Screenshots/` (git'te yok sayılıyor).

## (Eski plan) Aşama 2 — Korku sistemleri (tamamlandı, aşağıya bak)
1. Scare event sistemi (ScriptableObject: tetikleyici → koşul → olay)
2. Kapıdan gelen sesler (ElevenLabs gerektirir; önce kısa deneme, kredi sınırına dikkat)
3. Soğuk/ocak mekaniği
4. Gece yöneticisi
5. Atmosfer: sis, kar, post-processing, ortam sesleri

---

## Aşama 1 sonrası düzeltmeler (kullanıcı geri bildirimi)
- Kamera göz hizası 1.65 m → **1.55 m**, karakter boyu 1.7 m (daha az "yüksekten bakma").
- **Eller:** `HandsRig` + sahnede kol/el modeli (küp/kapsül). Nefes alma, yürüme sallanması, bakışa
  gecikme ve her zaman hafif **titreme** (`_baseTremble`). Fener sağ elde; ışın elle birlikte titrer.
  `HandsRig.Tremble` (soğuk) ve `FearTremble` (korku olayları) ayrı kanallardır.
- **Ortam:** Poly Haven CC0 PBR dokuları (zemin, sıva duvar, koyu ahşap, mobilya, tavan) + metre
  bazlı UV'li küp mesh'ler (`Assets/_Project/Models/Generated/`), tavan kirişleri, 5 pencere
  (cam + kafes + hafif soğuk ışık), kilim/runner halılar, sedir, bakır kaplar, sobanın bacası,
  yatak/yorgan, tezgâh, bidon/çuval/sandık, gaz lambaları (gerçek ışık kaynağı).
- Sis (exp²), post-processing (vignette, film grain, renk ayarı, bloom, ACES, hafif chromatic).
- İndirme betiği: `Tools/Download-PolyHavenTexture.ps1 -Id <asset>`; `Docs/Credits.md` güncel.

## Aşama 2 — Korku sistemleri: TAMAMLANDI

Plan: `Docs/Design/Plan_Asama2.md`

### Sistemler (kod)
- **Soğuk/ocak:** `Interaction/Stove` (yakıt, odun ekle; ışık+çıtırtı yakıta bağlı),
  `Player/ColdSystem` (sıcaklık, titreme, fener titremesi, 18 sn sıfırda kalırsan **donma sonu**),
  `UI/ColdUI` (buz kenarı + vinyet), `Player/BreathVapor` (nefes buharı).
  Odunlar `PickupItem` ile toplanır (`Inventory` artık yığın sayar).
- **Scare event (veri odaklı):** `Horror/ScareEventData` (SO: tetikleyici NightTime/Zone/Manual,
  ocak koşulu, once, jump-scare bütçesi, `ScareAction` listesi), `ScareDirector` (anchor/ışık grubu/
  kapı id'leriyle çalıştırır), `ScareZone` (bölge tetikleyici). Yeni olay = yeni asset
  (Create > Zemheri > Scare Event) + NightData listesine ekle; kod gerekmez.
- **Kapıdan gelen ses:** `DoorVoiceData` (SO) + `DoorVoiceSystem`. E = kapıyı aç (ölüm sonu "Kapı"),
  **R = cevap ver** (titreme + ek korku olayı), hiçbir şey yapmazsan ses gider.
  Yeni girdi: `Answer` (R / gamepad sağ omuz).
- **Gece yöneticisi:** `Core/NightData` (SO), `NightManager` (gece no PlayerPrefs'te;
  başlık kartı, fırtına eğrisi, ocak/soğuk çarpanı, gece sonu → sonraki gece), `EndingController`
  (ölüm sonları: Kapı, Donma → gece yeniden başlar), `UI/HudMessages` (altyazı, kart, fade).
  Geceler 1, 3, 7, 11, 12 asset olarak var; **yalnızca Gece 1 içerikli**, diğerleri iskelet.
- **Atmosfer:** `Audio/ProceduralAudio` (geçici rüzgâr, çıtırtı, kapı vurma, tırmalama, gıcırtı —
  kodla üretilir), `AmbientAudio` (fırtınaya bağlı rüzgâr), pencere dışı kar parçacıkları.
- Sahne kurucu: `Zemheri/Build/Player, Props and HUD` artık `Phase2Builder`'ı da çalıştırır
  (tek tuşla tüm sahne). Debug: `Zemheri/Debug/Reset Night Progress`.

### Gece 1 akışı (süre 7 dk)
75 sn yatak odasında gıcırtı → 150 sn fener+mutfak ışığı titrer → kilere girince (bölge) tırmalama
→ **240 sn kapıda anne sesi** (3 satır, ElevenLabs TR) → karar → ocak söndüyse 330 sn'de kapıya
5 vuruş → 420 sn'de gece biter. Cevap verirsen: kapı çarpar, mutfak ışığı 8 sn söner, dede odasında gümbürtü.

### Seslendirme
- `Docs/Lore/Diyaloglar.md` (TR+EN). Anne sesi **Voice Design** ile tasarlandı (`Zemheri - Anne`,
  voice_id `6aPWuEzqMuo2yGu0TqKS`; 3 önizlemeden ilki, dinlenmeden seçildi — beğenmezsen söyle).
  `N01_DOOR_MOTHER_01..03` TR üretildi (~54 kredi; plan starter 40k karakter, kullanım çok düşük).
- İngilizce sesler henüz üretilmedi. Kapıdaki ses `AudioLowPassFilter` ile "kapı arkasından" duyulur.

### Doğrulama (MCP ile)
Console temiz. Play'de: gece saati ilerliyor, odun ocağa ekleniyor, fener titreme olayı, kapı sesi
altyazısı, cevap yolu (kapı çarpması + ışık söner), kapıyı açma sonu (kart + yeniden başlama),
donma sonu. Not: MCP ekran görüntüsü alırken Console'a "PlayerLoop called recursively" mesajı
düşebiliyor; oyun kodundan değil, ekran yakalama aracından geliyor.

### Bilinen eksikler
- Sesler (rüzgâr, vurma vb.) geçici sentez; gerçek sesler Aşama 3'te (Sonniss/ElevenLabs SFX).
- Eller basit küp/kapsül; kaliteli el modeli sonra (Blender / asset).
- Gece 3-12 içeriği yok. Defter sayfaları ve bulmacalar Aşama 3.
- Klavye/fare hissi ve korku ritmi (zamanlamalar, ocak yanma süresi, soğuma hızı) **insan testi** bekliyor.
  Ayar noktaları: `Stove._burnSecondsFromFull`, `ColdSystem` hızları, `NightData` asset'leri.

## Sıradaki: Aşama 3 — İçerik
Gerçek ev (daha fazla doku/mobilya/eşya), defter/not sistemi + Localization (TR+EN), diğer geceler
(3: tarak, 7: kuymak, 11: Yusuf, 12: sorgu), bulmacalar/ritüeller, ElevenLabs seslendirme genişletme.

---

## Aşama 3 — İçerik (tamamlandı)

Plan: `Docs/Design/Plan_Asama3.md`

### Yapıldı
- **Yerelleştirme:** Unity Localization 2.0.0. Tüm oyuncuya görünen metinler `Assets/_Project/Localization/Strings.txt`
  (`anahtar | English | Türkçe`) dosyasında. `Zemheri/Build/Localization Tables` bunu "Game" tablosuna aktarır.
  Kodda/veri asset'inde metin `#anahtar` biçiminde yazılır, `Loc.T()` çözer (Türkçe karakterler doğrulandı).
  Varsayılan dil İngilizce; debug menü: `Zemheri/Debug/Language Turkish|English`. Ana menüdeki dil seçimi Aşama 4.
- **Çekirdek sistemler:** `GameFlags` (geceler arası hikâye bayrakları, PlayerPrefs), `NightOnly` (nesne yalnız belli
  gecelerde var), `ItemDeposit` (taraklar/kuymak teslimi), `CookingPot` (kuymak pişirme), `NightData` hedef ipucu +
  zorunlu bayraklar (şafakta eksikse gece yeniden başlar), `NoteInteractable._flagOnRead` (ipucu bayrağı).
- **Yeni mekân:** Ahır (mutfağın güneyi, Door_Barn) + bodrum (ahırdaki rampa; kapak yalnız Gece 11'de açık).
- **Gece 3 — Tarak:** 4 demir tarak (ahır x2, kiler, yatak odası) → mutfaktaki sandığa kilitle; pencerede kısa figür (jump scare).
- **Gece 7 — Kuymak:** elektrik kesilir; kilerde mısır unu/tereyağı/peynir → ocaktaki tencerede pişir → eşiğe bırak;
  kapıda dedenin sesi (ElevenLabs TR); yırtık sayfalar 2-4.
- **Gece 11 — Yusuf:** bodrumda dedenin son sayfası, eski fotoğraf, köy kayıt defteri (3 ipucu bayrağı zorunlu).
- **Gece 12 — Sorgu:** `InterrogationSystem` (W/S + E): Adın ne / Nereden geliyorsun / Nereye gidiyorsun. Doğru cevaplar
  ipucu bayrağı ister (yoksa "..."). Sonlar: Hüsrev (iyi, ilerleme sıfırlanır), Deniz, Yusuf, Tarak.
- **Sesler (ElevenLabs, TR):** Dede ve Karakoncolos `Voice Design` ile tasarlandı (id'ler `Docs/Lore/Diyaloglar.md`).
- Sahne kurulumu: `House Blockout` → `Player, Props and HUD` (Phase 2 + Phase 3 builder'ları zincirde).

- **Asset'lerle gerçek ev:** 25 Poly Haven CC0 modeli (`Tools/Download-PolyHavenModel.ps1`, 1K) `ModelDecorBuilder` ile odalara yerleştirildi; materyaller URP Lit, çarpıştırıcılar kutu. Kullanılmayan indirmeler: `WoodenChair_01` (2,27 m), `wooden_barrels_01` (dağınık koleksiyon) — silinmesi onay bekliyor.

### Doğrulama (MCP, Play)
Gece 3: 4 tarak toplanıp sandığa konunca `combs_locked` bayrağı set; bayrak yokken şafak → gece yeniden başlıyor,
bayrakla → Gece 7. Gece 7: elektrik kesintisi, kuymak zinciri, eşiğe bırakma bayrağı. Rampa: oyuncu bodrum zeminine
iniyor. Gece 12: üç soru doğru cevapla "Hüsrev" kartı. Console temiz. Not: Unity penceresi arka plandayken Play
kareleri yavaş ilerler (`runInBackground` açıldı).

### Henüz yapılmadı (Aşama 3 sonrası/isteğe bağlı)
- EN sesler; gerçek ses efektleri (şimdilik sentez); Gece 7/11/12 ince ayar (insan testi).

---

## Aşama 4 — Yayın hazırlığı

Plan: `Docs/Design/Plan_Asama4.md`

### Yapıldı
- **Ana menü** (`MainMenu.unity`, Build Settings'te 0. sahne): Devam Et (kayıt varsa, "Gece N" ile), Yeni Oyun (kayıt varsa onay ister), Ayarlar, Credits, Çıkış.
- **Duraklatma menüsü:** Esc → Devam / Ayarlar / Ana Menü; zaman ve ses donar. Not, sorgu ve geçiş sahnelerinde açılmaz.
- **Ayarlar:** ses, fare hassasiyeti, dil (EN/TR, canlı değişir). `GameSettings` PlayerPrefs'e yazar.
- **Kayıt:** `SaveSystem` = gece indeksi + hikâye bayrakları; gece bitince otomatik yazılır (zaten NightManager yapıyordu).
- **Credits ekranı** (yerelleştirilmiş, yapay zekâ ve Poly Haven beyanı dahil).
- **SteamService:** `STEAMWORKS_NET` tanımı yokken no-op. Başarım ID'leri: NIGHT_1/3/7/11, ENDING_GOOD/DENIZ/YUSUF/COMB.
- **Yerelleştirme taraması:** kullanılan tüm `#anahtar`'lar tanımlı (147 anahtar, boş TR yok).
- **Windows build:** `Builds/Windows/Zemheri.exe` (~180 MB, git'e girmez) açılıp 25 sn hatasız çalıştı. Ürün adı "Zemheri".
- Steam sayfası taslağı: `Docs/Design/Steam_Sayfasi.md` (yapay zekâ beyanı dahil).

### Sırada (İsmail'in adımları)
1. Steamworks hesabı/AppID (Steam Direct ücreti — para kararı sana ait), Steamworks.NET paketi, `STEAMWORKS_NET` define, başarımların panelde tanımlanması.
2. Steam görselleri, ekran görüntüleri, fragman.
3. Build'i kendi makinende oynayıp FPS ölç (hedef 1080p/60), ince ayar ve hata listesi.
4. İsteğe bağlı: EN sesler, gerçek ses efektleri, ana menü arka planı (şimdi düz renk).

---

## Faz 5 — Dikey dilim (devam ediyor)

Plan: `Docs/Design/Plan_Asama5.md` (onaylı geliştirme önerisi: `.claude/plans/…`).

### Yapıldı
- `FootstepSystem` (zemine göre ahşap/taş/toprak; gerçek klipler Inspector'dan atanabilir, boşsa sentez). Play'de tetikleme doğrulandı.
- `TutorialHints`: Gece 1'de yumuşak ipuçları (hareket, fener, etkileşim, soğuk); bayrak tabanlı, yeni oyunda yeniden çıkar.
- `PlaytestLog`: `persistentDataPath/playtest_log.csv` (gece başı/sonu/başarısız/son).
- `Phase5Builder` (`Zemheri/Build/Phase 5 Polish`, ana sahne kurulumuna zincirli).
- İndirilenler (henüz sahnede değil): `snow_02` (doku), `fir_tree_01`, `pine_tree_01`, `dead_tree_trunk`, `fir_sapling_medium` (Poly Haven CC0).

### Sırada
1. Dış dünya: kar zemin (bodrum deliğini kapatmayacak şekilde 4 parça), ağaç halkası (yüksekliğe göre ölçek, iğne kartları için alfa-kesme materyali), uzak köy ışıkları.
2. Işık bake + light probe; gerçek zamanlı ışık sayısını düşürme.
3. Eller ve Karakoncolos görünümü (Blender MCP).
4. Gerçek ses efektleri (Sonniss — İsmail indirir; ElevenLabs SFX — kredi onayıyla).
5. Debug/hile menüsü.
Not: oyun builder'ları yalnızca `House_Blockout` sahnesi açıkken çalıştırılmalı (ana menü sahnesindeyken çalıştırılırsa menü sahnesine nesne ekler; kaydetme).

---

## Faz 5 (devam) — Gizem katmanı, bebek ağlaması, yaratık, dış dünya

- Blender'da çizilen modeller: Karakoncolos, eller (`Assets/_Project/Models/`). Yeni korku eylemleri: `AppearBehind` (Gece 7), `Touch` (Gece 11).
- Bebek ağlaması (procedural, geçici): Gece 3/7/11.
- Dış dünya: kar zemini, 90 ladin silueti, uzak köy ışıkları; oyuncu küçültüldü, titreme azaltıldı, eller yün eldiven.
- Dava Defteri (J): 3 ana soru + 12 Köy Kartı; ipuçları `GameFlags`'ten gelir.
- Yeni belgeler (14), kaset teyibi + 3 kaset (ElevenLabs sesli), sandık şifresi (1985), duvar saati (0300), 4 parçalı fotoğraf.
- Çözüm yolu: sandık → Zarf (Gece 1) + Doktor raporu + Odun defteri'nden "1985"; saat → Odun defteri kenarındaki "üç". Hepsi evde tablolarda.
- Sırada: gerçek bebek ağlaması (SFX), 12 kart daha, kafa karıştırıcı sahte izlerin içeriği, oynanış testi/denge.

- Ev iç hacmi 1,25x büyütüldü (`HouseScaler`); builder koordinatları değişmedi.
- Avlu eklendi: batı uçta `Door_Yard`, odun yığını, kuyu, sundurma ışığı, görünmez çit; dışarıda ocak etkisiz, `ColdSystem` dış soğuk (`IndoorVolume`).
- Avlu görevi: odun yığınından 5 kütük (evde sadece 2), kuyu başı notu; `HealthBarUI` + `ColdSystem` canı (dışarıda azalır, içeride yenilenir).
- Varlık izleri (ilk adım): avluda kardaki ayak izleri; Gece 3 kapıya son adımlar, Gece 7 ormandan tam iz, Gece 11 kuyuya uzanan iz (`Trail_*`, `NightOnly`).
- Animasyon/his cilası: kapılar yumuşak (SmoothDamp) açılıp kapanır, eşyalar ele doğru uçar, etkileşimde el öne uzanır (`HandsRig.ShowFor`), kamera yürürken hafif sallanır (`FirstPersonController.UpdateBob`). Kar levhaları ev tabanına oturtuldu, ön kapı önüne zemin eklendi.

## Aşama 6 — Gerilim yönetmeni + Telefon (2026-12-13)

Plan: `Docs/Design/Plan_Gerilim_Telefon.md`. Derleme hatasız, Unity MCP ile Play modunda denendi (ring → açma → çekim kaybıyla kopma → geri arama, havuz olayı).

- **Oyun hissi cilası:** koşarken FOV (+5°), çekmece/sandık gıcırtı + kapanış sesi, ocakta odun sesi/parlama ve ölürken kızıl ışık, fener yumuşak açılış.
- **`TensionDirector`:** gerilim 0..1 (soğuk, ocak, dışarısı, karanlık, fırtına, kapı sesi, can, korku olayı kalıntısı); Build/Peak/Relax döngüsü; her gecenin `AmbientPool` olayları gerilim penceresine göre seçilir; kalp atışı + hafif el titremesi. Hikâye olayları değişmez.
- **Telefon (`T` / D-pad yukarı):** `PhoneSystem`, `PhoneCallData`, `PhoneSignalZone`, `PhoneUI`. Çekim en çok ön kapının yanında (kapı sesi sırasında anneyi arama = "kapıdaki annen değil" ipucu). Aramalar: G1 anne, G3 muhtar, G7 sahte anne (çekimsiz bile ses gelir), G11 bilinmeyen numara, G12 telefon ölü.
- **Aramalar için ses yok:** altyazı + üretilmiş çalma/parazit; ElevenLabs üretimi kredi onayı bekliyor (ID listesi `Diyaloglar.md`).
- **Ayar noktaları:** `TensionDirector` (`_baseInterval`, `_relaxSeconds`), gece asset'inde `TensionPace` / `PhoneSignal`, havuz olayı asset'lerinde `PoolWeight/MinTension/MaxTension/Cooldown`.
- **Yapılmadı:** telefon el animasyonu, gerçek zil/parazit sesi, çekim noktaları için yardımcı ipucu (gerekirse oyun testinden sonra).

### Aşama 6 düzeltmeleri (2026-12-13, oyun testi geri bildirimi)
- **Dışarıda beyaz sis:** buzlanma katmanı (`ColdUI`) soğukta ekranı örtüyordu; en fazla %12 şeffaflık, merkez daha açık.
- **Can dolmuyordu:** ocak yanıkken içeride can her zaman yenilenir (üşüyorsan yavaş, ısınınca hızlı); içeride can kaybı yalnızca ocak sönükken.
- **`OutdoorStalker`:** oyuncu dışarı çıkıp ~4 sn sonra yaratık uzakta (≈26 m) belirir, eve doğru yürür (bakılırken yavaşlar), 9 m kala kaybolur; içeri girince de kaybolur. İlk görüşte altyazı, gerilime +fright. İlk çıkışta her seferinde, sonra %60 olasılık.
- **Telefon:** elde görünür (`PhoneView`, yukarı kayar, ekran ışığı), eski tip zil sesi, Gece 1'de doğma noktasında çekim yok (yalnız kapının dibinde).

## Aşama 6 — Sabit telefon, telefon sesleri, bebek sesi
- Telefon artık elde değil: koridorda (ön oda ile mutfak arasında, kuzey duvarı dibinde) sabit bir **ahize telefon** (`Landline`). Çalarken sesi evin o noktasından gelir (3D, doğrusal azalma: yaklaştıkça yükselir). **E** ile açılır/kapanır. Kapıdaki ses çağırırken telefona E → gerçek anneyi arama.
- Çekim bölgeleri, telefon ekranı ve T tuşu kaldırıldı (`PhoneUI`, `PhoneView`, `PhoneSignalZone` silindi).
- Tüm telefon repliklerinin sesi ElevenLabs ile üretildi (11 replik; Muhtar için yeni ses). Deniz repliklerinin sesi yok (altyazı).
- Bebek ağlaması: ev içi ses kaynaklarının `maxDistance` değeri 14 m idi, uzak odalardaki sesler (kiler/kömürlük/kiler odası) başlangıç noktasından neredeyse duyulmuyordu → 32 m. Havuz olayı (`AMB_BABY_CRY`) artık gerçek `baby_cry.mp3` kullanıyor, Gece 1'e de eklendi, ayrıca Gece 1'de 100. saniyede tek seferlik `N01_BABY` var.

## Aşama 6 — Canavar, kan ve gizem dekoru
- Canavar: OpenGameArt "3D Horror Game Monster" (CC0) — etli, kanlı, çıplak yaratık, Idle ve Run animasyonlu. `MonsterBuilder` (menü: Zemheri/Build/Monster Figures) dokuları (2K, sıkıştırılmış), malzemeyi ve animatör denetleyicilerini hazırlar; pencere, kapı, arkamda ve dışarıdaki yaratık figürlerinin hepsi artık bu model. Dışarıdaki yaratık koşu animasyonunu yavaş çalıyor değil, Idle/Run denetleyicisiyle gelir (ince ayar gerekirse `Monster_Run.controller`).
- Dekor: `GoreDecorBuilder` (menü: Zemheri/Build/Gore and Mystery Decor) 26 dekal yerleştirir: ön kapıdan içeri sürüklenme izi, tırnak çizikleri, koridorda kanlı eller, mutfak/kiler/dede odasında kan gölleri ve sıçramaları, dede odasında ritüel dairesi, yatak odasında "uzun olan"ın çocuk çizimi, yırtık defter sayfaları, kapının dışında kanlı ayak izleri. Dokular kodla üretilir (`Assets/_Project/Textures/Decals/`).
- Hata düzeltmesi: Phase 6 her çalıştırıldığında pasif `Figure_Stalker` bulunamadığı için kopya bırakıyordu; artık hepsi temizleniyor.

## Denetim düzeltmeleri (2026-12-14)
- **Build ayarları:** MainMenu (0) + House_Blockout (1). `AudioFixBuilder` (menü: Zemheri/Build/Audio Fixes) tekrar çalıştırılabilir.
- **Sesler (ElevenLabs SFX):** kapı açma/kapama/kilitli, ev gıcırtısı (havuz olayları), fırtına rüzgârı döngüsü, soba çıtırtısı. `Door` artık kendi 3D ses kaynağını oluşturuyor.
- **Ocak:** odun yokken "Ocağa odun lazım" mesajı, `FuelChanged` yalnız anlamlı değişimde tetiklenir, gece kartı sırasında yanmaz; `TutorialHints` odun ve kapı uyarısı (R/E) gösterir.
- **Telefon:** kaçırılan arama 35 sn sonra iki kez daha çalar (yalnız son kaçırmada `missed_*` bayrağı); gerçek bir aramayı bitirmek ısı ve can verir (`ColdSystem.Comfort`); meşgulken gelen zil kuyruğa girer.
- **Altyazı kuyruğu:** ipuçları sırayla gösterilir; konuşma satırları ve geri bildirimler hemen geçer (`ShowSubtitle(..., urgent)`).
- **Yeniden deneme:** gece başında bayraklar kaydedilir, ölüm/başarısızlıkta geri yüklenir (`GameFlags.SnapshotNightStart/RestoreNightStart`).
- **Dıştaki yaratık:** doğma yeri engellerden temiz seçilir, yürürken engelden kayar.
- **Görsel:** kan dekalleri daha görünür/mat, tırnak izleri kalın, eller koyu yün eldiven, duvar/tavan için büyük "detail" haritası (tekrarı kırar), kar kaplı beşik çatı (`RoofBuilder`), gölge atlası 4096.
- **Süreç:** `SceneHealthCheck` (Zemheri/Tools/Scene Health Check) kopya sistemleri, eksik scriptleri ve sessiz kapıları arar.
- **Yapılmayanlar:** Audio Mixer/oda yankısı, İngilizce seslendirme (kredi onayı gerekir), baked ışık, yeni geceler/içerik.

## Denetim düzeltmeleri 2 (2026-12-14)
- **Süre ×5:** ocak 1200 sn'de tükenir (önce 240), soğuma hızları 1/5 (`_coolRate` 0.002, `_stoveOutCoolRate` 0.0044). Hiçbir şey yapmayan oyuncu ~17-19 dk'da donar. Gece 1 (7 dk) artık ocak odunu gerektirmez; gerilim sonraki gecelerin `StoveBurnMultiplier`/`ColdMultiplier` değerleriyle ayarlanır.
- **Adım sesleri:** ahşap (5) ve kar (3) ElevenLabs SFX, zemin gıcırtısı %7 olasılıkla (`FootstepSystem`). Taş yüzey hâlâ sentetik.
- **Audio Mixer:** `Resources/ZemheriMixer.mixer` (Sfx / Voice / Ambience; Voice'ta "Lowpass Simple" 7500 Hz). `AudioRouting.Route` kaynakları koddan yönlendirir. Menü: Zemheri/Build/Audio Mixer.
- **Oda yankısı:** 6 `AudioReverbZone` (oturma, mutfak, koridor, yatak, kiler, dede odası). Menü: Zemheri/Build/Room Reverb Zones.
- **Işık:** `LightingBuilder` (Zemheri/Build/Baked Lighting + Light Probes): dış mekân kabuğu lightmap'e, PorchLight ve Barn_Lamp baked, 48 light probe. İç mekân kabuğu probe + gerçek zamanlı ışık kullanır: baked ortam ışığı kapalı evi simsiyah yapıyordu. Pencere ışıkları, ocak, lambalar ve fener gerçek zamanlı kaldı (titreşiyor/kodla sürülüyor).
- **Altyazı:** tüm seslendirilmiş satırların EN/TR altyazısı var (telefon, kapı sesi, kaset, sorgu metni ekranda).

## Tam inceleme ve hata düzeltmeleri (2026-12-19)
- Ayrıntılı rapor: `Docs/Design/Inceleme_Raporu.md` (14 düzeltme commit'i, kalan riskler, elle test listesi).
- Öne çıkanlar: Alt-Tab'da duraklatma, gamepad düzeni (Start = duraklat, LB = envanter) ve cihaza göre ipucu metinleri, bozuk kayıttan `.bak` ile kurtarma, kan öksürüğünün parlaklığı bozmaması, NIGHT_* başarımları, lisans bildirimleri, ön kapı ses uyarısı, Scene Health Check'e kayıt bayrağı çakışma kontrolü.
- Yayından önce: Company Name (`DefaultCompany`) ve Android paket adı değiştirilmeli; Steamworks.NET + AppID bekliyor.
- Bu tur: dokunmatik "Eşyalar" ve "Tekrar dinle" düğmeleri, envanter ipucu, ana menü parlaklığı, etkileşim önbelleği, tek örnek zorlaması ve Android paket kimliği. Ayrıntı: `Docs/Design/Inceleme_Raporu.md` (bölüm 3: senin tarafında kalanlar).

## Erişilebilirlik ve ilk açılış (2026-12-20)
- **Ayarlar (yeni):** "Titremeyi azalt" (el feneri ve gaz lambası titremesi yumuşar, ani kararma yok), çömelme/koşma için **bas-tut ya da aç-kapa**, altyazı boyutu (normal / büyük / çok büyük) ve gamepad titreşimi. Hepsi `GameSettings` içinde, TR+EN yerelleştirilmiş.
- **Titreşim:** `HapticsService` — kalp atışı, kapı vuruşları ve jump scare'de gamepad motorları; yalnız gamepad aktifken, oyun duraklayınca kesilir. Ayarlardan kapatılabilir.
- **İlk açılış ekranı:** `FirstRunNotice` — "Başlamadan Önce": içerik uyarısı (titreyen ışık, ani ses, kan), dil, titremeyi azaltma ve parlaklık. Yalnız kaydı olmayan oyuncuya bir kez görünür. İlk dil artık sistem diline uyar (Türkçe Windows → Türkçe).
- **Testler:** `Zemheri/Debug/Self Test Toggle Input` (12 kontrol, hepsi geçti), tam oynanış denetimi 0 hata, yerelleştirme anahtarları TR+EN çözülüyor. Denetim ilk açılış ekranını kendi park edip geri yükler.
- **Bilerek yapılmayanlar:** tuş yeniden atama (ipucu/glif metinleri sabit yazılı olduğu için büyük iş), `com.unity.ai.inference` paketini kaldırmak (editör araçlarını bozabilir).

## Oyun testi geri bildirimi 1 (2026-12-20)
- **Kan öksürüğü:** Yalnız el: el ağza gider, öksürük, avuçta kan; birkaç saniye sonra el iner, kan yarım dakikada kurur. Ekran kaplaması, kamera sarsıntısı, yavaşlama, yerdeki kan ve yazı kaldırıldı. En az 90 sn arayla.
- **Ayak sesleri:** %40 daha sessiz. Bodrum ve ahırda yapay taş tıkırtısı yerine gerçek adım sesi, alçak geçiren filtre ve daha kalın perdeyle (toprak/taş üstünde boğuk). Bodrum yankısı "Cave" yerine kısa, sönümlü oda.
- **Daha az ses, ara ara sessizlik:** Ortam olayları ve "arkanda biri" geçişleri seyrekleşti; %45 ihtimalle 25–45 sn'lik **sessizlik** penceresi (rüzgâr ve uğultu kısılır). Kalp atışı ve ekran bozulması artık yalnız gerçek korku anında; 3. bölümden sonra sürekli çalmıyor.
- **Bölüm geçişleri:** Her bölüm başında üstte bölüm bandı, hedef değişince "Yeni hedef" bandı; sol üstteki hedef kutusu büyüdü ve bölüm adını gösteriyor.
- **Sıra kırılması:** Duvar saati (3. bölüm) 1. bölümden çözülüp oyunu 3. bölüme atlatıyordu; artık 3. bölümden önce kilitli. Diğer kilitler zaten anahtar zinciriyle sıralı.
- **Dava defteri yerinde:** Koridorda telefonun sağındaki sehpada (`Zemheri/Build/Case Journal Station`). `J` artık defterin yerini hatırlatır; yeni iz yazılınca defterin ışığı nabız atar.
- **Cep çarkı:** Tab / I / LB ile açılan halka: taşınan her eşya, adedi ve açıklaması. Fare, ok tuşları, çubuk veya dokunmayla seçilir; oyun durmaz, yalnız oyuncu yerinde kalır. Alt şerit sadece yeni eşya alınca görünür.
- **Penceredeki mezar kazıcı:** Oturma odasının güney penceresi artık gerçek bir açıklık (duvar `Wall_X0_0` dört parçaya bölündü, cam berrak `Window_Glass_Clear`, occlusion yeniden pişirildi). Dışarıda ~16 m ötede fenerin ışığında kazan bir siluet; ~6 sn bakınca durup eve döner, bakış çekilince yok olur. `Zemheri/Build/Window Grave Digger`.
- **Testler:** Tam oynanış denetimi 0 hata, sahne sağlık kontrolü 0 sorun; bölüm bandı, saat kilidi, defter istasyonu, cep çarkı ve mezar kazıcı (kaz → dur/dön → kaybol) Play modda doğrulandı.

## Oyun testi geri bildirimi 2 (2026-12-20)
- **Mezar kazıcı gerçek model:** Quaternius CC0 köylü (deri kaplama palto/pantolon kabuğu, kalpak, kazma) + UAL animasyonları; kazma vuruşunda öne eğilir, bakılınca önce başı döner. `Zemheri/Build/Window Grave Digger`.
- **Karakoncolos daha korkunç:** Keçeleşmiş kıl kabukları (5 katman), uzun tırnaklar, fenerde kızıl parlayan gözler, bozuk film gibi takılan hareket, baş seğirmesi, sarkan çene (`MonsterPresence`). `Zemheri/Build/Monster Figures (flesh creature)`.
- **Kapıda ölüm:** Sese kapıyı açınca kart hemen gelmiyor: kapı içeri savrulur, tipi dolar, O eşikte durur, atılır, Deniz yere yığılır, O üstüne eğilir, kararma, sonra "Kapı" kartı (`DoorDeathSequence`, `Zemheri/Build/Door Death Sequence`). "Hareketi azalt" ayarında sarsıntı yumuşar.
- **Dedenin televizyonu:** Oturma odası doğu duvarı; fişi çekik olduğu hâlde kendiliğinden açılır ve 14 Ocak 1985 gecesini bölüm bölüm gösterir (haritanın çok altındaki gizli sette, 14 fps elle çizilen kamera + `Zemheri/CRTScreen` tüp shader'ı). `HauntedTelevision`, `TVFeedDirector`, `Zemheri/Build/Living Room Television`. `RoomLightBudget` TV ışıklarına dokunmuyor.
- **Aynadaki göz:** Çatlak aynaya ~5 sn bakınca annenin gözü açılır (prosedürel `Zemheri/MirrorEye` shader'ı, `MirrorEye`, `Zemheri/Build/Mirror Eye`).
- **Testler:** Tam oynanış denetimi 0 hata / 0 çalışma zamanı hatası, sahne sağlık kontrolü 0 sorun; kapı ölümü, TV bölümleri (2, 3, 4) ve ayna gözü Play modda doğrulandı.
