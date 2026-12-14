# ZEMHERİ — Harici Asset İndirme ve Blender Model Listesi

> Bu belge, `Plan_Gorsel_Kalite.md` (Faz 1–4) kapsamında önerilen ancak **henüz diskte bulunmayan** harici CC0 / SIL OFL asset'lerin listesini tutar.
> **Kural:** Aşağıdaki asset'lerin tamamı ticari kullanıma uygun **CC0** veya **SIL OFL** lisanslıdır (`CLAUDE.md` lisans politikasına tam uyumlu).
> İndirme sonrası her asset `Assets/ThirdParty/<Kaynak>/<asset_adi>/` altına yerleştirilmeli, yeni URP materyalleri `Assets/_Project/Materials/` altında oluşturulmalı ve `Docs/Credits.md` güncellenmelidir.

---

## 1. Gece Gökyüzü HDRI (Faz 1 — Opsiyonel Yükseltme)

*(Mevcut durumda `Assets/_Project/Textures/Sky_ZemheriNight.png` prosedürel kış gecesi gökyüzü aktiftir; aşağıdaki CC0 HDRI indirildiğinde `Sky_ZemheriNight.mat` içine doğrudan atanabilir.)*

| Asset Adı | Kaynak URL | Lisans | Çözünürlük | Kullanılacağı Yer |
|---|---|---|---|---|
| `kloppenheim_02_puresky` | https://polyhaven.com/a/kloppenheim_02_puresky | CC0 | 2K EXR | `Assets/_Project/Materials/Sky_ZemheriNight.mat` (Alternatif 1 — açık gece gökyüzü) |
| `dikhololo_night` | https://polyhaven.com/a/dikhololo_night | CC0 | 2K EXR | `Assets/_Project/Materials/Sky_ZemheriNight.mat` (Alternatif 2 — yıldızlı karanlık gece) |
| `moonless_golf` | https://polyhaven.com/a/moonless_golf | CC0 | 2K EXR | `Assets/_Project/Materials/Sky_ZemheriNight.mat` (Alternatif 3 — koyu mavi gece) |

---

## 2. Tipografi — Display Serif Font (Faz 2 — Opsiyonel Yükseltme)

*(Mevcut durumda Unity paketinden gelen SIL OFL `Inter-Regular` + `Inter-SemiBold` 2048×2048 SDFAA TMP fontları tüm Türkçe karakterlerle aktiftir. Başlıklar ve not okuyucu için edebi serif hissi istenirse aşağıdaki SIL OFL font eklenebilir.)*

| Asset Adı | Kaynak URL | Lisans | Format | Kullanılacağı Yer |
|---|---|---|---|---|
| `Cormorant Garamond` (SemiBold / Bold) | https://fonts.google.com/specimen/Cormorant+Garamond | SIL OFL | TTF (`2048×2048` TMP SDF) | `Assets/_Project/Fonts/Zemheri_Display_SDF.asset` (Ana Menü başlığı, Gece Kartları, Not/Defter başlıkları) |
| `Spectral` (Regular / Medium) *(opsiyonel)* | https://fonts.google.com/specimen/Spectral | SIL OFL | TTF (`2048×2048` TMP SDF) | `HUD/NotePanel/Body` (eski defter / kitap okuma hissi) |

---

## 3. Doğu Anadolu Köy Evi PBR Dokuları (Faz 3 — Poly Haven & ambientCG)

| Kategori | Asset Adı | Kaynak URL | Lisans | Çözünürlük | Kullanılacağı Yer / Materyal |
|---|---|---|---|---|---|
| **Kilim / Kumaş** | `fabric_pattern_07` | https://polyhaven.com/a/fabric_pattern_07 | CC0 | 2K (Diff/Nor/Rough) | `Rug_Red.mat`, `Rug_Cream.mat`, `Rug_Dark.mat` (Oturma Odası & Koridor kilimleri) |
| **Kilim / Kumaş** | `Fabric026` (alternatif dokuma kilim) | https://ambientcg.com/view?id=Fabric026 | CC0 | 2K PBR | `Rug_Outer/Mid/Inner`, `Runner` |
| **Yün / Battaniye** | `Fabric030` | https://ambientcg.com/view?id=Fabric030 | CC0 | 2K PBR | `Cloth_Blue.mat`, `Cloth_Wool.mat` (`Sedir_Cushion`, `Blanket`, `GF_Blanket`, `Pillow`) |
| **Kaba Çuval / Jüt** | `Fabric048` | https://ambientcg.com/view?id=Fabric048 | CC0 | 2K PBR | `Sack.mat` (`Sack_A`, `Sack_B` — Kiler & Ahır) |
| **Dökme Demir (Soba)** | `cast_iron_02` | https://polyhaven.com/a/cast_iron_02 | CC0 | 2K PBR | `Blockout_Stove.mat` (`Ocak_Stove`, `StovePipe`) |
| **İsli Sac / Metal (Alternatif)** | `Metal046A` | https://ambientcg.com/view?id=Metal046A | CC0 | 2K PBR | `Ocak_Stove` dökme demir alternatifi |
| **Dövme Bakır** | `Metal040` | https://ambientcg.com/view?id=Metal040 | CC0 | 2K PBR | `Copper.mat`, `Pot_Copper.mat` (`BigPot`, `CopperPot`, bakır kaplar) |
| **Paslı Dövme Demir** | `rusty_metal_02` | https://polyhaven.com/a/rusty_metal_02 | CC0 | 2K PBR | `Blockout_Comb.mat`, `Blockout_Key.mat` (`Pickup_WoolComb`, `Pickup_PantryKey`, kapı menteşeleri) |
| **Odun Kabuğu** | `bark_brown_02` | https://polyhaven.com/a/bark_brown_02 | CC0 | 2K PBR | `Wood_Log.mat`, `Yard_Wood.mat` (`Pickup_Wood_*`, `Log_*`, `WoodPile`) |
| **Kuru Köy Taşı (Kuyu & Temel)** | `stone_wall` | https://polyhaven.com/a/stone_wall | CC0 | 2K PBR | `Yard_Stone.mat` (`Well_Base`, ev dış temel eteği) |
| **Nemli Bodrum Taşı** | `Rock035` | https://ambientcg.com/view?id=Rock035 | CC0 | 2K PBR | Bodrum duvarları (`Cellar_Wall*`, `Cellar_Floor`) |
| **Kerpiç / Çatlak Sıva** | `plaster_grey_04` | https://polyhaven.com/a/plaster_grey_04 | CC0 | 2K PBR | Ev dış cephe ve kiler/bodrum sıva çeşitlendirmesi |
| **Saman (Ahır)** | `Straw001` | https://ambientcg.com/view?id=Straw001 | CC0 | 2K PBR | `Hay.mat` (`Hay_1..3` — Ahır saman balyaları) |
| **Eski Defter Kâğıdı** | `Paper004` | https://ambientcg.com/view?id=Paper004 | CC0 | 2K PBR | `Blockout_Paper.mat` (`Note_*`, `Doc_*`, `HUD/NotePanel` kart dokusu) |

---

## 4. Çevresel Dekal ve Kırağı Dokuları (Faz 4 — Opsiyonel Yükseltme)

*(Mevcut durumda `Assets/_Project/Textures/Decals/` ve `Assets/_Project/Textures/Window_Frost_*.png` prosedürel 512×512 dokular aktiftir; istenirse aşağıdaki yüksek çözünürlüklü CC0 taramalarla değiştirilebilir.)*

| Kategori | Asset Adı | Kaynak URL | Lisans | Çözünürlük | Kullanılacağı Yer |
|---|---|---|---|---|---|
| **Rutubet / Akıntı Lekesi** | `Leaking001` / `Leaking004` | https://ambientcg.com/view?id=Leaking004 | CC0 | 2K PNG | `Decal_Damp_*` (Kiler, Bodrum, Dede Odası duvar/tavan köşeleri) |
| **İs / Kir Lekesi** | `Grime001` / `Dirt002` | https://ambientcg.com/view?id=Dirt002 | CC0 | 2K PNG | `Decal_Soot_Stove` (Ocak arkası duvar ve baca çevresi) |
| **Buz / Kırağı Normal** | `Ice003` | https://ambientcg.com/view?id=Ice003 | CC0 | 2K PBR | `Window_Glass.mat` (5 pencere camı kırağı normal & roughness katmanı) |

---

## 5. Özel Anadolu Kahraman Modelleri (Faz 3 — Blender MCP ile Üretilecek)

Poly Haven'da birebir karşılığı bulunmayan 6 Anadolu köy evi kahraman nesnesi (Blender MCP ile düşük poligon ~1.5K–3K üçgen olarak modellenip `Assets/_Project/Models/` altına FBX aktarılacak):

| Hedef FBX Dosyası | Sahne Nesnesi | Önerilen Poligon | Kullanılacak Materyal |
|---|---|---|---|
| `Assets/_Project/Models/Stove_Kuzine.fbx` | `Ocak_Stove` + `StovePipe` | ~2.500 üçgen | `Blockout_Stove.mat` (dökme demir) + `Stove_Embers.mat` |
| `Assets/_Project/Models/RotaryPhone.fbx` | `Landline` (`PhoneBody`, `Dial`, `Handset`) | ~1.800 üçgen | `Landline_Bakelite.mat`, `Landline_Brass.mat` |
| `Assets/_Project/Models/WoolComb.fbx` | `Pickup_WoolComb`, `Pickup_Comb_*` | ~900 üçgen | `Blockout_Comb.mat` (paslı dövme demir + ahşap sap) |
| `Assets/_Project/Models/Flashlight_Retro.fbx` | `Player/.../Hand_R/LightMount/Flashlight*` | ~1.500 üçgen | `Hands_Flashlight.mat`, `Hands_FlashlightLens.mat` |
| `Assets/_Project/Models/TapeRecorder.fbx` | `TapeRecorder`, `Tape1..3` | ~1.600 üçgen | `Mystery_Tape.mat` |
| `Assets/_Project/Models/VillageDoor.fbx` | `Door_Front`, `Door_Yard`, `Door_Barn`, oda kapıları | ~1.200 üçgen | `Blockout_Door.mat` (panelli ahşap + demir sürgü/menteşe) |
