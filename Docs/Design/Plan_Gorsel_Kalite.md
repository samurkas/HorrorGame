# ZEMHERİ — Görsel Kalite, Atmosfer, UI ve Altyazı Geliştirme Planı

> **Proje:** ZEMHERİ (Unity `6000.7` LTS, URP) — Doğu Anadolu köy evi, kış, Karakoncolos psikolojik korku oyunu  
> **İncelenen Sahne & Kaynaklar:** `Assets/_Project/Scenes/House_Blockout.unity`, `Assets/_Project/Scenes/MainMenu.unity`, `Assets/Settings/PC_RPAsset.asset`, `Assets/Settings/Mobile_RPAsset.asset`, `Assets/Settings/PC_Renderer.asset`, `Assets/Settings/Mobile_Renderer.asset`, `Assets/_Project/Settings/Zemheri_PostFX.asset`, `Assets/_Project/Settings/ZemheriLighting.lighting` ve ilgili C# / Editor script'leri  
> **Hedef:** Orta seviye PC'de **1080p / 60 FPS** performans hedefini ve ilerideki **Android** taşınabilirliğini bozmadan görsel gerçekçiliği, ışık/atmosfer kontrastını, Doğu Anadolu köy evi otantikliğini, tipografi kalitesini ve altyazı deneyimini yayın seviyesine çıkarmak.  
> **Durum:** Faz 0, 1, 2, 3 ve 4 sırayla uygulandı ve Play testleriyle doğrulandı (harici indirme gerektiren CC0/SIL OFL asset'ler ve Blender modelleri `Docs/Design/Indirme_Listesi.md` dosyasına aktarıldı).

---

## Yönetici Özeti ve Kritik Bulgular

Unity sahnesi, materyaller, ışıklandırma, URP profilleri, UI ve script'ler üzerinde yapılan doğrulamada en yüksek görsel sıçramayı sağlayacak kritik bulgular şunlardır:

1. **Diskte hazır duran 44 PBR Roughness haritası hiç kullanılmıyor:** `Assets/ThirdParty/PolyHaven/` altında `46` diffuse, `45` normal ve **`44` roughness** haritası mevcut; ancak sahnedeki 80 materyalin tamamında `MetallicGlossMap = NONE` ve `OcclusionMap = NONE`. Tüm Poly Haven modelleri düz sabit `Smoothness = 0.30` ile çiziliyor.
2. **Sıfır Reflection Probe + Boş Skybox:** Sahnede `0` adet `ReflectionProbe` var; `Environment Reflections = Skybox`, ancak `Skybox = null` ve `Custom Cubemap = null`. Bakır kaplar, pirinç gaz lambaları ve pencere camları simsiyah yansıyor.
3. **Ortam ışığı korku atmosferini yıkıyor:** `Ambient Mode = Flat`, renk `#3B4561` (`[0.23, 0.27, 0.38]`, `Intensity = 1.0`). Bu yüksek düz mavi ortam ışığı, siyah seviyelerini ve soğuk/sıcak kontrastını düzleştiriyor.
4. **İç mekân duvarları lightmap almıyor ve bodrumda hiç Light Probe yok:** `LightingBuilder.cs` iç mekân (`Blockout`) için `ReceiveGI.LightProbes` atamış; 48 probun dağılımı `main=40, barn=2, cellar=0, yard=6`. Bodrum tamamen probesuz.
5. **Evin içine kar yağıyor (`SnowFX` ölçek hatası):** `HouseRoot` `1.25×` ölçekli olduğu hâlde `SnowFX` kök nesnesi `(1, 1, 1)` ölçekle sahne kökünde duruyor. `Snow_3 (2.5, 1.5, 11.8)` ve `Snow_4 (10.25, 1.5, 11.8)` kuzey duvarının (`z = 13.75`) **içinde** (Yatak Odası ve Dede'nin Odası), `Snow_2 (9.0, 1.5, -0.8)` ise **Ahır'ın içinde** kar üretiyor.
6. **4 Poly Haven materyalinde yanlış doku ataması + 34 dokusuz düz renk materyal:** `Lantern_01_glass` pirinç dokusunu (`Metallic=0.70`), `mantel_clock_01_glass` ahşap dokusunu, `vintage_oil_lamp` gövdesi cam normal map'ini, `wooden_broom` sapı süpürge kılı dokusunu kullanıyor. Ayrıca `Ocak_Stove`, `Kilim/Runner`, `Sedir`, `Landline`, `CopperPot`, `WallClock`, `Well_Base`, `Pickup_Wood` gibi ana odak nesneleri hâlâ dokusuz `Box_*` veya `Cylinder` primitive.
7. **Post-processing & AA ince ayar eksikleri:** `PC_RPAsset`'te `Color Grading Mode = LowDynamicRange` (HDR + ACES tonemapping ile uyumsuz), `Main Camera`'da `Dithering = False` (karanlık sis ve ışık geçişlerinde renk şeritlenmesi / banding riski), `URP DecalProjector` sayısı `0` (tüm 26 dekal + 21 kar izi `Quad` primitive).
8. **Tipografi ve Türkçe font riski:** HUD'daki 33 ve MainMenu'daki 17 `TMP_Text` bileşeninin tamamı varsayılan `LiberationSans SDF` (512×512) kullanıyor; `Ğ` ve `Ş` statik atlasta doğrudan yok, `TMP_Settings.fallbackFontAssets` sayısı `0`. Altyazı ve etkileşim metinlerinin arka plan bandı veya gölgesi/konturu (`outlineWidth = 0`) bulunmuyor.
9. **Altyazı kuralı ve mevcut kod açığı:** `LocalizedAudio.RequiresSubtitlesForTranslation` tanımlanmış ancak hiçbir script tarafından çağrılmıyor. Ayrıca `PhoneCallData` içinde Deniz'in **seslendirilmeyen** (`Clip = null, FromPlayer = true`) 3 repliği bulunuyor; seslendirilen Türkçe repliklerin altyazısı kapatılırken bu sessiz repliklerin ve sistem ipuçlarının kaybolmaması için net bir ayrım şart.

---

## Efor ve Öncelik Ölçeği

- **Öncelik:**
  - **P0 (Kritik):** Görsel/oynanış hatası gideren veya atmosferde/UX'te doğrudan büyük sıçrama yapan işler.
  - **P1 (Yüksek):** Yayın kalitesini belirleyen, göze ilk çarpan iyileştirmeler.
  - **P2 (İsteğe Bağlı / Cilalama):** İkincil detaylar, uzun vadeli zenginleştirmeler.
- **Efor:**
  - **S (Küçük):** 0.5 – 2 saat
  - **M (Orta):** 2 – 6 saat
  - **L (Büyük):** 1 – 2 gün

---

## 1. Işıklandırma

### 1.1. Mevcut Işık Envanteri (Sahne Doğrulaması)

`House_Blockout.unity` içinde **14 aktif sahne ışığı** (+ 3 adet Editor-only `HideAndDontSave` `SceneLight` Directional) tespit edildi:

| Sahne Yolu | Tür | Mod | Renk | Şiddet | Menzil | Gölge | Ek Bileşen |
|---|---|---|---|---|---|---|---|
| `Player/.../Flashlight` | Spot (`60°/28°`) | Realtime | `#FFEDCC` | `12.0` | `14.0` | Soft | `Flashlight` (cookie yok) |
| `Player/.../HandFill` | Point | Realtime | `#FFCC99` | `0.18` | `1.30` | None | — |
| `HouseRoot/Props/Ocak_Stove/Ocak_Light` | Point | Realtime | `#FF8C33` | `2.50` (`Stove` max `2.8`) | `10.0` (`8.5`) | Soft | `Stove` (Perlin flicker) |
| `HouseRoot/Props/Kitchen_Light` | Point | Realtime | `#FFB259` | `2.50` | `7.50` | None | `ScareDirector` LightGroup |
| `HouseRoot/Props/Decor/GasLamp_Light` | Point | Realtime | `#FF9E4C` | `1.00` | `6.25` | None | Flicker yok |
| `HouseRoot/Props/Decor/OilLamp_Light_B` | Point | Realtime | `#FF9947` | `0.90` | `5.63` | None | Flicker yok |
| `HouseRoot/Night11Props/CellarLamp` | Point | Realtime | `#FF994C` | `1.30` | `8.13` | None | `NightOnly` (flicker yok) |
| `HouseRoot/Props/Decor/Window/WindowGlow` (×5) | Point | Realtime | `#5980E6` | `0.70` | `4.38` | None | 5 ayrı realtime nokta ışık |
| `HouseRoot/Annex/Barn_Lamp` | Point | **Baked** | `#FF9E4C` | `0.90` | `7.50` | None | — |
| `HouseRoot/Exterior/PorchLight` | Point | **Baked** | `#FF9E4C` | `1.40` | `8.75` | None | — |

---

### 1.2. Ortam Işığı, Gece Gökyüzü (Skybox/HDRI) ve Soğuk/Sıcak Kontrastı

- **Mevcut durum (kanıtla):**
  - `RenderSettings.skybox = null`, `Main Camera clearFlags = SolidColor (#000000)`.
  - `Ambient Mode = Flat`, `Ambient Light = #3B4561` (`[0.23, 0.27, 0.38]`, `Intensity = 1.0`). Evin karanlık köşeleri bile parlak düz mavi-gri görünüyor; ocak ateşi etrafındaki sıcak turuncu (`#FF8C33`) kontrastı zayıflıyor.
  - Sahnede aktif bir gece/ay yönlü ışığı (`Directional Light`) yok; dışarıdaki kar ve ağaçlar yalnızca yüksek flat ambient ve `PorchLight` ile aydınlanıyor.
- **Ne yapılacak:**
  - `Ambient Mode`'u **`Trilight`**'a (veya gece HDRI Skybox'a) çevirip iç mekân taban karanlığını derinleştir:
    - Sky: `#121B2E` (soğuk lacivert gece), Equator: `#0D1320`, Ground: `#06070A`, `Intensity = 0.65–0.80`.
  - Poly Haven'dan CC0 gece kış gökyüzü HDRI (ör. `kloppenheim_02_puresky` / `dikhololo_night` / `moonless_golf` — 2K EXR) indirip `Skybox/Panoramic` materyali oluştur (`Exposure = 0.25–0.35`, soğuk mavi tint `#7C98C8`) ve `Main Camera` `clearFlags = Skybox` yap.
  - Avlu/dış mekân için çok hafif, soğuk ay ışığı `Directional Light` (`MoonLight`, `#6B8FCC`, `Intensity = 0.25–0.35`, `Mixed` veya `Realtime`, `Soft Shadows`, `Shadow Strength = 0.65`) ekle; böylece pencereden ve avluda ağaç/kuyu gölgeleri düşer, sıcak turuncu ocak ve gaz lambalarıyla sinematik mavi/turuncu (teal & orange) kontrastı oluşur.
  - `WindowGlow` (×5 realtime nokta ışık) renk tonunu `#4A74D9` yapıp `Mixed`/`Baked` olarak değerlendir (statik pencereler için `Realtime` bütçesini boşa harcamaz; `RoomLightBudget` ve URP 4-ışık/obje sınırı rahatlar).
- **Hangi dosya/asset:**
  - `Assets/_Project/Scenes/House_Blockout.unity`
  - `Assets/_Project/Editor/LightingBuilder.cs`
  - `Assets/ThirdParty/PolyHaven/<night_hdri>/` ve `Assets/_Project/Materials/Sky_ZemheriNight.mat`
  - `Docs/Credits.md`
- **Efor:** `M` | **Öncelik:** `P0`
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. `Window → Rendering → Lighting → Environment` sekmesini aç.
  2. `Skybox Material` alanına yeni oluşturulan `Sky_ZemheriNight` materyalini ata.
  3. `Environment Lighting → Source` değerini `Gradient` (Trilight) seç; Sky `#121B2E`, Equator `#0D1320`, Ground `#06070A` gir.
  4. `Main Camera` Inspector'ında `Environment → Background Type` ayarını `Skybox` yap.
  5. Sahneyi kaydet (`Ctrl+S`).

---

### 1.3. Baked Lighting, Light Probes ve Reflection Probes

- **Mevcut durum (kanıtla):**
  - `LightmapSettings.lightmaps.Length = 5`, `ZemheriLighting.lighting`: `ProgressiveCPU`, `lightmapResolution = 12`, `ao = false`, `mixedBakeMode = Shadowmask`.
  - `LightingBuilder.cs:51` satırında `r.receiveGI = rootName == "Blockout" ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps;` nedeniyle **evin tüm iç duvarları, zemini ve tavanı lightmap almıyor**; yalnızca `LightProbes` ile aydınlanıyor.
  - `LightProbes` tek grupta `48` prob içeriyor (`X=[-3.8..18.8]`, `Y=[0.6..2.0]`, `Z=[-3.8..16.3]`): `main=40, barn=2, cellar=0, yard=6`. Bodrumda (`y = -2.7`) **sıfır** prob var; `Yusuf_Coat`, `Crate_Yusuf` ve oyuncu elleri bodrumda üst katın rengini örnekliyor!
  - **`ReflectionProbe` sayısı: `0`.** `Environment Reflections = Skybox` ancak Skybox boş olduğu için tüm metalik ve parlak materyaller (`Copper`, `brass_pot_01`, `jug_01`, `Lantern_01`, `Window_Glass`, `Landline_Bakelite`) siyah yansıma veriyor.
- **Ne yapılacak:**
  - **Light Probes genişletmesi (`LightingBuilder.cs`):**
    - Bodrum (`y = -2.0` ve `-0.9`, `x = 7.5..14.5`, `z = -5.5..-0.5`) için `12–16` prob, Ahır için en az `8` prob, kapı eşiklerinde (soğuk avlu ↔ sıcak oturma odası geçişi) yoğunlaştırılmış prob dizilimi ekle (toplam ~90–110 prob).
  - **Reflection Probes eklenmesi (4–5 adet Baked, Box Projection açık):**
    - `RP_LivingRoom` (Oturma Odası — sıcak ocak yansıması, `128×128`, `Box Projection = true`)
    - `RP_Kitchen` (`128×128`, `Box Projection = true`)
    - `RP_Corridor_Bedrooms` (`128×128`)
    - `RP_Barn_Cellar` (`128×128`)
    - `RP_Yard` (`256×256`, soğuk gece/kar yansıması)
  - **Baked GI & Ambient Occlusion:**
    - `ZemheriLighting.lighting` içinde `Ambient Occlusion = true` (`Max Distance = 0.8`, `Indirect = 1.0`, `Direct = 0.35`), `Lightmap Resolution = 16–20` (PC), mümkünse GPU varsa `ProgressiveGPU` seç.
    - `WindowGlow` (5 adet) + `PorchLight` + `Barn_Lamp`'ı `Baked` veya `Mixed` yapıp iç mekân duvarlarında (`Blockout`) lightmap alımını (`ReceiveGI.Lightmaps`) aç — karanlık kalmaması için `Ambient` + `WindowGlow` + düşük şiddetli baked bounce dengesi kur.
- **Hangi dosya/asset:**
  - `Assets/_Project/Editor/LightingBuilder.cs`
  - `Assets/_Project/Settings/ZemheriLighting.lighting`
  - `Assets/_Project/Scenes/House_Blockout.unity`
- **Efor:** `M` | **Öncelik:** `P0`
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. `LightingBuilder` güncellendikten sonra `House_Blockout.unity` açıkken üst menüden **`Zemheri → Build → Baked Lighting + Light Probes`** çalıştır.
  2. `Window → Rendering → Lighting` penceresinde `Lightmapper` olarak ekran kartın destekliyorsa `Progressive GPU` seç, `Ambient Occlusion` kutucuğunu işaretle.
  3. **Generate Lighting** butonuna bas ve pişirme tamamlanınca `Reflection Probe`'ların `Bake` butonlarına bas (veya `Bake Reflection Probes`).
  4. `Zemheri → Build → Bake Occlusion Culling` çalıştırıp sahneyi kaydet (`Ctrl+S`).

---

### 1.4. Kahraman Işıklar: Ocak, Gaz Lambaları ve El Feneri

- **Mevcut durum (kanıtla):**
  - **El Feneri (`Flashlight`):** `Spot`, `Intensity = 12.0`, `Range = 14.0`, `SpotAngle = 60°/28°`, `Shadows = Soft`, **`Cookie = none`**. Cookie olmadığı için duvarlara düz, yapay bir daire düşüyor. Ayrıca `Flashlight.cs` sadece ışığı açıp kapatıyor; `FlashlightLens` materyalinde (`Hands_FlashlightLens`) emisyon (`_EMISSION`) açılmıyor.
  - **Ocak (`Ocak_Stove` / `Ocak_Light`):** `Stove.cs` Perlin gürültüsü ile ışığı titretiyor (`maxInt=2.8`, `maxRange=8.5`, `Shadows = Soft`), ancak `Ocak_Stove` nesnesinin kendisinde **hiç alev, kor, ızgara emisyonu veya kıvılcım/duman partikülü yok** — ışık siyah bir küpün içinden büyüyle çıkıyor gibi duruyor.
  - **Gaz Lambaları (`GasLamp_Light`, `OilLamp_Light_B`, `CellarLamp`):** Hiçbirinde titreme (`Flicker`) script'i yok (`extra = [UniversalAdditionalLightData]`). `vintage_oil_lamp_flame` materyalinde emisyon yok (`EMIT` listesinde sadece `Lamp_Glow` ve `Figure_Stalker` var).
  - **Gölge Optimizasyonu (`Performans.md` ile uyumsuzluk):** `PC_RPAsset` hâlâ `additionalLightsShadowmapResolution = 4096`, `shadowCascadeCount = 4`, `shadowDistance = 50`, `softShadowQuality = High (3)` değerlerinde; `Performans.md` önerileri uygulanmamış.
- **Ne yapılacak:**
  - **El Feneri Cookie & Emisyon:** Gerçekçi, hafif kirli/halkalı 256×256 gri-tonlu `Flashlight_Cookie.png` dokusu üretip `Flashlight` Spot ışığına `Cookie` olarak ata. `Flashlight.cs` içine `_lensRenderer` referansı ekleyip fener açılıp kapandığında/titrediğinde `Hands_FlashlightLens` emisyonunu senkronize et.
  - **Ocak Ateşi ve Kor Görseli:** Ocağın kapağı/ızgarası önüne sıcak kor emisyonlu mesh (`_EmissionColor` yakıt seviyesine bağlı `#FF4500` → `#FF9933`), düşük parçacıklı ateş/kıvılcım (`maxParticles = 25`) ve baca üstüne ince duman partikülü ekle; `Stove.cs` yakıt (`_fuel`) düştükçe emisyon ve partikül hızını azaltsın.
  - **Gaz Lambası Titremesi:** Hafif bir `OilLampFlicker.cs` bileşeni yaz (`GasLamp_Light`, `OilLamp_Light_B`, `CellarLamp` üzerine): düşük frekanslı nazik alev salınımı (±%8–12) + `vintage_oil_lamp_flame` materyaline sıcak HDR emisyon (`#FFAA44`, intensity `3.0`).
  - **Gölge Ayarları:** `PC_RPAsset` gölge atlasını `2048`, cascade sayısını `2`, `shadowDistance = 35–40 m`, `softShadowQuality = Medium` yap; `Ocak_Light` ve `Flashlight`'ın `shadowBias = 0.03`, `shadowNormalBias = 0.4` değerlerini kontrol ederek duvar birleşimlerindeki ışık sızıntısını (light leaking) gider.
- **Hangi dosya/asset:**
  - `Assets/_Project/Textures/Flashlight_Cookie.png` (yeni)
  - `Assets/_Project/Scripts/Player/Flashlight.cs`
  - `Assets/_Project/Scripts/Interaction/Stove.cs`
  - `Assets/_Project/Scripts/Core/OilLampFlicker.cs` (yeni)
  - `Assets/_Project/Materials/PolyHaven/vintage_oil_lamp_vintage_oil_lamp_flame.mat`
  - `Assets/Settings/PC_RPAsset.asset`, `Assets/Settings/Mobile_RPAsset.asset`
- **Efor:** `M` | **Öncelik:** `P0`
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. `Flashlight_Cookie.png` eklendikten sonra Inspector'da `Texture Type = Cookie`, `Light Type = Spot`, `Alpha Source = From Gray Scale` seçip `Apply` tıkla.
  2. `Player/CameraRoot/Hands/Hand_R/LightMount/Flashlight` nesnesindeki `Light` bileşeninin `Cookie` alanına bu dokuyu sürükle.
  3. `Assets/Settings/PC_RPAsset.asset` içinde `Additional Lights Shadow Atlas = 2048`, `Cascade Count = 2`, `Shadow Distance = 38`, `Soft Shadows Quality = Medium` yap.
  4. `Assets/Settings/Mobile_RPAsset.asset` içinde `Additional Lights → Cast Shadows = On`, `Shadow Atlas = 512` yap.

---

### 1.5. Volumetrik Sis ve Atmosferik Derinlik

- **Mevcut durum (kanıtla):**
  - Yalnızca Unity dahili `RenderSettings.fog` aktif (`Mode = ExponentialSquared`, `Color = #0D121C` `[0.05, 0.07, 0.11]`, `Density = 0.02`).
  - İç mekânda ocak dumanı/sisi, pencereden sızan ay ışığı hüzmesi (god ray / light shaft) veya avlu zemininde sürünen soğuk yer sisi yok.
- **Ne yapılacak:**
  - **Performans dostu sahte volumetrik katman (PC + Mobil uyumlu):** Ağır ray-marched volumetrik sis yerine (1080p/60 + Android hedefi için pahalı):
    - Pencere camlarının iç tarafına çok hafif, yumuşak fade'li **Light Shaft (Işık Hüzmesi) koni/düzlem mesh'leri** (özel URP Transparent Fresnel/Depth-Fade Shader Graph, soğuk mavi `#668CE6`, alpha `0.05–0.08`).
    - Avlu ve kuyu çevresine yavaş akan, yumuşak billboarding **Yer Sisi (Ground Fog) Particle System** (`maxParticles = 35`, büyük yumuşak bulut sprite, düşük alpha `0.06–0.12`).
    - El feneri ucuna çok ince, kameraya bakmayan yumuşak **Volumetrik Fener Hüzmesi** konisi (alpha `0.03–0.05`, fener kapandığında kapanır).
  - `RenderSettings.fogDensity` değerini dış mekânda `0.045–0.055`, iç mekânda `0.015–0.020` arasında `IndoorVolume` üzerinden yumuşak geçişle (`Lerp`) dinamik yönet; böylece evin içi bulanıklaşmazken avlu bunaltıcı bir tipi sisinde kalır.
- **Hangi dosya/asset:**
  - `Assets/_Project/Shaders/LightShaft_Additive.shadergraph` (yeni)
  - `Assets/_Project/Scripts/Player/ColdSystem.cs` veya yeni `Assets/_Project/Scripts/Core/AtmosphereZoneController.cs`
  - `Assets/_Project/Scenes/House_Blockout.unity` (`YardFogFX`, `WindowShafts`)
- **Efor:** `M` | **Öncelik:** `P1`
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. Sahneyi açıp pencerelerin iç kısmında oluşturulan ışık hüzmelerinin kameradan bakıldığında sert kesilmediğini (Scene View'da) kontrol et.
  2. Avluda `YardFogFX` parçacıklarının yoğunluğunu gece karanlığında (Game View) gözle doğrula; gerekirse `Material` alpha değerini `0.04–0.10` arası ince ayarla.

---

## 2. Grafik Kalitesi (URP, Post-Processing, AA, Kalite Profilleri)

### 2.1. URP Pipeline & Renderer Ayarları

- **Mevcut durum (kanıtla):**
  - `PC_RPAsset.asset`: `HDR = True`, `MSAA = 1 (Off)`, `RenderScale = 1.0`, **`ColorGradingMode = LowDynamicRange`**, `LUT Size = 32`, `DepthTexture = True`, `OpaqueTexture = True`.
  - `PC_Renderer.asset`: `RenderingMode = ForwardPlus`, `DepthPriming = Disabled`, 1 Renderer Feature (`ScreenSpaceAmbientOcclusion`). **Decal Renderer Feature yok!**
  - `Mobile_RPAsset.asset`: `HDR = True`, `MSAA = 1`, `RenderScale = 0.8`, `SoftShadows = False`, `DepthTexture = False`.
  - `Main Camera` (`UniversalAdditionalCameraData`): `PostProcessing = True`, `AA = SMAA (High)`, **`Dithering = False`**, `StopNaN = False`.
- **Ne yapılacak:**
  - `PC_RPAsset.asset`:
    - **`Color Grading Mode`:** `LowDynamicRange` → **`HighDynamicRange`** (ACES tonemapping ve HDR bloom için zorunlu; şu an LDR kırpması yaşanıyor).
    - **`Depth Priming Mode` (`PC_Renderer`):** `Auto` (Forward+ kapalı iç mekânda overdraw azaltır; şeffaf materyaller test edilerek açılır).
    - **`Decal` Renderer Feature (`PC_Renderer`):** Ekle (`Technique = DBuffer` veya `Screen Space`, `Use Rendering Layers = False` — performans için `Screen Space` önerilir, `Max Draw Distance = 25 m`).
  - `Main Camera`:
    - **`Dithering = True`** aç! Karanlık sis, vignette ve ocak ışığı geçişlerindeki 8-bit renk şeritlenmesini (banding) anında ortadan kaldırır; maliyeti sıfıra yakındır.
    - **`Stop NaN = True`** aç (bloom/HDR artefaktlarını önler).
- **Hangi dosya/asset:**
  - `Assets/Settings/PC_RPAsset.asset`
  - `Assets/Settings/PC_Renderer.asset`
  - `Assets/_Project/Scenes/House_Blockout.unity` (`Main Camera`)
- **Efor:** `S` | **Öncelik:** `P0`
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. `Assets/Settings/PC_RPAsset.asset` → `Post-processing → Grading Mode` = **`High Dynamic Range (HDR)`**.
  2. `Assets/Settings/PC_Renderer.asset` → `Add Renderer Feature` → **`Decal`** ekle (`Technique = Screen Space`, `Max Draw Distance = 25`).
  3. `House_Blockout.unity` içinde `Main Camera` → `Rendering` altında **`Dithering`** ve **`Stop NaN`** kutucuklarını işaretle.

---

### 2.2. Post-Processing (`Zemheri_PostFX.asset`) ve SSAO

- **Mevcut durum (kanıtla):**
  - `Global Volume` (`Assets/_Project/Settings/Zemheri_PostFX.asset`) mevcut değerleri:
    - `Vignette`: `intensity = 0.38`, `smoothness = 0.50`, `color = #000000` (ayrıca `ColdUI.cs` soğukta `+0.30` ekliyor → max `0.68`).
    - `FilmGrain`: `type = Thin 1`, `intensity = 0.28`, `response = 0.80`.
    - `ColorAdjustments`: `postExposure = 0.0`, `contrast = 12`, `colorFilter = #E0EBFF` (tüm sahneyi tek tip soğuk maviye boyuyor, ocak sıcaklığını öldürüyor!), `saturation = -10`.
    - `Bloom`: `threshold = 1.0`, `intensity = 0.30`, `scatter = 0.60`, `highQualityFiltering = False`, `dirtTexture = null`.
    - `ChromaticAberration`: `intensity = 0.07` (sürekli sabit; korku anlarında dinamik değil).
    - `Tonemapping`: `mode = ACES`.
    - **`Split Toning` / `Lift Gamma Gain` / `White Balance` yok!**
  - `ScreenSpaceAmbientOcclusion` (`PC_Renderer`): `Method = Blue Noise`, `Downsample = False`, `AfterOpaque = False`, `Source = Depth Normals`, `Intensity = 0.40`, `DirectLightingStrength = 0.25`, `Radius = 0.30`, `Samples = Medium`, `BlurQuality = High`.
- **Ne yapılacak:**
  - **`ColorAdjustments` düzeltmesi:** `colorFilter` değerini `#E0EBFF` yerine nötr `#FFFFFF` (veya çok hafif `#F5F8FF`) yap; soğuk/sıcak renk ayrımını `Split Toning` ile ver! `contrast = 15–18`, `saturation = -14`.
  - **`Split Toning` ekle (soğuk gölge / sıcak vurgu ayrımı):**
    - `Shadows`: soğuk gece mavisi (`#6882B0`)
    - `Highlights`: sıcak ocak kehribarı (`#FFE2B8`)
    - `Balance`: `-15` (gece ağırlıklı)
  - **`Lift Gamma Gain` ekle:** `Lift` hafif aşağı (`-0.02`) ile gerçek siyah derinliği; `GameSettings.Brightness` ile çakışmadan net karanlık okunabilirliği.
  - **`Bloom` iyileştirmesi:** `threshold = 0.95`, `intensity = 0.35`, `scatter = 0.65`, **`highQualityFiltering = True`** (PC High/Ultra profilde), çok hafif mercek kiri/buğusu için düşük yoğunluklu `dirtTexture` (`dirtIntensity = 1.2–1.8`).
  - **`FilmGrain`:** `intensity = 0.28` biraz yüksek (özellikle karanlıkta sıkıştırma artefaktı gibi görünür) → **`0.16–0.20`**, `response = 0.65`.
  - **`ChromaticAberration`:** Normalde `0.02` (neredeyse kapalı; UI ve uzak kenarları bulanıklaştırmaz), korku/takip anlarında `TensionDirector` veya `ScareDirector` tarafından geçici olarak `0.25–0.40`'a çıkarılır.
  - **SSAO ayarı (`PC_Renderer`):** `Intensity = 0.40 → 0.75`, `Radius = 0.30 → 0.45`, `DirectLightingStrength = 0.25 → 0.40` (köşelerde, mobilya altlarında ve duvar birleşimlerinde derin temas gölgesi sağlar; `Downsample = True` seçeneği Medium profilde +%15–20 GPU tasarrufu verir).
- **Hangi dosya/asset:**
  - `Assets/_Project/Settings/Zemheri_PostFX.asset`
  - `Assets/Settings/PC_Renderer.asset`
  - `Assets/_Project/Scripts/Horror/TensionDirector.cs` (dinamik chromatic aberration için)
- **Efor:** `S` | **Öncelik:** `P0`
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. `Assets/_Project/Settings/Zemheri_PostFX.asset` dosyasını Inspector'da aç.
  2. `Color Adjustments → Color Filter` değerini `#FFFFFF` yap, `Contrast = 16`, `Saturation = -14`.
  3. `Add Override → Post-processing → Split Toning` ekle: Shadows `#6882B0`, Highlights `#FFE2B8`, Balance `-15`.
  4. `Film Grain → Intensity = 0.18`, `Chromatic Aberration → Intensity = 0.02`, `Bloom → High Quality Filtering = On`.
  5. `Assets/Settings/PC_Renderer.asset` → `Screen Space Ambient Occlusion`: `Intensity = 0.75`, `Radius = 0.45`, `Direct Lighting Strength = 0.40`.

---

### 2.3. Anti-Aliasing ve Çoklu Kalite Profilleri

- **Mevcut durum (kanıtla):**
  - `QualitySettings.names` yalnızca **2 seviye** içeriyor: `[0] Mobile`, `[1] PC`. Oyuncu `SettingsPanel`'de "Kalite" tuşuna bastığında PC'de ya `Mobile` (gölgesiz, 0.8 scale, SSAO yok) ya `PC` seçebiliyor!
  - `Main Camera` `SMAA High` kullanıyor (`MSAA = 1`). İnce pencere çıtaları, ağaç silüetleri ve keskin kontrastlı gaz lambalarında hafif kenar titreşimi (shimmering) olur.
- **Ne yapılacak:**
  - **4 PC + 1 Mobil Kalite Profili** (`ProjectSettings/QualitySettings.asset` + ek URP Asset'leri):
    - `Low (PC)` / `Mobile`: `Mobile_RPAsset` (`RenderScale = 0.85`, SSAO kapalı, gölge atlas `512`, `FXAA` veya kapalı)
    - `Medium (PC)`: `PC_Medium_RPAsset` (`RenderScale = 1.0`, SSAO `Downsample=True / Low`, gölge atlas `1024`, `SMAA Medium`)
    - `High (PC — Varsayılan)`: `PC_RPAsset` (`RenderScale = 1.0`, SSAO `Medium`, gölge atlas `2048`, `SMAA High` veya `TAA`)
    - `Ultra (PC)`: `PC_Ultra_RPAsset` (`RenderScale = 1.0`, SSAO `High` / GTAO, gölge atlas `2048`, `Bloom HighQuality=True`, `TAA` + hafif sharpening veya `SMAA High + MSAA 2x`)
  - **Anti-Aliasing önerisi:** Forward+ URP'de karanlık sahnelerde **TAA** (Temporal Anti-Aliasing, Unity 6 URP yerleşik) ince ahşap/ağaç kenarlarındaki titreşimi SMAA'dan çok daha iyi temizler; hareket bulanıklığı istenmiyorsa `SMAA High` + `2x MSAA` (Ultra) alternatif olarak sunulabilir. `GameSettings` üzerinden kalite seviyesi değiştiğinde kamera AA kalitesi de eşleştirilir.
  - `SettingsPanel.cs` içindeki kalite etiketlerini yerelleştir (`#settings.quality_low`, `#settings.quality_medium`, `#settings.quality_high`, `#settings.quality_ultra`).
- **Hangi dosya/asset:**
  - `ProjectSettings/QualitySettings.asset`
  - `Assets/Settings/PC_Medium_RPAsset.asset`, `Assets/Settings/PC_Ultra_RPAsset.asset` (yeni)
  - `Assets/_Project/Scripts/Core/GameSettings.cs`, `Assets/_Project/Scripts/UI/SettingsPanel.cs`
- **Efor:** `M` | **Öncelik:** `P1`
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. `Assets/Settings/PC_RPAsset.asset` dosyasını `Ctrl+D` ile çoğaltıp `PC_Medium_RPAsset` ve `PC_Ultra_RPAsset` adlarını ver; gölge ve render ayarlarını yukarıdaki tabloya göre ayarla.
  2. `Edit → Project Settings → Quality` altında yeni seviyeleri (`Low`, `Medium`, `High`, `Ultra`) ekleyip ilgili URP asset'lerini bağla; `High` seviyesini PC varsayılanı (`Default`) yap.

---

## 3. Evdeki Nesnelerin Kalitesi (Modeller, Materyaller, Dokular)

### 3.1. Gri Kutu / Primitive Kalan Nesnelerin Tam Listesi

Sahnede toplam `460` `MeshFilter` incelendi: **`71` yerleşik Unity primitive (`Cube`/`Cylinder`/`Quad`)** ve **`249` prosedürel `Box_*` mesh** bulundu. Yapısal duvar/zemin/tavan (`Blockout` + `Annex`) ve dekaller dışındaki **oyuncunun yakından gördüğü primitive/kutu nesneler**:

| Öncelik | Nesne(ler) | Mevcut Mesh & Materyal | Oda / Konum | Neden Kritik? |
|---|---|---|---|---|
| **P0** | `Ocak_Stove` + `StovePipe` | `Box_0p8_0p8_1_t1` + `Cylinder` / `Blockout_Stove` (düz `#19191C`, dokusuz) | Oturma Odası | Oyunun **kalbi** ve ana odak nesnesi; her gece onlarca kez etkileşime giriliyor |
| **P0** | `Rug_Outer/Mid/Inner`, `Rug_Bedroom`, `Runner/Core/Edge` | 7 adet üst üste ince `Box_*` / `Rug_Red/Cream/Dark` (düz renk, dokusuz!) | Oturma Odası, Koridor, Yatak Odası | Anadolu köy evinin ruhu olan kilimler 3 düz renk dikdörtgen olarak duruyor |
| **P0** | `Landline` (`PhoneBody`, `Dial`, `Handset`, `HandsetEnd`×2, `PhoneStand`) | 5 `Cube` + 1 `Cylinder` + 1 `Box` / `Landline_Bakelite/Brass/Stand` (dokusuz) | Koridor | Gece 1, 3, 7, 11'de yakından bakılan ana hikâye nesnesi |
| **P0** | `Bed_Bedroom`, `Bed_Grandfather` + `Blanket`, `GF_Blanket`, `Pillow`, `GF_Pillow` | `Box_*` / `Blockout_Furniture`, `Cloth_Blue`, `Cloth_Wool` (dokusuz) | Yatak Odası, Dede'nin Odası | `old_bed_frame` modeli sahnede sadece 1 yerde var; yorgan/yastık düz dikdörtgen prizma |
| **P0** | `Sedir_Base`, `Sedir_Cushion`, `Sedir_Back` | 3 `Box_*` / `Blockout_Furniture`, `Cloth_Blue`, `Cloth_Wool` (dokusuz) | Oturma Odası | Oturma odasının en büyük mobilyası, tamamen küp |
| **P0** | `BigPot`, `CopperPot0..2`, `KuymakPot`, `Doorstep_Bowl` | 4 `Cylinder` + 2 `Box_*` / `Copper`, `Pot_Copper` (dokusuz!) | Mutfak, Oturma Odası | `brass_pot_01` zaten projede var; ancak kuymak tenceresi ve bakır kaplar düz silindir/kutu! |
| **P0** | `FlashlightBody`, `FlashlightHead`, `FlashlightLens`, `Sleeve`×2 | 5 `Cylinder` / `Hands_Flashlight/Lens/Sleeve` (dokusuz) | Oyuncu Eli (FPS) | Oyuncunun ekranının alt köşesinde **tüm oyun boyunca** görünüyor |
| **P1** | `Door_Front`, `Door_Yard`, `Door_Barn`, `Door_Bedroom`, `Door_Pantry`, `Door_Grandfather` | `Box_0p94_2p1_0p06_t1` / `Blockout_Door` (kapı kolu, menteşe, panel girintisi yok) | Tüm ev | Korku mekaniğinin merkezi (`Door_Front`); düz dikdörtgen levha |
| **P1** | `Window` (×5: `Frame*`, `BarH/V`, `Sill`, `Glass`) | `Box_*` / `Blockout_Door`, `Window_Glass` (opak siyah `#05080D`) | Ev dış duvarları | Karakoncolos Gece 3'te pencerede görünüyor; cam siyah blok |
| **P1** | `Pickup_WoolComb` + `Pickup_Comb_Barn1/2`, `Pickup_Comb_Bedroom` | `Box_0p25_0p03_0p08_t1` / `Blockout_Comb` (düz gri) | Kiler, Ahır, Yatak Odası | Gece 3 ana bulmaca nesnesi (demir yün tarağı), düz gri blok |
| **P1** | `CombChest` (`Body`, `Lid`, `Band1/2`), `Chest`, `Chest_North`, `Crate_Yusuf` | `Box_*` / `Blockout_Furniture`, `Mystery_Wood` | Mutfak, Dede Odası, Bodrum | `treasure_chest` ve `wooden_crate_01/02` zaten projede var ama bu etkileşimli sandıklar hâlâ `Box_*`! |
| **P1** | `Kitchen_Table`, `Counter`, `Cabinet`+`Drawer`, `Wardrobe`, `GF_Table`, `TrayTable` | `Box_*` + `Cylinder` / `Blockout_Furniture` | Mutfak, Odalar | Poly Haven `WoodenTable_02`, `painted_wooden_cabinet/table/shelves` mevcut ancak etkileşimli asıl mobilyalar hâlâ `Box_*` |
| **P1** | `WallClock` (`MysteryProps`) | `Box_0p4_0p4_0p1_t1` / `Mystery_Wood` (kadran/akrep/yelkovan yok!) | Oturma Odası | `03:00` şifre bulmacasının nesnesi; düz kahverengi kutu (`mantel_clock_01` zaten projede!) |
| **P1** | `TapeRecorder`, `Tape1..3` | `Box_*` / `Mystery_Tape` (düz `#141417`) | Mutfak, Odalar | Kasetçalar ve kasetler düz siyah dikdörtgen |
| **P1** | `Well_Base`, `Well_PostL/R`, `Well_Roof` | `Box_*` / `Yard_Stone` (düz `#2E3033`), `Yard_Wood` | Avlu | Avlunun ana hikâye noktası; düz gri küp kuyu |
| **P1** | `Pickup_Wood_0/1`, `Pickup_YardWood_0..4`, `Log_0_0..2_3`, `WoodPile` | `Box_*` / `Wood_Log` (düz kahverengi), `Yard_Wood` | Oturma Odası, Avlu | Odunlar köşeli dikdörtgen çubuklar |
| **P1** | `Pickup_PantryKey`, `Pickup_Butter/Cheese/CornFlour`, `Yusuf_Coat`, `Sack_A/B`, `Hay_1..3` | `Box_*` / düz renk materyaller | Kiler, Ahır, Bodrum | Küçük pickup ve atmosfer nesneleri düz renk kutular |
| **P2** | `Note_*`, `Doc_*` (21 adet), `PhotoPiece1..4`, `Card_*` (24 adet) | İnce `Box_*` / `Blockout_Paper`, `Mystery_Photo`, `Card_*` (dokusuz) | Ev geneli | Üzerinde yazı/çizim/fotoğraf dokusu yok, düz renkli dikdörtgenler |
| **P2** | `Roof/SnowNorth`, `Roof/SnowSouth`, `VillageWindow0..5` | `Cube` / `Quad` | Çatı & Uzak Köy | Düz küp çatı karı |

---

### 3.2. Bozuk / Eksik Materyaller ve Diskteki Kullanılmayan 44 Roughness Haritası

- **Mevcut durum (kanıtla):**
  1. **44 adet `_rough_` haritası boşa duruyor:** `Assets/ThirdParty/PolyHaven/` klasöründe 6 ana yüzeyin (`old_wooden_floor_02`, `worn_plaster_wall`, `dark_wood`, `wood_table_worn`, `weathered_planks`, `snow_02`) 2K `_rough_2k.jpg` dosyaları ve Poly Haven modellerinin 1K roughness haritaları diskte var, ancak URP `Lit` materyallerine hiç paketlenmemiş (`MetallicGlossMap = NONE`, `OcclusionMap = NONE`). Sonuç: bütün ahşap, sıva, kar ve eşyalar tekdüze plastik parlaklıkta (`Smoothness = 0.10–0.30`).
  2. **4 hatalı Poly Haven materyal ataması:**
     - `Lantern_01_Lantern_01_glass.mat`: `Lantern_01_brass_diff_1k` + `Metallic = 0.70` atanmış (fener camı opak pirinç görünüyor!).
     - `mantel_clock_01_mantel_clock_01_glass.mat`: `mantel_clock_01_diff_1k` atanmış (saat camı opak ahşap görünüyor!).
     - `vintage_oil_lamp_vintage_oil_lamp.mat` & `..._flame.mat`: Normal map olarak `vintage_oil_lamp_glass_nor_gl_1k` atanmış; alev materyali emissive değil!
     - `wooden_broom_wooden_broom.mat`: `wooden_broom_bristles_diff_1k` atanmış (sap da süpürge teli dokusu alıyor).
  3. **34+ materyalde `BaseMap = NONE` ve `NormalMap = NONE`:** `Blockout_Stove`, `Blockout_Comb`, `Blockout_Key`, `Blockout_Paper`, `Rug_Red/Cream/Dark`, `Cloth_Blue/Wool`, `Copper`, `Pot_Copper`, `Yard_Stone`, `Wood_Log`, `Hay`, `Sack`, `Window_Glass`, `Landline_*`, `Hands_*`, `Mystery_*`, `Card_*`, `Food_Cream`, `Figure_Dark`.
  4. **`Exterior_Spruce.mat`:** `Performans.md` GPU Instancing açıldı dese de sahnedeki materyalde `inst = False`! (Builder tekrar çalıştırılmamış.)
  5. **Normal map kontrolü:** Mevcut atanan 45 normal map'in tamamı doğru şekilde `type=NormalMap` olarak içe aktarılmış (iyi durum); ancak eksik olan 34 materyalde hiç normal map yok.
- **Ne yapılacak:**
  - **Otomatik PBR Maske Paketleyici Editor aracı (`PbrMaterialFixer.cs`):** Diskteki 44 `_rough_` haritasını okuyup `Smoothness = 1 - Roughness` değerini URP `Lit` formatına uygun RGBA `_MetallicGlossMap` (R=Metallic, A=Smoothness) dokusuna dönüştürsün ve mevcut 80 materyale otomatik bağlasın. (Sıfır indirme, anında fotogerçekçi yüzey tepkisi!)
  - **4 bozuk materyali düzelt:** `Lantern_01_glass`, `mantel_clock_01_glass` ve `vintage_oil_lamp_glass` materyallerini `Surface Type = Transparent`, düşük alpha (`0.18–0.28`), yüksek `Smoothness = 0.90`, `Metallic = 0` cam yap; `vintage_oil_lamp_flame` materyaline HDR turuncu emisyon ekle; `wooden_broom` sapına doğru ahşap dokusunu bağla.
  - **`Exterior_Spruce.mat`:** `Enable GPU Instancing = true` aç ve koyu çam iğnesi dokusu/normal map ekle.
  - **Mevcut Poly Haven modellerini etkileşimli `Box_*` nesnelere bağla:** Projede zaten indirili olan `brass_pot_01` → `KuymakPot` / `CopperPot`, `wooden_bowl_01` → `Doorstep_Bowl`, `treasure_chest` → `CombChest` / `Chest_North`, `mantel_clock_01` → `WallClock`, `wooden_crate_01/02` → `Crate_Yusuf` / `Barn_Crate`, `WoodenTable_02` / `painted_wooden_table` → `Kitchen_Table` / `GF_Table`, `painted_wooden_cabinet` → `Cabinet` olarak görsel çocuk (visual child) şeklinde giydir (collider ve script'lere dokunmadan!).
- **Hangi dosya/asset:**
  - `Assets/_Project/Editor/PbrMaterialFixer.cs` (yeni Editor aracı)
  - `Assets/_Project/Editor/ModelDecorBuilder.cs`
  - `Assets/_Project/Materials/*.mat` ve `Assets/_Project/Materials/PolyHaven/*.mat`
- **Efor:** `M` | **Öncelik:** `P0`
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. `Zemheri → Build → Pack PBR Smoothness Maps & Fix Materials` (yeni araç eklendikten sonra) menüsünü çalıştır.
  2. `Assets/_Project/Materials/Exterior_Spruce.mat` materyalini seçip en altta **Enable GPU Instancing** kutucuğunun işaretli olduğunu doğrula.
  3. Sahneyi açıp feneri bakır kaplara, duvarlara ve ahşap masalara tutarak parlaklık/pürüzlülük farkını kontrol et.

---

### 3.3. Poly Haven ve ambientCG'den CC0 Asset Önerileri (Doğu Anadolu Köy Evi Teması)

Tüm öneriler **%100 CC0** lisanslıdır (`CLAUDE.md` lisans kuralına tam uyumlu; dokular 2K indirilir, `Docs/Credits.md`'ye eklenir):

| Kategori | İhtiyaç / Hedef Nesne | Poly Haven (CC0) Önerisi | ambientCG (CC0) Alternatifi |
|---|---|---|---|
| **Kilim / Halı / Kumaş** | `Rug_Outer/Mid/Inner`, `Runner`, `Sedir_Cushion`, `Blanket`, `Pillow` | `fabric_pattern_07`, `fabric_pattern_05`, `wool_boucle`, `velour_fabric` (+ prosedürel/CC0 Anadolu geometrik kilim deseni bindirmesi) | `Fabric026` (dokuma kilim/halı), `Fabric030` (yün battaniye), `Fabric048` (kaba keten/çuval — `Sack_A/B` için) |
| **Bakır / Metal Kaplar** | `BigPot`, `CopperPot0..2`, `KuymakPot`, `Pickup_WoolComb`, `Pickup_PantryKey` | `copper_rust`, `hammered_copper`, `rusty_metal_02`, `metal_plate`, model: `brass_vase_01`, `metal_pot_01` | `Metal040` (dövme bakır), `Metal029` (paslı dövme demir — yün tarakları ve soba için) |
| **Soba / Tandır / Dökme Demir** | `Ocak_Stove`, `StovePipe` | `cast_iron_02`, `rusty_metal_04`, `charred_wood` (ocak içi yanmış odun/köz) | `Metal046A` (siyah dökme demir), `Metal038` (isli sac soba borusu) |
| **Ahşap & Odun** | `Door_*`, `Wood_Log`, `Pickup_Wood`, `Sedir_Base`, `Well_Post` | `bark_brown_02` (odun kabuğu), `wood_planks_dirt`, `rough_wood`, model: `firewood_01` / `wooden_door` (veya Blender'da 15 dk'da panel + sürgü + menteşeli köy kapısı) | `Wood066` (eski köy tahtası), `Bark012` (yakacak odun kütüğü), `WoodFloor051` |
| **Kerpiç / Sıva (İç & Dış Duvar)** | `Blockout_Wall` (iç oda çeşitlendirmesi + dış cephe kerpiç/taş ayrımı) | `plaster_grey_04`, `beige_wall_001`, `mud_road_puddles` / `brown_mud_dry` (kerpiç alt katman) | `Plaster003` (çatlak kireç sıva), `Plaster017` (eski Anadolu kerpiç dokusu) |
| **Taş (Kuyu, Temel, Bodrum)** | `Well_Base`, `Cellar_Wall*`, `Cellar_Floor`, ev dış taş temel eteği | `stone_wall`, `rock_wall_08`, `cobblestone_05`, `mossy_cobblestone` | `Rock030` (kuru köy duvar taşı), `Rock035` (nemli bodrum taşı) |
| **Saman / Ahır / Kâğıt** | `Hay_1..3`, `Note_*`, `Doc_*` | `dry_hay` / `thatch_roof_angled` (saman balyası), `paper_001` | `Straw001` (saman), `Paper004` (sararmış eski defter kâğıdı) |
| **Özel Modeller (Blender + CC0)** | `Ocak_Stove` (kuzine/sac soba), `Landline` (çevirmeli eski telefon), `Pickup_WoolComb` (dişli demir yün tarağı), `Flashlight` (eski metal el feneri), `TapeRecorder` | Poly Haven'da olmayan Anadolu'ya özgü 5 kahraman nesne **Blender MCP** ile düşük poligonlu (~1.5K–3K üçgen) modellenip üstteki CC0 PBR materyallerle kaplanır | — |

- **Hangi dosya/asset:**
  - `Assets/ThirdParty/PolyHaven/...`, `Assets/ThirdParty/AmbientCG/...`
  - `Assets/_Project/Models/` (`Stove_Kuzine.fbx`, `WoolComb.fbx`, `RotaryPhone.fbx`, `Flashlight_Retro.fbx`, `TapeRecorder.fbx`, `VillageDoor.fbx`)
  - `Tools/download_visual_assets.ps1` (yeni tekrarlanabilir indirme betiği)
  - `Docs/Credits.md`
- **Efor:** `L` | **Öncelik:** `P1` (kahraman 5 model + kilim/soba/taş dokuları **P0**)
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. Claude'un toplu indirme listesini onayladıktan sonra indirilen dokuların Unity'de sorunsuz import edildiğini Console'dan kontrol et (hata = 0).
  2. Yeni `.fbx` kahraman modellerinin Inspector'da `Scale Factor` ve `Generate Lightmap UVs` ayarlarını doğrula.

---

## 4. Detaylar, Çevresel Anlatım ve Set Dressing

### 4.1. URP Decal Projector Geçişi + Kirlilik / İs / Rutubet Dekalleri

- **Mevcut durum (kanıtla):**
  - Sahnede **`URP DecalProjector` sayısı `0`**.
  - Mevcut 26 dekal (`Decal_BloodPool`, `Decal_BloodSplat`, `Decal_BloodDrag`, `Decal_Claws`, `Decal_Handprint`, `Decal_Ritual`, `Decal_ChildDrawing`, `Decal_Footprint`, `Decal_TornPage`) ve 21 dış kar ayak izi (`Trail_N3/N7/N11/Print*`) tamamen düz **`Quad` primitive** + `URP/Lit` (normal map yok) olarak duvar/zeminin birkaç mm önüne konmuş.
  - Evde **hiç çevresel kirlilik, soba arkası is, tavan nemi/rutubet lekesi, süpürgelik kiri veya eşik çamuru/erimiş kar izi** yok; duvarlar ve köşeler fazla "temiz".
- **Ne yapılacak:**
  - `PC_Renderer` üzerine `Decal` Renderer Feature eklendikten sonra `GoreDecorBuilder.cs` ve kar izlerini `URP/Shader Graphs/Decal` materyalleri kullanan **`DecalProjector`** bileşenlerine dönüştür (yüzeye tam yapışma, normal harmanlama, sıfır z-fighting; mobilde düşük maliyet için `Draw Distance = 18 m`).
  - Yeni **yaşanmışlık / kir dekalleri** ekle (ambientCG CC0 `Leak` / `Grime` / `Stain` veya prosedürel 512×512 PNG):
    - Ocak arkası duvarda ve baca çevresinde **yoğun siyah is lekesi** (`Decal_Soot_Stove`).
    - Duvar-tavan ve duvar-zemin birleşimlerinde **rutubet / su sızıntısı lekeleri** (özellikle Kiler, Bodrum, Dede'nin Odası).
    - `Door_Yard` ve `Door_Front` iç eşiğinde **erimiş kar / çamur ıslaklığı** (yüksek `Smoothness = 0.75` ile fener ışığında ıslak parlar!).
    - Kapı kenarlarında ve masa üstlerinde aşınma/kararma lekeleri.
- **Hangi dosya/asset:**
  - `Assets/Settings/PC_Renderer.asset`
  - `Assets/_Project/Editor/GoreDecorBuilder.cs`
  - `Assets/_Project/Textures/Decals/` (yeni is, rutubet, ıslak eşik dokuları)
  - `Assets/_Project/Materials/Decal_*.mat`
- **Efor:** `M` | **Öncelik:** `P1`
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. `PC_Renderer` üzerinde `Decal` Feature eklendikten sonra `House_Blockout.unity`'de soba arkası is ve eşik ıslaklığı dekallerinin yüzeylere doğru yansıdığını Scene View'da doğrula.

---

### 4.2. Kar Yağışı (`SnowFX`) Hata Düzeltmesi ve Kar Birikimi

- **Mevcut durum (kanıtla):**
  - **Kritik Sahne Hatası:** `SnowFX` sahne kökünde `scale = (1, 1, 1)` duruyor; ancak `HouseRoot` `1.25×` ölçekli!
    - `Snow_3 (2.50, 1.50, 11.80)` ve `Snow_4 (10.25, 1.50, 11.80)` → Evin kuzey duvarı `z = 13.75`'te olduğu için **Yatak Odası ve Dede'nin Odası'nın içine kar yağıyor!**
    - `Snow_2 (9.00, 1.50, -0.80)` → Ahır `z = -6.25..0` arasında olduğu için **Ahır'ın içine kar yağıyor!**
  - Çatı karı (`SnowNorth`, `SnowSouth`) iki keskin köşeli `Cube` (`scale = 16.8 × 0.22 × 8.03`); pencere pervazlarında, avlu kapısı eşiğinde, odun yığınında ve kuyu çatısında kar birikimi (snow drift) yok.
- **Ne yapılacak:**
  - `SnowFX` konumlarını `1.25×` ev ölçeğine göre düzelt ve pencerelerin **dışına** (`z = -1.0` güneyde sadece oturma odası camları için `x = 1.63, 6.00`; kuzeyde `z = 14.5`, `x = 3.13, 12.81`) + avlu geneline (`x = -6..-0.5, z = 0..12`) yay; `Collision` modülü veya `Trigger/IndoorVolume` kapalı alan dışında tutarak içeriye tek bir kar tanesi bile girmemesini garanti et.
  - **Kar birikimi (Snow Drift) detayları:**
    - Pencere dış denizliklerine, avlu kapısı basamağına, kuyu çatısına ve odun yığınının üstüne organik, yumuşak eğimli kar yığını mesh'leri (`Exterior_Snow` materyali + sparkle smoothness).
    - Gece ilerledikçe (`NightOnly`) kar yığınlarının yüksekliğini artır (`Night 1` az → `Night 7/11/12` kapıya yığılmış tipi karı — `Zemheri_Hikaye.md` ile birebir uyumlu!).
    - Çatı saçaklarına 10–15 adet buz sarkıtı (icicle — basit şeffaf koni/prizma mesh).
- **Hangi dosya/asset:**
  - `Assets/_Project/Editor/Phase2Builder.VfxAndUi.cs`
  - `Assets/_Project/Editor/Phase5Builder.cs`
  - `Assets/_Project/Scenes/House_Blockout.unity` (`SnowFX`, `HouseRoot/Exterior`)
- **Efor:** `S` (SnowFX düzeltme) + `M` (kar birikimi & sarkıtlar) | **Öncelik:** `P0` (SnowFX hatası), `P1` (kar birikimi)
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. `SnowFX` koordinatları güncellendikten sonra Yatak Odası, Dede'nin Odası ve Ahır içinde kar tanesi görünmediğini kontrol et.
  2. Avluya çıkıp `Door_Yard` çevresinde rüzgârla savrulan tipinin okunabilirliğini doğrula.

---

### 4.3. Pencere Buğusu / Kırağısı ve Havada Toz Partikülleri

- **Mevcut durum (kanıtla):**
  - 5 pencerenin camı (`Props/Decor/Window/Glass`) tamamen opak siyah **`Window_Glass.mat`** (`col=#05080D`, `sm=0.90`, `base=NONE`, `norm=NONE`). Dışarıdaki kar yağışı ve Gece 3'teki pencere silüeti (`Figure_Window`) yarı saydam buzlu cam hissinden yoksun.
  - İç mekânda ocak ve gaz lambası çevresinde uçuşan toz/kül partikülleri yok (`ParticleSystem` listesinde yalnızca 5× `Snow` ve 1× `Breath`).
- **Ne yapılacak:**
  - **Buzlu / Buğulu Pencere Camı (`Window_FrostGlass.shadergraph` veya URP Lit Transparent):**
    - Kenarlarda yoğunlaşan soğuk kırağı/buğu maskesi (CC0 frost normal/roughness dokusu), ortada kısmen şeffaf görüş alanı (`Alpha = 0.25–0.65`, dışarıdaki mavi gece ışığını ve tipiyi geçirir, `Figure_Window` belirdiğinde ürkütücü silüet verir!).
    - `ColdSystem` veya `NightManager` gece numarasına bağlı olarak kırağı yoğunluğunu artır (Gece 1 hafif buğu → Gece 11/12 yoğun buz çiçeği).
  - **İç Mekân Toz & Ocak Külü Partikülleri (`IndoorDustFX`):**
    - Oturma Odası (ocak ışığında parlayan sıcak toz/kül tanecikleri, `maxParticles = 45`, çok düşük alpha `0.12`, yavaş yükselen türbülans) ve Bodrum (ağır nemli toz, `maxParticles = 30`).
- **Hangi dosya/asset:**
  - `Assets/_Project/Materials/Window_Glass.mat` + `Assets/_Project/Textures/Window_Frost_Mask.png` & `Window_Frost_Normal.png`
  - `Assets/_Project/Scenes/House_Blockout.unity` (`IndoorDustFX`)
- **Efor:** `M` | **Öncelik:** `P1`
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. Yeni `Window_Glass` materyali uygulandıktan sonra Oturma Odası penceresinden dışarıdaki kar yağışının ve Gece 3 silüetinin doğru seçildiğini Game View'da doğrula.

---

### 4.4. Doğu Anadolu Köy Evi Otantik Set Dressing

- **Mevcut durum (kanıtla):**
  - Ev planında (`Ev_Plani.md`) 8 oda + avlu var; büyük mobilyalar var ama duvarlar (koridor, oturma odası, mutfak), raf araları ve köşeler oldukça boş. Kapı kasası/pervazı ve duvar-zemin süpürgelikleri eksik.
- **Ne yapılacak:**
  - **Mimari çerçeveleme (en büyük gerçekçilik sıçraması):**
    - Tüm odalara ahşap **süpürgelik (baseboard)** ve **kapı pervazı (doorframe)** ekle (`dark_wood` materyali ile) — düz duvar-zemin birleşimindeki "blockout" görüntüsünü anında siler.
    - Tavan kirişlerinin (`Beam_*`) altına basit ahşap konsollar / destekler ekle.
  - **Anadolu köy evi mikro detayları (mevcut + CC0 küçük prop'lar):**
    - Oturma Odası: Sedir üstü yastıklar/kırlentler (dokusuz küp yerine yumuşak kenarlı model + kilim dokusu), duvar halısı, pencere kenarlarına hafif tül/basma perde, ocak yanında maşa/kürek ve metal kova (kül kovası), duvarda eski siyah-beyaz çerçeveli aile fotoğrafı (Hüsrev & Yusuf hikâyesine ön izleme).
    - Mutfak: Rafta kavanozlar (`Doc_PantryJars` hikâyesini görsel olarak destekler — "iki kişilik / tek kişilik etiketli kavanozlar"!), bakır sini, askıda kurutulmuş biber/sarımsak, çaydanlık.
    - Koridor: Sabit telefon altında dantel/bez örtü, duvar askısında eski yün palto ve şapka, yerde eski lastik çizmeler (üzerinde kar).
    - Kiler & Bodrum: Çuvallar (organik form + jüt dokusu), örümcek ağı şeffaf kartları (tavan köşelerinde), boş konserve/turşu kavanozları, bodrumda 40 duvar çiziği (`Doc_Scratches` ile uyumlu dekal).
- **Hangi dosya/asset:**
  - `Assets/_Project/Editor/PlayerAndPropsBuilder.Decor.cs`
  - `Assets/_Project/Editor/ModelDecorBuilder.cs`
  - `Assets/_Project/Scenes/House_Blockout.unity`
- **Efor:** `L` | **Öncelik:** `P2` (süpürgelik + kapı pervazı **P1**)
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. Süpürgelik ve kapı pervazları eklendikten sonra kapıların açılıp kapanırken pervazla çakışmadığını kontrol et.
  2. Yeni eklenen küçük prop'ların oyuncunun yürüme yolunu (koridor ve kapı geçişlerini) tıkamadığını kontrol et.

---

## 5. Yazılar, Tipografi ve UI Kalitesi

### 5.1. Font Kalitesi ve Türkçe Karakter Desteği (TMP)

- **Mevcut durum (kanıtla):**
  - `House_Blockout.unity` içindeki **33 `TMP_Text`** ve `MainMenu.unity` içindeki **17 `TMP_Text`** bileşeninin tamamı Unity'nin varsayılan **`LiberationSans SDF`** fontunu kullanıyor.
  - `LiberationSans SDF.asset`: `atlas = 512×512`, `mode = Dynamic`, `render = SDFAA_HINTED`. Doğrudan statik atlasta **`Ğ` ve `Ş` karakterleri EKSİK** (`missingTR_direct = [ĞŞ]`).
  - `TMP_Settings.fallbackFontAssets` sayısı **`0`**. Dinamik atlas çalışma anında kaynak fonttan çekmeye çalışsa da 512×512 atlas dar olduğu için uzun notlarda/dava defterinde glif taşması veya düşük çözünürlüklü bulanık harf riski var.
  - Steril sans-serif görünüm (LiberationSans) Anadolu folkloru ve 1985 köy defteri atmosferine uymuyor.
- **Ne yapılacak:**
  - **Ücretsiz, ticari kullanıma açık (SIL OFL — Google Fonts) 2'li tipografi sistemi kur** ve `Docs/Credits.md`'ye ekle:
    1. **Başlıklar, Ana Menü, Gece Kartları, Not Başlıkları, Sorgu (`Display / Serif`):** **Cormorant Garamond** (SemiBold/Bold) veya **EB Garamond** (SemiBold/Regular) — klasik, ürpertici, edebi, **kusursuz Türkçe karakter (`çğıöşüÇĞİÖŞÜâîû`)** desteği.
    2. **HUD, Ayarlar, Altyazılar, Dava Defteri & Not Gövdesi (`Body / Readable`):** **Source Sans 3** veya **Inter** (Regular/Medium) — küçük boyutlarda ve 1080p'de mükemmel okunabilirlik; not gövdesi için opsiyonel olarak **Spectral** veya **Lora** (serif okuma fontu, defter hissi verirken göz yormaz).
  - **TMP Font Asset üretim standartları:**
    - Atlas çözünürlüğü: **`2048×2048`** (`SDFAA`, `Sampling Point Size = 64–72`, `Padding = 8`).
    - `Atlas Population Mode = Static` (veya genişletilmiş Türkçe + Latin Extended-A + noktalama karakter seti önceden pişirilmiş `Dynamic` + `Fallback`).
    - Özel karakter seti: ASCII (`32-126`) + Türkçe (`çğıöşüÇĞİÖŞÜâîûÂÎÛ`) + tipografik noktalama (`—–…“”‘’°•·`).
    - `TMP_Settings` içine `Default Font Asset` olarak yeni gövde fontunu, `Fallback Font Assets` listesine de yedek fontu ekle.
- **Hangi dosya/asset:**
  - `Assets/_Project/Fonts/` (yeni TTF + SDF `.asset` dosyaları)
  - `Assets/TextMesh Pro/Resources/TMP Settings.asset`
  - `Assets/_Project/Editor/Phase2Builder.VfxAndUi.cs`, `Assets/_Project/Editor/Phase4Builder.cs`
  - `Assets/_Project/Scenes/House_Blockout.unity`, `Assets/_Project/Scenes/MainMenu.unity`
  - `Docs/Credits.md`
- **Efor:** `M` | **Öncelik:** `P0`
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. `Window → TextMeshPro → Font Asset Creator` penceresini aç.
  2. İndirilen `.ttf` fontu seç; `Sampling Point Size = 64`, `Padding = 8`, `Atlas Resolution = 2048 x 2048`, `Character Set = Custom Characters` seçip Türkçe + Latin karakter listesini yapıştır, **Generate Font Atlas** ve **Save** yap.
  3. `Assets/TextMesh Pro/Resources/TMP Settings.asset` içinde `Default Font Asset` ve `Fallback Font Assets` alanlarını yeni SDF fontlarla güncelle.
  4. Türkçe dilinde `Ğ, ğ, Ş, ş, İ, ı, Ç, ç, Ö, ö, Ü, ü` harflerinin Ana Menü, Ayarlar ve Defter'de keskin göründüğünü doğrula.

---

### 5.2. Menü, HUD, Not Okuyucu ve Dava Defteri Tipografisi / Okunabilirlik

- **Mevcut durum (kanıtla):**
  - **`Subtitle` (`HUD/Subtitle`):** `sizeDelta = (1500, 110)`, `pos = (0, 130)`, `fontSize = 30`, `col = #FFFFFFEB`, **`hasSelfBg = False`, `outlineW = 0.00`**. Parlak kar veya el feneri yansıması üstünde beyaz yazı kayboluyor.
  - **`PromptText` (`HUD/PromptText`):** `fontSize = 28`, `col = #FFFFFFD9`, arka plan yok, `outlineW = 0.00`.
  - **`NotePanel` (`HUD/NotePanel`):** Düz yarı saydam siyah (`#000000E0`) üstünde saf beyaz (`#FFFFFFFF`) metin, `Body` genişliği **`1200 px`**, `lineSpacing = 0.0`. 1200 px satır genişliği (~110+ karakter/satır) okuma ergonomisi sınırının (65–75 karakter) çok üstünde; kâğıt/defter hissi yok.
  - **`CaseJournal` (`HUD/CaseJournal/Panel`):** `Body` genişliği **`1500 px`**, `autoSize = True`, düz koyu zemin (`#0D0A09F0`), sekme göstergesi yok (hangi sekmede olunduğu sadece başlıktan anlaşılıyor).
  - **`PauseMenu` & `MainMenu`:** Düz dikdörtgen butonlar (`#1F1A1AD9`), kenarlık/çerçeve yok, Unity varsayılan beyaz slider (`UISprite`/`Knob` — koyu korku arayüzünde çiğ beyaz parlıyor!).
  - **`PhonePanel`:** Sabit telefon konuşması sırasında ekranın sağ alt köşesinde basit mavi kutu (`#080D14D1`).
- **Ne yapılacak:**
  - **Altyazı ve Sistem Mesajı Bandı (`HUD/Subtitle`):**
    - Arkasına yalnızca metin varken görünen yumuşak koyu bant (`#08090DCC`, alpha `0.78`, `ContentSizeFitter` + `HorizontalLayoutGroup` padding `24×12`) ekle.
    - TMP materyal preset'inde yumuşak `Underlay` gölge (`Offset Y = -0.6`, `Softness = 0.4`, siyah alpha `0.85`) ve ince `Outline = 0.12` ver.
    - Maksimum genişliği `1100 px` ile sınırla (en fazla 2 satır, göz takibi kolay).
  - **`PromptText` & `Crosshair`:**
    - `PromptText` materyaline `Underlay` gölge ekle + etkileşim tuşu `[E]` için sıcak kehribar vurgu (`<color=#E6B86A>[E]</color>`).
    - Etkileşilebilir nesneye bakıldığında `Crosshair` noktasını hafif büyüt/renklendir (`6 px` → `10 px`, kehribar ton).
  - **Not Okuyucu (`NotePanel`):**
    - Okuma genişliğini `1200 px` → **`820 px`** çek, `lineSpacing = 14`, `paragraphSpacing = 12`.
    - Arka planı saf siyah yerine hafif yaşlandırılmış koyu parşömen / koyu kâğıt kartı (`#191612F2`, ince `#5E524280` kenarlık, hafif kâğıt dokusu) + göz yormayan kırık beyaz/krem metin (`#E8E0D0`) yap; başlıkta yeni Serif font + ince ayırıcı çizgi kullan.
  - **Dava Defteri (`CaseJournal`):**
    - `Body` genişliğini `1500 px` → **`960 px`**, üst kısma 4 sekme göstergesi (`[1] Dedem` · `[2] Yusuf` · `[3] Sorgu` · `[4] Köy Kartları`) ekleyip aktif sekmeyi vurgula; uzun listeler için `ScrollRect` desteği ekle (`autoSize` ile metnin küçülüp okunmaz olmasını önle).
  - **Ana Menü & Ayarlar Görsel Cilası (`Phase4Builder` & `SettingsPanel`):**
    - Varsayılan beyaz Unity Slider renklerini koyu tema (`Background #1E1C1A`, `Fill #C87B3A` sıcak ocak turuncusu, `Handle #EAE2D3`) ile değiştir.
    - Butonlara ince `1px` çerçeve veya sol kenar vurgu çizgisi (`#C87B3A`) ekle; hover durumunda yumuşak renk/ölçek geçişi ver.
    - `MainMenu.unity` üzerindeki `Backdrop` opak `#080D17` paneli `MainMenuAtmosphere`'in 3D kar + sıcak pencere arka planını örtmemesi için yarı saydam sol-gradyan vignette olarak düzenle (mevcut `Phase4Builder.cs:179` tam opak panel koyuyor!).
- **Hangi dosya/asset:**
  - `Assets/_Project/Scenes/House_Blockout.unity` (`HUD`)
  - `Assets/_Project/Scenes/MainMenu.unity` (`Canvas`)
  - `Assets/_Project/Editor/Phase2Builder.VfxAndUi.cs`, `Assets/_Project/Editor/Phase4Builder.cs`
  - `Assets/_Project/Scripts/UI/HudMessages.cs`, `Assets/_Project/Scripts/UI/SettingsPanel.cs`, `Assets/_Project/Scripts/UI/CaseJournalUI.cs`, `Assets/_Project/Scripts/UI/InteractionPromptUI.cs`
- **Efor:** `M` | **Öncelik:** `P1` (Altyazı/Prompt okunabilirliği + Slider/MainMenu düzeltmesi **P0**)
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. `House_Blockout.unity` ve `MainMenu.unity` içinde 1920×1080 ve 1280×720 (16:9) ile 16:10 çözünürlüklerde Game View'da UI taşması olmadığını doğrula.
  2. Yeni TMP materyal preset'inde (`Underlay` + `Outline`) metinlerin hem karanlık bodrumda hem karlı avluda rahat okunduğunu kontrol et.

---

## 6. ALTYAZI DEĞİŞİKLİĞİ (KESİN KARAR)

> **Kesin Tasarım Kararı:**
> - Oyun **Türkçe** seslendirilmiştir (`Assets/_Project/Audio/Voice/tr/` altında 25 adet ElevenLabs TR ses dosyası var; İngilizce ses dosyası bulunmuyor).
> - **Türkçe dil seçildiğinde:** Seslendirilen repliklerin altyazısı **GÖSTERİLMEYECEK** (daha güçlü atmosfer ve sinematik gerilim; varsayılan davranış).
> - **İngilizce dil seçildiğinde:** İngilizce ses dosyası olmadığı için **Türkçe ses + İngilizce altyazı** otomatik olarak gösterilecek.
> - **Erişilebilirlik (Öneri):** İşitme güçlüğü çeken veya düşük sesle oynayan Türkçe oyuncular için Ayarlar menüsüne **`Altyazı: Açık / Kapalı`** seçeneği eklenecek (Türkçe'de varsayılan **Kapalı**; İngilizce'de çeviri gerektiğinden **Açık (Zorunlu)** veya kilitli bilgi gösterimli).

### 6.1. Mevcut Durum ve Kritik Kod Bulguları (Kanıtla)

1. **`LocalizedAudio.cs` (satır 51–58):**
   - `RequiresSubtitlesForTranslation` özelliği tanımlanmış ancak proje genelinde **0 kez çağrılıyor**!
   - **Gizli Hata:** `VoiceMode == "match"` iken `ActiveVoiceLocale`, İngilizce ses dosyası olmamasına rağmen `GameSettings.Language` (`"en"`) döndürüyor. Bu durumda `RequiresSubtitlesForTranslation` yanlışlıkla `false` döner ve İngilizce oyuncuya Türkçe ses çalınıp altyazı gizlenebilir!
2. **`GameSettings.cs` (satır 21–22, 70–81):**
   - `SubtitlesEnabled` ayarı yok.
   - `Language` varsayılanı şu an `"en"` (satır 72). Oyun Türkçe öncelikli olacaksa ilk açılışta `Application.systemLanguage == SystemLanguage.Turkish ? "tr" : "en"` veya doğrudan `"tr"` seçimi değerlendirilmeli (İsmail'in onayına bağlı).
   - `VoiceMode` (`"tr"` / `"match"`) seçeneği şu an İngilizce dublaj olmadığı için kullanıcıyı yanıltıyor.
3. **`HudMessages.cs` (satır 34–63):**
   - Tek bir `ShowSubtitle(string text, float seconds, bool urgent = false)` metodu hem **seslendirilen replikleri** (kapı sesi, telefon konuşması, kasetler) hem de **seslendirilmeyen sistem mesajlarını ve ipuçlarını** (tutorial, görev hedefi, kilit/tencere/sandık geri bildirimi, korku metinleri) aynı kanaldan basıyor!
4. **Seslendirilen vs. Seslendirilmeyen Tüm `ShowSubtitle` Çağrıları (Kod Taraması Kanıtı):**

| Kategori | Dosya ve Satır | İçerik / Durum | TR (Altyazı Kapalı) | EN (TR Ses) | TR (Altyazı Açık) |
|---|---|---|---|---|---|
| **A. Seslendirilen Replik** | `DoorVoiceSystem.cs:70` | Kapıdaki anne/dede replikleri (`Clip != null`, 6/6 TR ses mevcut) | **GİZLE** | **GÖSTER (EN)** | **GÖSTER (TR)** |
| **A. Seslendirilen Replik** | `PhoneSystem.cs:203` (`clip != null`) | Anne, Muhtar, Sahte Anne, Bilinmeyen arama (13/13 ses mevcut) | **GİZLE** | **GÖSTER (EN)** | **GÖSTER (TR)** |
| **A. Seslendirilen Replik** | `CassettePlayer.cs:91` | Hüsrev'in 3 kaseti (`TAPE_01..03`, 3/3 TR ses mevcut) | **GİZLE** | **GÖSTER (EN)** | **GÖSTER (TR)** |
| **A. Seslendirilen Soru** | `InterrogationSystem.cs:82` | Karakoncolos'un 3 final sorusu (`N12_QUESTION_KARAKONCOLOS_01..03`, 3/3 TR ses mevcut) | **GİZLE** *(detay 6.3'te)* | **GÖSTER (EN)** | **GÖSTER (TR)** |
| **B. Sessiz Oyuncu Repliği (`Clip == null`)** | `PhoneSystem.cs:203` (`fromPlayer == true`, `clip == null`) | **Deniz'in 3 telefon cevabı:** `N01_MOTHER_02`, `N01_CHECK_02`, `N01_CHECK_04` — **SES DOSYASI YOK!** | **GÖSTER** (sessiz replik!) | **GÖSTER (EN)** | **GÖSTER (TR)** |
| **C. Seslendirilmeyen Sistem / Oynanış Mesajları** | `TutorialHints.cs:64`, `NightManager.cs:80,98,116`, `OutdoorStalker.cs:150,196,207`, `ScareDirector.cs:192`, `DoorVoiceSystem.cs:61,95,138`, `PhoneSystem.cs:121,139,213`, `CassettePlayer.cs:57`, `CookingPot.cs:129`, `ItemDeposit.cs:59`, `CaseJournalUI.cs:66`, `CodeLockUI.cs:124,128` | İpuçları, görev hedefleri, `"Cevap verdin"`, `"Ses susar"`, `"Kuymak hazır"`, `"Kaset bulunamadı"`, `"Defter güncellendi"`, `"Şifre yanlış"`, korku anlatı satırları | **HER ZAMAN GÖSTER** | **HER ZAMAN GÖSTER** | **HER ZAMAN GÖSTER** |

> [!IMPORTANT]
> **Kritik Keşif (`Call_Mother_N01` ve `Call_Check_Mother`):** Deniz'in hikâye gereği seslendirmesi yoktur (`Zemheri_Hikaye.md`: "oyuncu sesi yok"). Telefondaki `N01_MOTHER_02`, `N01_CHECK_02` ve `N01_CHECK_04` satırlarında `FromPlayer = true` ve `Clip = null` olduğu doğrulandı. Eğer telefon altyazısı körü körüne kapatılırsa bu 3 satırda 3.5 saniye boyunca hem ses olmaz hem yazı olmaz! Bu nedenle altyazı gizleme kuralı **yalnızca gerçekten çalınan bir `AudioClip` varsa (`clip != null`)** uygulanmalıdır.

---

### 6.2. Dosya Bazlı Teknik Değişiklik Planı (8 Dosya + Yerelleştirme)

#### 1. `Assets/_Project/Scripts/Core/GameSettings.cs`
- **Ne yapılacak:**
  - Yeni kalıcı ayar ekle:
    - `private const string SubtitlesKey = "zemheri_subtitles";`
    - `public static bool SubtitlesEnabled` → `PlayerPrefs.GetInt(SubtitlesKey, 0) == 1` (**varsayılan `false` / Kapalı**). Setter `Notify()` tetikler.
  - `VoiceMode` davranışını netleştir: İngilizce dublaj dosyaları eklenene kadar `VoiceMode` fiilen daima `"tr"` (Otantik Türkçe) ses kullanır; `SettingsPanel`'de kafa karıştırmaması için `VoiceMode` gizlenebilir veya yalnızca gelecekte çoklu dil dublajı eklendiğinde görünür bırakılır.
  - (Opsiyonel karar) `Language` varsayılanını sistem diline göre `"tr"` / `"en"` (`Application.systemLanguage == SystemLanguage.Turkish ? "tr" : "en"`) veya proje kararına göre `"tr"` yap.

#### 2. `Assets/_Project/Scripts/Audio/LocalizedAudio.cs`
- **Ne yapılacak:**
  - Mevcut `Resolve(AudioClip defaultClip, LocalizedVoiceClip localized)` metoduna gerçekte hangi dilde klip çözümlendiğini döndüren aşırı yükleme ekle:
    - `public static AudioClip Resolve(AudioClip defaultClip, LocalizedVoiceClip localized, out string resolvedLocale)`
    - Eğer `localized` içinde aktif dilde gerçek bir `Clip != null` bulunursa `resolvedLocale = ActiveVoiceLocale`; bulunamaz ve `defaultClip` (Türkçe) dönerse **`resolvedLocale = AuthenticTurkish` (`"tr"`)** döner!
  - Merkezi karar metodu ekle:
    - `public static bool ShouldShowVoiceSubtitle(string resolvedLocale, bool hasAudioClip)`:
      1. `if (!hasAudioClip) return true;` *(Deniz'in sessiz telefon satırları veya eksik klip güvenliği — asla sessiz boşluk oluşmaz)*
      2. `bool needsTranslation = !string.Equals(resolvedLocale, GameSettings.Language, StringComparison.OrdinalIgnoreCase);`
      3. `if (needsTranslation) return true;` *(İngilizce arayüz + Türkçe ses → İngilizce altyazı ZORUNLU)*
      4. `return GameSettings.SubtitlesEnabled;` *(Türkçe arayüz + Türkçe ses → varsayılan KAPALI, erişilebilirlik için Ayarlar'dan açılabilir)*
  - `RequiresSubtitlesForTranslation` özelliğini de yeni gerçek klip kontrolüne uygun güncelle (veya `IsTranslationRequiredForDefaultTurkishVoice` olarak netleştir).
  - `DoorVoiceLine.ResolveClip(out string locale)`, `PhoneLine.ResolveClip(out string locale)`, `InterrogationQuestion.ResolveVoice(out string locale)` yardımcılarını ekle.

#### 3. `Assets/_Project/Scripts/UI/HudMessages.cs`
- **Ne yapılacak:**
  - Altyazı ile sistem mesajını mimari olarak ayır (geriye dönük uyumluluk korunarak):
    - **`ShowSystemMessage(string text, float seconds, bool urgent = false)`:** Seslendirilmeyen sistem/ipucu/durum mesajlarını her zaman gösterir (`ShowSubtitle` mevcut çağrıları bozmamak için doğrudan `ShowSystemMessage`'a yönlendirilebilir).
    - **`ShowVoiceSubtitle(string text, float seconds, string resolvedVoiceLocale, bool hasAudioClip)`:**
      - Önce `LocalizedAudio.ShouldShowVoiceSubtitle(resolvedVoiceLocale, hasAudioClip)` kontrol eder.
      - **`false` ise (Türkçe + ses var + Altyazı Kapalı):** Ekrana hiçbir şey yazmaz! **Önemli detay:** Konuşma süresince (`seconds`) `_urgentShowing` benzeri bir koruma (`SuppressHintsFor(seconds)`) uygular ki karakter konuşurken araya düşük öncelikli tutorial ipucu girmesin (mevcut satır 43'teki *"never talk over a spoken line with a hint"* davranışı bozulmasın!).
      - **`true` ise:** `urgent = true` ile altyazıyı koyu arka plan bandı eşliğinde gösterir.
    - Altyazı arka plan bandı (`_subtitleBackground`) varsa metin boşken gizle, metin doluyken göster.

#### 4. `Assets/_Project/Scripts/Horror/DoorVoiceSystem.cs`
- **Ne yapılacak:**
  - **Satır 68–71 (Seslendirilen kapı replikleri):**
    - `AudioClip clip = line.ResolveClip(out string voiceLocale);`
    - `_hud.ShowSubtitle(...)` yerine **`_hud.ShowVoiceSubtitle(Loc.T(_data.Speaker) + ": " + Loc.T(line.Text), dur, voiceLocale, clip != null);`** çağır.
  - **Satır 61 (`#sys.door_remembers`), Satır 95 (`_data.AnsweredSubtitle`), Satır 138 (`_data.ResolvedSubtitle`):**
    - Bunlar **seslendirilmeyen sistem/anlatı mesajlarıdır**; `ShowSystemMessage` (her zaman görünür) olarak kalır.

#### 5. `Assets/_Project/Scripts/Phone/PhoneSystem.cs`
- **Ne yapılacak:**
  - **Satır 200–204 (Telefon konuşması satırları):**
    - `AudioClip clip = line.ResolveClip(out string voiceLocale);`
    - `_hud.ShowSubtitle(...)` yerine **`_hud.ShowVoiceSubtitle(who + ": " + Loc.T(line.Text), seconds, voiceLocale, clip != null);`** çağır.
    - **Sonuç:**
      - Anne / Muhtar / Sahte Anne / Bilinmeyen arama (`clip != null`): TR'de altyazı **kapalı**, EN'de İngilizce altyazı **açık**!
      - Deniz'in kendi replikleri (`N01_MOTHER_02`, `N01_CHECK_02`, `N01_CHECK_04` — `clip == null`): `hasAudioClip == false` olduğu için **hem TR'de hem EN'de görünür** (sessiz boşluk yaşanmaz).
    - **Özel Not (`Call_Unknown_N11`):** `N11_UNKNOWN_01` ("Hatta yavaş bir nefes") ve `N11_UNKNOWN_02` ("Demir sürtünme sesi") konuşma değil ses efektidir (`Assets/_Project/Audio/Voice/tr/N11_UNKNOWN_01/02.mp3`). Bunlar da ses dosyasına sahip olduğu için TR'de sadece ürkütücü ses duyulur (altyazı korkuyu bozmaz!); erişilebilirlik (Altyazı Açık) modunda betimleyici metin görünür.
  - **Satır 121 (`#tut.phone`), Satır 139 (`call.MissedText`), Satır 213 (`#phone.check_hint`):**
    - Seslendirilmeyen sistem/ipucu mesajlarıdır → `ShowSystemMessage` ile her zaman görünür kalır.

#### 6. `Assets/_Project/Scripts/Interaction/CassettePlayer.cs`
- **Ne yapılacak:**
  - **Satır 87–92 (Hüsrev'in 3 ses kaseti `TAPE_01..03`):**
    - `AudioClip clip = LocalizedAudio.Resolve(baseClip, locClip, out string voiceLocale);`
    - `_hud.ShowSubtitle(subKey, duration, true)` yerine **`_hud.ShowVoiceSubtitle(subKey, duration, voiceLocale, clip != null);`** çağır.
    - **Not:** Kaset çalarken (TR'de altyazı kapalı olsa bile) oyuncunun teybin çalıştığını görsel olarak hissetmesi için teyp üzerinde küçük kırmızı/sıcak LED veya dönen makara animasyonu (veya `GetPrompt()` sırasında `Dinleniyor...`) eklemek UX'i güçlendirir.
  - **Satır 57 (`#ui.need_tapes`):**
    - Sistem mesajıdır → `ShowSystemMessage` ile her zaman görünür kalır.

#### 7. `Assets/_Project/Scripts/Puzzles/InterrogationSystem.cs`
- **Ne yapılacak:**
  - **Satır 81–84 (Final sorgusundaki 3 Karakoncolos sorusu):**
    - `AudioClip voiceClip = q.ResolveVoice(out string voiceLocale);`
    - `bool showQuestionText = LocalizedAudio.ShouldShowVoiceSubtitle(voiceLocale, voiceClip != null);`
    - **`_question.gameObject.SetActive(showQuestionText);`** (ve `showQuestionText` ise `_question.text = Loc.T(q.PromptKey);` değilse `string.Empty`).
    - **UX Güvencesi:** Türkçe'de Altyazı Kapalıyken oyuncu sadece Karakoncolos'un sesiyle soruyu duyar, ekranda yalnızca `_speaker` ("Kapıdaki") ve seçilebilir cevaplar görünür. Oyuncu soruyu kaçırırsa tekrar dinleyebilmesi için panel açıkken **`R` tuşuyla soruyu tekrar çalma** (`_hint` satırında `[R] Soruyu tekrar dinle` veya yalnızca ses bitince seçeneklerin aktifleşmesi) önerilir; bu sayede hem sinematik korku zirveye çıkar hem oynanış kilitlenmez.
  - **Satır 75 (`_hint` / `#karakoncolos.mystery_ack` + `#ui.choose`):**
    - Seslendirilmeyen kontrol ipucu / hikâye satırıdır → her zaman görünür.

#### 8. `Assets/_Project/Scripts/UI/SettingsPanel.cs` ve `Assets/_Project/Localization/Strings.txt`
- **Ne yapılacak:**
  - `SettingsPanel.BuildExtendedControlsIfNeeded()` içine **Altyazı** satırı ekle (`#settings.subtitles`):
    - **Türkçe seçiliyken:** Tıklanabilir `Açık` / `Kapalı` (`GameSettings.SubtitlesEnabled` — varsayılan `Kapalı`).
    - **İngilizce seçiliyken** (çeviri zorunlu olduğu için): Etiket **`On (Translation)`** (`#settings.subtitles_required`) gösterir; tıklandığında kullanıcıya çeviri nedeniyle zorunlu olduğu açıkça anlaşılır (veya alt tercih yine kaydedilip dil Türkçe'ye dönünce hatırlanır).
  - Mevcut `#settings.voice_language` (`Türkçe Ses + Altyazı` / `Metin Dili (Yedek TR)`) satırı, İngilizce dublaj olmadığı sürece oyuncuyu şaşırtmamak için gizlenir (veya sadece `HasAlternativeDubs` true olduğunda gösterilir).
  - `Strings.txt` içine yeni anahtarlar eklenir ve `Zemheri/Build/Localization Tables` çalıştırılır:
    - `settings.subtitles | Subtitles | Altyazı`
    - `settings.subtitles_required | On (Translation) | Açık (Çeviri)`
    - `ui.interrogation_replay | [R] Hear question again | [R] Soruyu tekrar dinle` *(opsiyonel)*

### 6.3. Özet Değişiklik Kartı (Bölüm 6)

- **Hangi dosya/asset:**
  - `Assets/_Project/Scripts/Core/GameSettings.cs`
  - `Assets/_Project/Scripts/Audio/LocalizedAudio.cs`
  - `Assets/_Project/Scripts/UI/HudMessages.cs`
  - `Assets/_Project/Scripts/Horror/DoorVoiceSystem.cs`
  - `Assets/_Project/Scripts/Phone/PhoneSystem.cs`
  - `Assets/_Project/Scripts/Interaction/CassettePlayer.cs`
  - `Assets/_Project/Scripts/Puzzles/InterrogationSystem.cs`
  - `Assets/_Project/Scripts/UI/SettingsPanel.cs`
  - `Assets/_Project/Scripts/Horror/DoorVoiceData.cs`, `PhoneCallData.cs`, `InterrogationData.cs` (`out string locale` yardımcıları)
  - `Assets/_Project/Localization/Strings.txt` → `Game_en.asset` / `Game_tr.asset`
- **Efor:** `M` | **Öncelik:** `P0`
- **İsmail'in Editor'de elle yapacağı adımlar:**
  1. Kodlar güncellendikten sonra `Zemheri → Build → Localization Tables` menüsünü çalıştır (`Strings.txt` değişikliklerinin String Table'lara işlenmesi için).
  2. Play Mode'da 3 senaryoyu test et:
     - **Türkçe + Altyazı Kapalı (varsayılan):** Gece 1 anne telefonu (anne sesi altyazısız, Deniz'in sessiz cevabı yazılı), kapıdaki anne sesi (altyazısız, `"Cevap verdin"` / `"Ses susar"` yazılı), kasetler (altyazısız), Gece 12 sorgusu (soru sadece sesli, cevap seçenekleri yazılı).
     - **İngilizce:** Türkçe ses çalarken tüm repliklerde İngilizce altyazının göründüğünü ve Ayarlar'da `Subtitles: On (Translation)` yazdığını doğrula.
     - **Türkçe + Ayarlar → Altyazı: Açık:** Tüm seslendirilen repliklerin Türkçe altyazıyla göründüğünü doğrula.

---

## 7. Aşamalı Uygulama Sırası (Yol Haritası)

Her faz kendi içinde test edilip onaylandıktan sonra bir sonraki faza geçilir (`CLAUDE.md` çalışma ilkesine uygun).

### Faz 0 — Hızlı Kazanımlar ve Kritik Hata Düzeltmeleri (**P0**, ~1 gün) — ✅ Tamamlandı
*En az eforla en büyük görsel + işlevsel sıçrama:*
1. ☑ **Altyazı değişikliği (Bölüm 6):** 8+ script + `Strings.txt` güncellemesi, erişilebilirlik ayarı (`Altyazı: Açık/Kapalı`; TR'de varsayılan Kapalı, EN'de zorunlu Açık; sessiz replikler ve sistem mesajları her zaman görünür), Localization Tables güncellendi, 3 senaryo çalışma zamanında doğrulandı.
2. ☑ **URP & Post-Processing hızlı düzeltme (Bölüm 2.1–2.2):** `PC_RPAsset` → `HDR Color Grading`, `Shadow Atlas = 2048`, `Cascades = 2`, `Shadow Distance = 38`, `SoftShadow = Medium`; `Mobile_RPAsset` → `AddShadows = On`, `Atlas = 512`; `Main Camera` → `Dithering = On`, `Stop NaN = On`; `Zemheri_PostFX` → `ColorFilter = #FFFFFF`, `Split Toning` (soğuk gölge / sıcak vurgu), `Lift Gamma Gain`, `Bloom HighQuality`, `FilmGrain = 0.18`, `ChromaticAberration = 0.02` (+ `TensionDirector` dinamik spike); `PC_Renderer` → SSAO `Intensity = 0.75, Radius = 0.45, Direct = 0.40` + `Decal` (Screen Space) Feature.
3. ☑ **`SnowFX` ölçek hatası düzeltmesi (Bölüm 4.2):** Evin içine ve ahıra kar yağmasının giderilmesi (`House_Blockout.unity` + `Phase2Builder.VfxAndUi.cs`).
4. ☑ **Diskteki 44 PBR Roughness haritasının paketlenmesi + 4 bozuk materyal + `Exterior_Spruce` GPU Instancing (Bölüm 3.2):** `PbrMaterialFixer.cs` ile 34 materyal `_MetallicGlossMap` ile paketlendi, 6 bozuk PolyHaven materyali düzeltildi, `Exterior_Spruce` GPU Instancing açıldı.

### Faz 1 — Işıklandırma, Gece Kontrastı ve Kahraman Işıklar (**P0**, ~1–1.5 gün) — ✅ Tamamlandı
*Korku oyununun atmosferini asıl kuran aşama:*
1. ☑ **Gece Skybox + `Trilight` Ambient + `MoonLight` Directional Light (Bölüm 1.2):** Prosedürel kış gecesi gökyüzü (`Sky_ZemheriNight.png` / `.mat` — Poly Haven HDRI önerisi `Indirme_Listesi.md`'ye eklenecek), `Trilight` ambient (`#121B2E`/`#0D1320`/`#06070A`), `Main Camera = Skybox`, `MoonLight` (`#6B8FCC`, `Mixed`, Soft Shadows), 5× `WindowGlow` (`#4A74D9`, `Baked`).
2. ☑ **Light Probes (Bodrum + Ahır dahil 89 prob) + 5 Baked Reflection Probe + Lightmap AO ayarları (Bölüm 1.3):** `LightingBuilder.cs` güncellendi, `Blockout` dahil `ReceiveGI.Lightmaps` açıldı, 5 Reflection Probe (`.exr`) pişirildi, `ZemheriLighting.lighting` AO=true + 16 texels/unit yapılandırıldı (son tam lightmap bake Faz 4 sonunda `BakeAsync` ile başlatılacak).
3. ☑ **Kahraman ışıklar (Bölüm 1.4):** `Flashlight_Cookie.png` + `FlashlightLens` emisyon senkronizasyonu (`Flashlight.cs`), `Ocak_Stove` kor mesh (`Ocak_Embers`) + `Ocak_FireFX` + `Ocak_SmokeFX` (`Stove.cs`), 3 gaz lambasına `OilLampFlicker.cs` eklendi.

### Faz 2 — Tipografi, Türkçe Font ve UI Okunabilirliği (**P0/P1**, ~1 gün) — ✅ Tamamlandı
*Oyunun "prototip" değil "yayın ürünü" gibi hissetmesini sağlayan aşama:*
1. ☑ **2'li TMP Font Sistemi (Bölüm 5.1):** Diskteki SIL OFL `Inter-Regular.ttf` ve `Inter-SemiBold.ttf` fontlarından `2048×2048` `SDFAA` (`Zemheri_Body_SDF.asset` + `Zemheri_Display_SDF.asset`) 125 glifle eksiksiz Türkçe karakter desteği (`çğıöşüÇĞİÖŞÜâîû`) üretildi, `TMP Settings.asset` varsayılan + fallback listesi güncellendi (opsiyonel Display Serif `Cormorant Garamond` `Indirme_Listesi.md`'ye eklendi).
2. ☑ **HUD & Okuyucu cilası (Bölüm 5.2):** `Zemheri_HUD_Underlay.mat` + `SubtitleBg` koyu bant (`HudMessages`), kehribar `[E]` vurgusu + dinamik `Crosshair` (`InteractionPromptUI`), `NotePanel` parşömen kart (`820 px`, `lineSpacing=14`), `CaseJournal` 4 sekmeli `TabBar` + `960 px` `ScrollRect`, koyu temalı Slider/Butonlar (`PauseMenu`, `SettingsPanel`, `MainMenu`) ve `MainMenu` yarı saydam `Backdrop` (3D arka plan görünürlüğü).

### Faz 3 — Kahraman Nesneler, Anadolu Dokuları ve Kalite Profilleri (**P0/P1**, ~2–3 gün) — ✅ Tamamlandı (İndirme gerektirenler `Indirme_Listesi.md`'ye aktarıldı)
*Primitive/gri kutu görüntüsünün kaldırılması ve kalite profillerinin kurulması:*
1. ☑ **Mevcut Poly Haven modellerinin etkileşimli kutulara giydirilmesi (Bölüm 3.2):** 12 etkileşimli/dekor primitive (`KuymakPot`, `BigPot`, `CopperPot0..2`, `Doorstep_Bowl`, `Chest_North`, `Crate_Yusuf`, `Barn_Crate`, `WallClock`, `Kitchen_Table`, `GF_Table`) mevcut CC0 Poly Haven FBX modelleriyle (collider/script bozulmadan) giydirildi; 10 düz renk materyal prosedürel Anadolu kilimi (`Kilim_Anatolian.png`), dökme demir (`CastIron_Grain.png`) ve mevcut ahşap/taş PBR haritalarıyla yükseltildi.
2. ⏭ **CC0 Doku indirme (Bölüm 3.3 — İndirme yapılmadı):** Tüm önerilen Poly Haven / ambientCG dokuları (kaynak URL, lisans, çözünürlük, kullanım yeri) `Docs/Design/Indirme_Listesi.md` dosyasına yazıldı.
3. ⏭ **5+1 Anadolu kahraman modeli (Blender MCP — Bölüm 3.3):** `Docs/Design/Indirme_Listesi.md` Bölüm 5'e detaylarıyla eklendi (sonraki Blender MCP oturumunda üretilecek).
4. ☑ **4 PC + 1 Mobil Kalite Profili ve AA ayarı (Bölüm 2.3):** `PC_Medium_RPAsset`, `PC_Ultra_RPAsset`, `PC_Medium_Renderer`, `PC_Ultra_Renderer` oluşturuldu; `QualitySettings` 5 seviyeye (`Mobile`, `Low`, `Medium`, `High` [PC varsayılan], `Ultra`) çıkarıldı; `GameSettings` otomatik AA eşleştirmesi + `SettingsPanel` yerelleştirilmiş kalite etiketleri bağlandı.

### Faz 4 — Çevresel Detaylar, Volumetrik Atmosfer ve Set Dressing (**P1/P2**, ~1.5–2 gün) — ✅ Tamamlandı
*Son cila ve yaşanmışlık katmanı:*
1. ☑ **URP `DecalProjector` geçişi + is/rutubet/ıslak eşik dekalleri (Bölüm 4.1):** Prosedürel `Decal_Soot.png`, `Decal_Damp.png`, `Decal_WetThreshold.png` + `Shader Graphs/Decal` materyalleri oluşturuldu; 8 adet `URP DecalProjector` (soba arkası/tavan isi, kiler/bodrum/dede odası rutubeti, ön/avlu kapısı ıslak eşik) sahneye yerleştirildi.
2. ☑ **Buzlu/buğulu pencere camları + iç mekân toz/kül partikülleri + pencere ışık hüzmeleri + avlu yer sisi + dinamik sis/kırağı (Bölüm 1.5, 4.3):** `Window_Glass.mat` buzlu yarı saydam cama yükseltildi (`Window_Frost_Mask.png` + `Window_Frost_Normal.png`), 4 pencereye `WindowShafts` ay ışığı hüzmesi, el fenerine `FlashlightBeam` volumetrik konisi, `YardFogFX`, `IndoorDustFX` (Oturma Odası & Bodrum) ve `AtmosphereZoneController.cs` eklendi.
3. ☑ **Geceye göre artan kar birikimi + buz sarkıtları (Bölüm 4.2):** 11 kar birikimi (`NightOnly` ile Gece 7 ve 11'de derinleşen tipi birikimi dahil) + 15 yarı saydam çatı buz sarkıtı eklendi.
4. ☑ **Süpürgelik, kapı pervazı ve Doğu Anadolu köy evi mikro set dressing (Bölüm 4.4):** 6 kapının tamamına koyu ahşap kapı pervazı (collider'sız, kapı hareketini engellemez), iç duvarlara ahşap süpürgelik, soba maşası ve çerçeveli sepya aile fotoğrafı eklendi.
5. ☑ **Son doğrulama ve pişirme:** Occlusion Culling pişirildi, `Docs/Credits.md` güncellendi, 0 Console hatası ile Play testi tamamlandı, `SaveSystem.NewGame()` çağrıldı ve nihai `Lightmapping.BakeAsync()` başlatıldı (1080p/60 FPS canlı Profiler ölçümü İsmail'in makinesinde yapılacak).

---

## Kontrol Özeti (Değişiklik Politikası)

- Bu plan kapsamında **hiçbir kod, sahne, prefab veya materyal değiştirilmedi**.
- Tüm tespitler `House_Blockout.unity`, `MainMenu.unity`, URP/PostFX asset'leri ve C# kaynak dosyalarının doğrudan incelenmesiyle kanıtlanmıştır.
- Bir sonraki adımda İsmail'in onaylayacağı fazdan (önerilen başlangıç: **Faz 0**) adım adım uygulamaya geçilebilir.
