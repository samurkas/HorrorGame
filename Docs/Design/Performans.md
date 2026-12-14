# ZEMHERİ — Performans, URP ve Mobil Optimizasyon Rehberi

> **Hedef:** Orta seviye PC'de kararlı **1080p / 60 FPS** ve ileride **Android** portunda termal kısıtlama olmadan akıcı oynanış.  
> Bu belge, kod/builder tarafında yapılan optimizasyonları ve Unity Editör'de `.asset` / `ProjectSettings` / `Packages` üzerinde elle yapılacak adımları tek yerde toplar.

---

## 1. Kod ve Builder Tarafında Yapılanlar (Hazır)

- **Çalışma Anı Işık ve Bodrum Ağaç Bütçesi (`RoomLightBudget.cs`):**
  - Oyun sahnesinde otomatik başlatılır; Ocak (`Stove`) ve El Feneri (`Flashlight`) dışındaki ikincil gerçek zamanlı ışıkları mesafeye (PC: 15.5 m, Mobil: 11.5 m) ve kat ayrımına (bodrum/zemin) göre dinamik kapatıp açar.
  - `ScareDirector` tarafından elektrik kesintisinde söndürülen ışıklara müdahale etmez.
  - Oyuncu bodrumdayken (`y < -1.1`) dış mekândaki 90 ladin ağacını çizimden çıkarır.
- **Builder Gölge & Occlusion Hazırlığı (`LightingBuilder.cs`):**
  - Ev duvarları, çatı ve ek bina `OccluderStatic + OccludeeStatic + BatchingStatic` olarak işaretlenir; dış ağaçlar yalnızca `OccludeeStatic + BatchingStatic` alır.
  - Sabit ışıklar (`PorchLight`, `Barn_Lamp`) `Baked`, yalnızca kahraman ışıklar (Ocak + El Feneri) gerçek zamanlı gölgeli bırakılır; diğer oda dolgu ışıklarının gerçek zamanlı gölgeleri kapatılır.
  - Tek tıkla Occlusion Culling pişirmek için `Zemheri/Build/Bake Occlusion Culling` menüsü eklendi.
- **Dış Mekân Ağaçları (`Phase5Builder.cs`):**
  - `Exterior_Spruce` malzemesinde **GPU Instancing** (`enableInstancing = true`) açıldı.
  - 90 ladin ağacına `LODGroup` (%4 ekran yüksekliği altında culling) eklendi.

---

## 2. Unity Editör'de Elle Yapılacak Asset ve Proje Ayarları

Aşağıdaki adımlar `.asset` / `ProjectSettings` / `Packages/manifest.json` dosyalarını etkilediği için Unity Editör üzerinden uygulanmalıdır:

### A. `Assets/Settings/PC_RPAsset.asset` (URP PC Profili)
1. Inspector'da `PC_RPAsset` dosyasını açın.
2. **Lighting → Additional Lights → Shadow Atlas Resolution:** `4096` → **`2048`** yapın.
3. **Shadows → Cascade Count:** `4` → **`2`** (kapalı köy evi + kısa sis mesafesi için 2 kaskad yeterlidir).
4. **Shadows → Soft Shadows Quality:** `High (3)` → **`Medium (2)`**.
5. **Shadows → Max Distance:** Sis görüş mesafesine uygun olarak **`35`–`45` m** aralığına çekin.

### B. `Assets/Settings/Mobile_RPAsset.asset` (URP Mobil Profili)
1. Mevcut durumda `Additional Lights → Cast Shadows` kapalı (`0`) olduğundan mobilde el feneri duvarlardan ışık sızdırabilir.
2. **Önerilen çözüm:**
   - `Additional Lights → Cast Shadows` seçeneğini açın ve **Shadow Atlas Resolution = `512`** seçin (sadece el feneri + ocak gölge atar; `RoomLightBudget` mobilde diğer tüm ışıklardan gölgeyi otomatik kapatır).
   - Alternatif (en düşük GPU maliyeti): `Additional Lights` gölgesini kapalı tutup el fenerine dar açılı bir **Spot Light Cookie** ve kısa menzil (`10–12 m`) verin.
3. **Per Object Limit:** `4` (varsayılan) — `RoomLightBudget` uzak oda ışıklarını kapatarak 4 ışık taşmasını önler.

### C. `ProjectSettings/QualitySettings.asset`
1. **Edit → Project Settings → Quality** altında `High` (PC), `Medium` (Orta PC) ve `Mobile` seviyelerini kontrol edin.
2. **Texture Quality:** Full Res (PC), Half Res (Mobile).
3. **VSync Count:** Oyun içi `SettingsPanel` üzerinden kullanıcı tarafından yönetilir (`GameSettings.VSync` ve `FpsLimit`).

### D. Occlusion Culling ve Işık Pişirme (Sahne Açıkken)
1. `House_Blockout.unity` sahnesini açın.
2. Menüden **`Zemheri → Build → Baked Lighting + Light Probes`** çalıştırın ve pişirme bitince sahneyi kaydedin.
3. Menüden **`Zemheri → Build → Bake Occlusion Culling`** çalıştırın (içerideyken 90 dış ağacın hiç çizilmediğini `Window → Rendering → Occlusion Culling → Visualization` ile doğrulayın).

### E. Kullanılmayan Paket ve Asset Temizliği
1. **Window → Package Manager** üzerinden projede kullanılmayan şu paket/modülleri kaldırabilirsiniz (build boyutunu ve açılış süresini düşürür):
   - `com.unity.ai.inference` (2.6.1) — çalışma anında kullanılmıyor
   - `com.unity.ai.assistant` (2.23.0-pre.1) — kullanılmıyorsa
   - Built-in modüllerden: `XR`, `Vehicles`, `Terrain`, `Terrain Physics`, `Physics 2D`, `Tilemap`, `Sprite Mask`, `Cloth`, `Wind`, `Video`
2. **Kullanılmayan Poly Haven modelleri (`Docs/Credits.md` kontrolü):**
   - `WoodenChair_01` ve `wooden_barrels_01` sahnede kullanılmıyorsa yedekleyip projeden çıkarabilir ve `Docs/Credits.md` listesinden güncelleyebilirsiniz.

---

## 3. Profil ve Doğrulama Kontrol Listesi
- [ ] **Window → Analysis → Profiler** ile 1080p PC build'de tüm odalarda ve avluda ≥60 FPS (kare süresi ≤16.6 ms).
- [ ] İçerideyken (oturma odası/mutfak/bodrum) Rendering istatistiklerinde dış ağaçların Occlusion/RoomLightBudget ile elendiğini doğrula.
- [ ] Uzun oturumda (20+ dk) `Memory Profiler` ile `AudioClip` sayısının sabit kaldığını doğrula (`ProceduralAudio` önbelleği).
- [ ] Android hedef cihazda 15 dk oynanışta termal kısıtlama (`AdaptivePerformance`) ve ≥30–60 FPS kararlılığını ölç.
