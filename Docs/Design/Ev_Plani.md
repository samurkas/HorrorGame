# ZEMHERİ — Ev ve Oda Planı (House & Room Plan)

> Bu belge Kardere'nin birkaç kilometre üstündeki tek katlı (+ kapalı tavan arası/dam ve ahır altı bodrumlu) köy evinin mevcut sahne düzenini (`Assets/_Project/Scenes/House_Blockout.unity`), oda adlarını (TR / EN), ilgili script'leri ve `Docs/Lore/Zemheri_Hikaye.md` (v1.0) içindeki hikâye bağlantılarını özetler.
> Koordinatlar `HouseBlockoutBuilder` temel ölçeğindedir; `HouseScaler` sahneyi `HouseRoot` altında **1.25×** ölçekler.

## Kat Planı (Kuzey = +Z, Doğu = +X)

```text
                      Kuzey (+Z, z = 11)
        +-------------------+---------------+------------------+
        |   Yatak Odası     |     Kiler     |  Dede'nin Odası  |
        |    (Bedroom)      |   (Pantry)    |  (Grandfather)   |
        |   x: 0..5         |   x: 5..8.5   |   x: 8.5..12     |
        |   z: 7..11        |   z: 7..11    |   z: 7..11       |
        +--------[Door]-----+----[Locked]---+------[Door]------+
        |                   Koridor (Corridor)                 |  z = 7
Avlu  [Door_Yard]           x: 0..12, z: 5..7                  |
(Yard)  |                 [Landline @ (6, 5.35)]               |
x<0     +--------[Geçiş]----+---------------+-----[Geçiş]------+  z = 5
        |  Oturma Odası     |             Mutfak               |
        |  (Living Room)    |           (Kitchen)              |
        |  x: 0..6, z: 0..5 |        x: 6..12, z: 0..5         |
        |  [Ocak @ 0.55,2.5][Geçiş]  [Table/Cabinet/CombChest] |
        +-----[Door_Front]--+---------------+----[Door_Barn]---+  z = 0
                            |          Ahır (Barn)             |
                            |       x: 6..12, z: -5..0         |
                            |  [Altında: Bodrum / Cellar y=-2.7|
                            +----------------------------------+  z = -5
```

## Oda ve Mekân Tablosu

| Oda (TR / EN) | Alan (temel m) | Kapı / Işık / Reverb / Anchor | Başlıca Nesneler | İlgili Script'ler | Hikâye ve Gece Bağlantısı |
|---|---|---|---|---|---|
| **Oturma Odası / Giriş** (`Living Room`) | `x: 0..6`, `z: 0..5` | `Door_Front` (kilitli, Gece 12'de açılır); `Ocak_Light`; `Reverb_Living`; `Door_Front`, `Ceiling_Living`, `Figure_Window`, `Figure_Door` | `Ocak_Stove`, `WoodPile`, `WallClock` (şifre `0300`), `KuymakPot` (Gece 7), `Doorstep_Bowl` (Gece 7), kilim, sedir | `Stove`, `ColdSystem`, `Door`, `DoorVoiceSystem`, `CookingPot`, `ItemDeposit`, `CodeLock`, `InterrogationSystem`, `ScareDirector` | Oyuncu başlangıç noktası ve tek ısı merkezi. Gece 1 anne sesi ("kapıyı açma/cevap verme"); Gece 3 pencere silüeti; Gece 7 kuymak pişirme/eşiği ve dede sesi; Gece 12 kapının açılması ve final sorgusu. |
| **Mutfak** (`Kitchen`) | `x: 6..12`, `z: 0..5` | `Door_Barn` (Ahır'a açılır); `Kitchen_Light` (`LightGroup: Kitchen`); `Reverb_Kitchen`; `Kitchen` | `Kitchen_Table` (`Note_Journal_01`, `Note_Journal_03`, pilli `TapeRecorder`, `PhotoPiece1`), `Cabinet`/`Drawer` (`Pickup_PantryKey`, `Doc_Calendar1985`), `CombChest` (Gece 3), bakır kaplar | `Drawer`, `PickupItem`, `NoteInteractable`, `CassettePlayer`, `ItemDeposit`, `NightOnly`, `ScareDirector` | Gece 1'de dedenin ilk defter sayfaları, 1985 takvimi ve çekmecedeki Kiler Anahtarı. Gece 3'te evde kalan 4 sağlam demir yün tarağının kilitlendiği sandık (`combs_locked`) ve pilli el teybi (`TAPE_01..03`). Gece 7'de elektrik kesintisi (`Kitchen` ışık grubu söner) ve fotoğraf parçası 1. |
| **Koridor** (`Corridor`) | `x: 0..12`, `z: 5..7` | `Door_Yard` (`x=0, z=6`, demir eşik korumalı arka çıkış); `Reverb_Corridor` | `Landline` bakır hatlı sabit telefon (`x=6, z=5.35`), `Mirror_Cache` (çatlak ayna, şifre `1401` → `Note_MirrorSecret`), yolluk, duvar izleri | `PhoneSystem`, `PhoneUI`, `Door`, `CodeLock`, `TensionDirector` | Tüm odaları ve avlu çıkışını bağlayan eksen. Sabit telefon görüşmeleri burada yapılır: Gece 1 anne + kapı kontrol araması, Gece 3 muhtar, Gece 7 (dış hat kesikken) sahte anne araması, Gece 11 bilinmeyen arama. Gece 1+'da çatlak ayna bölmesi açılır. |
| **Yatak Odası** (`Bedroom`) | `x: 0..5`, `z: 7..11` | `Door_Bedroom` (`x=2.5, z=7`); `OilLamp_Light_B` (`LightGroup: Bedroom`); `Reverb_Bedroom`; `Bedroom` | `Bed_Bedroom`, `Wardrobe`, komodin + gaz lambası, `Pickup_Comb_Bedroom` (Gece 3), `Note_Journal_02`, `Note_Torn_03`, `Doc_Envelope`, `Doc_MotherLetter`, `Tape1` | `Door`, `NoteInteractable`, `PickupItem`, `NightOnly`, `ScareDirector` | Gece 1 gıcırtı ve kapı sesine cevap verilirse kapı çarpması (`N01_AFTER_ANSWER`). Gece 3 yün tarağı, defter 2, Annemin Mektubu ve Kaset 1; Gece 7 yırtık sayfa 3. |
| **Kiler** (`Pantry`) | `x: 5..8.5`, `z: 7..11` | `Door_Pantry` (`x=6.75, z=7`, `Item_PantryKey` ile açılır); `Reverb_Pantry`; `Pantry`, `Zone_Pantry` | `Shelf_Low`, `Shelf_High`, `Pickup_WoolComb` (Gece 3), `IronBox_Pantry` (şifre `0740` → `Note_YusufNameTag`), `Doc_WallMarks`, `Doc_PantryJars`, Gece 7 kuymak malzemeleri (`CornFlour`, `Butter`, `Cheese`), `Note_Torn_04`, `Doc_Ledger`, `Doc_Doctor` | `Door`, `ScareZone`, `PickupItem`, `CodeLock`, `NoteInteractable`, `NightOnly`, `ScareDirector` | Kilitli erzak odası. Gece 1'de ilk bölge korkusu (`N01_PANTRY_SCRATCH`) ve ilk bebek ağlaması (`N01_BABY`). Gece 3 yün tarağı, Kiler Kavanozları (`Doc_PantryJars`) ve kiler demir kutusu (`0740`); Gece 7 kuymak malzemeleri, doktor raporu (`14 Ocak 1985`) ve yırtık sayfa 4. |
| **Dede'nin Odası (Kuzeydoğu)** (`Grandfather`) | `x: 8.5..12`, `z: 7..11` | `Door_Grandfather` (`x=10.25, z=7`); `GasLamp_Light` (`LightGroup: Grandfather`); `Reverb_Grandfather`; `Grandfather` | `Bed_Grandfather`, `GF_Table` + gaz lambası, `Chest` (`Drawer` kapak — `Note_TornPage_01`), `Chest_North` (`CodeLock` şifre `1985` → çocuk çizimi, 1984 tarak makbuzu, `PhotoPiece2`), `Note_Torn_02`, `Tape2`, ritüel çemberi izi | `Door`, `Drawer`, `CodeLock`, `NoteInteractable`, `NightOnly`, `ScareDirector` | Hüsrev'in kuzeydoğu odası. Gece 1 yırtık sayfa 1; Yusuf'un kaybolduğu yıl (`1985`) ile açılan şifreli sandık; Gece 7 yırtık sayfa 2, Kaset 2 ve dede sesi tepkisi (`N07_AFTER_ANSWER`). |
| **Ahır** (`Barn`) | `x: 6..12`, `z: -5..0` | `Door_Barn` (`x=11, z=0`); `Barn_Lamp`; `Indoor_Annex`; `Barn` | Saman balyaları, yemlik, bölme, `Pickup_Comb_Barn1`, `Pickup_Comb_Barn2` (Gece 3), `Cellar_Boards` (Gece 0–10 arası bodrum kapağını kapatır) | `Door`, `PickupItem`, `NightOnly`, `IndoorVolume`, `ScareDirector` | Gece 3'te iki demir tarağın bulunduğu alan (`N03_BABY`, `N03_BARN_THUMP`). Gece 11'de tahtalar kalkar ve Bodrum rampası açılır (`N11_TRAPDOOR`). |
| **Bodrum** (`Cellar`) | `x: 6..12`, `z: -5..0`, `y: -2.7..0` | `Cellar_Ramp` (Ahır zemininden iner, Gece 11+); `CellarLamp`; `Indoor_Annex`; `Cellar` | `Crate_Yusuf`, `Yusuf_Coat`, `Note_Confession` (`clue_name`), `Note_Photo` (`clue_from`), `Note_Record` (`clue_to`, `16 Ocak 1985`), `Doc_Scratches`, `Doc_GraveMap`, `Tape3`, `PhotoPiece3`, `Cellar_Lockbox` (şifre `4085` → `Note_LastWill`) | `NoteInteractable`, `CodeLock`, `NightOnly`, `GameFlags`, `FlagCombiner`, `InterrogationSystem`, `ScareDirector` | Gece 11'in ("Yusuf") kalbi: Hüsrev'in kırk yıllık sırrı, 2 günlük tarih kayması ve Bodrum Kasası (`4085`) çözülür; Gece 12 final sorgusunun kanıt bayrakları toplanır. |
| **Avlu ve Dış Mekân** (`Yard / Exterior`) | `x: -6..18`, `z: -9..16` (görünmez çit sınırı) | `Door_Yard` (`x=0, z=6`); `PorchLight`; `Indoor_House` / `Indoor_Annex` dışı | Odun yığını + 5× `Pickup_YardWood`, Kuyu (`x=-3.5, z=1.5`) + `Doc_Well` (Gece 3+), kar ayak izleri (`Trail_N3/N7/N11`), `SnowFX`, `Figure_Stalker` | `ColdSystem`, `IndoorVolume`, `HealthBarUI`, `OutdoorStalker`, `PickupItem`, `NoteInteractable`, `NightOnly`, `TensionDirector` | Ölümcül soğuk (~60–70 sn) nedeniyle kısa ve riskli odun toplama çıkışları. Her gece kapıya yaklaşan kar izleri, kuyu notu (ses yankısı ipucu) ve dışarıda takip eden silüet (`OutdoorStalker`). |

## Builder Yerleşim Yüzeyi Eşleştirmesi (`MysteryBuilder`)

`Assets/_Project/Editor/MysteryBuilder.cs` içindeki beş yüzey sabiti, Köy Kartları (`VillageCards`), belgeler ve kasetlerin bırakıldığı masaları/rafları temsil eder:

| Sabit Adı | Temel Konum `(x, z)` | Sahnedeki Gerçek Oda / Mobilya |
|---|---|---|
| `Kitchen` | `(9.4, 2.25)` | Mutfak masası (`Kitchen_Table`) — kasetçalar, fotoğraf parçası 1, kartlar |
| `Grandfather` | `(2.4, 10.4)` | Yatak Odası komodin yüzeyi (Gece 3+ notlar, `Doc_Envelope`, `Doc_MotherLetter`, `Tape1`, kartlar) |
| `Pantry` | `(8.2, 10.2)` | Kiler raf yüzeyi (`Shelf_Low` / `Shelf_High`) — `Doc_Ledger`, `Doc_PantryJars`, `Doc_Doctor`, kartlar |
| `Shelf` | `(11.2, 8.8)` | Dede'nin Odası yatak/sandık yanı yüzeyi — `Tape2`, kartlar |
| `Cellar` | `(8.1, -3.8)` | Bodrum sandık yüzeyi (`Crate_Yusuf`) — `Doc_Scratches`, `Doc_GraveMap`, `Tape3`, `PhotoPiece3`, kartlar |

## Geceye Göre Mekân Değişimi (`NightOnly` & `NightData`)

- **Gece 1 (Cenaze sonrası):** Ev içi tanıtım, Mutfak'ta defter + 1985 takvimi + Kiler anahtarı, Koridor'da ilk telefonlar ve Çatlak Ayna (`1401`), Oturma Odası'nda anne sesi ve Kiler'de ilk bebek ağlaması (`N01_BABY`).
- **Gece 3 (Tarak):** Kiler, Yatak Odası ve Ahır'da evde kalan 4 sağlam demir tarak belirir; Mutfak'ta `CombChest` ve pilli `TapeRecorder`, Kiler'de `Doc_PantryJars` ve Kiler Kutusu (`0740`), Avlu'da `Doc_Well` ile ilk kar ayak izleri açılır.
- **Gece 7 (Kuymak):** Gece 3 sonrası çığ yolu ve dış hatları kesmiştir; Mutfak ışığı söner; Kiler'de mısır unu/tereyağı/peynir ve Doktor Raporu (`14 Ocak 1985`), Oturma Odası'nda `KuymakPot`, `Doorstep_Bowl` ve Duvar Saati (`0300`), Dede'nin Odası'nda Sandık (`1985`) açılır; kapıda dedenin sesi ve dış hat kesikken gelen sahte anne telefonu devreye girer.
- **Gece 11 (Yusuf):** Ahır'daki `Cellar_Boards` kalkar; Bodrum açılır (`Crate_Yusuf`, Yusuf'un eşyaları, 3 final ipucu — `16 Ocak 1985` tarih kaymasıyla — Kaset 3, Fotoğraf Parçası 3 ve Bodrum Kasası `4085`); avlu izleri kuyuya kadar uzanır.
- **Gece 12 (Sorgu):** Zemheri'nin on ikinci gecesinde `Door_Front` kendiliğinden açılır, `Figure_Door` görünür ve Oturma Odası'nda `InterrogationSystem` üç soruyu başlatır.
