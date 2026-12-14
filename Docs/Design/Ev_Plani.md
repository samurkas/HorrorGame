# ZEMHERİ — Ev ve Oda Planı (House & Room Plan)

> Bu belge köy evinin mevcut sahne düzenini (`Assets/_Project/Scenes/House_Blockout.unity`), oda adlarını (TR / EN), ilgili script'leri ve `Docs/Lore/Zemheri_Hikaye.md` içindeki hikâye bağlantılarını özetler.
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
| **Mutfak** (`Kitchen`) | `x: 6..12`, `z: 0..5` | `Door_Barn` (Ahır'a açılır); `Kitchen_Light` (`LightGroup: Kitchen`); `Reverb_Kitchen`; `Kitchen` | `Kitchen_Table` (`Note_Journal_01`, `Note_Journal_03`, `TapeRecorder`, `PhotoPiece1`), `Cabinet`/`Drawer` (`Pickup_PantryKey`), `CombChest` (Gece 3), bakır kaplar | `Drawer`, `PickupItem`, `NoteInteractable`, `CassettePlayer`, `ItemDeposit`, `NightOnly`, `ScareDirector` | Gece 1'de dedenin ilk defter sayfaları ve çekmecedeki Kiler Anahtarı. Gece 3'te 4 demir yün tarağının kilitlendiği sandık (`combs_locked`) ve kasetçalar (`TAPE_01..03`). Gece 7'de elektrik kesintisi (`Kitchen` ışık grubu söner) ve fotoğraf parçası 1. |
| **Koridor** (`Corridor`) | `x: 0..12`, `z: 5..7` | `Door_Yard` (`x=0, z=6`, her gece açık); `Reverb_Corridor` | `Landline` sabit telefon (`x=6, z=5.35`), yolluk, duvar kan izleri | `PhoneSystem`, `PhoneUI`, `Door`, `TensionDirector` | Tüm odaları ve avlu çıkışını bağlayan eksen. Sabit telefon görüşmeleri burada yapılır: Gece 1 anne + kapı kontrol araması, Gece 3 muhtar, Gece 7 sahte anne araması, Gece 11 bilinmeyen arama. |
| **Yatak Odası** (`Bedroom`) | `x: 0..5`, `z: 7..11` | `Door_Bedroom` (`x=2.5, z=7`); `OilLamp_Light_B` (`LightGroup: Bedroom`); `Reverb_Bedroom`; `Bedroom` | `Bed_Bedroom`, `Wardrobe`, komodin + gaz lambası, `Pickup_Comb_Bedroom` (Gece 3), `Note_Journal_02`, `Note_Torn_03`, çocuk çizimi duvar izi | `Door`, `NoteInteractable`, `PickupItem`, `NightOnly`, `ScareDirector` | Gece 1 gıcırtı ve kapı sesine cevap verilirse kapı çarpması (`N01_AFTER_ANSWER`). Gece 3 yün tarağı, defter 2 ve Kaset 1; Gece 7 yırtık sayfa 3. |
| **Kiler** (`Pantry`) | `x: 5..8.5`, `z: 7..11` | `Door_Pantry` (`x=6.75, z=7`, `Item_PantryKey` ile açılır); `Reverb_Pantry`; `Pantry`, `Zone_Pantry` | `Shelf_Low`, `Shelf_High`, `Pickup_WoolComb` (Gece 3), Gece 7 kuymak malzemeleri (`CornFlour`, `Butter`, `Cheese`), `Note_Torn_04`, `Doc_Ledger`, `Doc_Doctor` | `Door`, `ScareZone`, `PickupItem`, `NoteInteractable`, `NightOnly`, `ScareDirector` | Kilitli erzak odası. Gece 1'de ilk bölge korkusu (`N01_PANTRY_SCRATCH`) ve ilk bebek ağlaması (`N01_BABY`). Gece 3 yün tarağı; Gece 7 kuymak malzemeleri, doktor raporu ve yırtık sayfa 4. |
| **Dede'nin Odası** (`Grandfather`) | `x: 8.5..12`, `z: 7..11` | `Door_Grandfather` (`x=10.25, z=7`); `GasLamp_Light` (`LightGroup: Grandfather`); `Reverb_Grandfather`; `Grandfather` | `Bed_Grandfather`, `GF_Table` + gaz lambası, `Chest` (`Drawer` kapak — `Note_TornPage_01`), `Chest_North` (`CodeLock` şifre `1985` → çocuk çizimi, tarak makbuzu, `PhotoPiece2`), `Note_Torn_02`, `Tape2`, ritüel çemberi izi | `Door`, `Drawer`, `CodeLock`, `NoteInteractable`, `NightOnly`, `ScareDirector` | Hüsrev'in odası. Gece 1 yırtık sayfa 1; Yusuf'un kaybolduğu yıl (`1985`) ile açılan şifreli sandık; Gece 7 yırtık sayfa 2, Kaset 2 ve dede sesi tepkisi (`N07_AFTER_ANSWER`). |
| **Ahır** (`Barn`) | `x: 6..12`, `z: -5..0` | `Door_Barn` (`x=11, z=0`); `Barn_Lamp`; `Indoor_Annex`; `Barn` | Saman balyaları, yemlik, bölme, `Pickup_Comb_Barn1`, `Pickup_Comb_Barn2` (Gece 3), `Cellar_Boards` (Gece 0–10 arası bodrum kapağını kapatır) | `Door`, `PickupItem`, `NightOnly`, `IndoorVolume`, `ScareDirector` | Gece 3'te iki demir tarağın bulunduğu alan (`N03_BABY`, `N03_BARN_THUMP`). Gece 11'de tahtalar kalkar ve Bodrum rampası açılır (`N11_TRAPDOOR`). |
| **Bodrum** (`Cellar`) | `x: 6..12`, `z: -5..0`, `y: -2.7..0` | `Cellar_Ramp` (Ahır zemininden iner, Gece 11+); `CellarLamp`; `Indoor_Annex`; `Cellar` | `Crate_Yusuf`, `Yusuf_Coat`, `Note_Confession` (`clue_name`), `Note_Photo` (`clue_from`), `Note_Record` (`clue_to`), `Doc_Scratches`, `Doc_GraveMap`, `Tape3`, `PhotoPiece3` | `NoteInteractable`, `NightOnly`, `GameFlags`, `FlagCombiner`, `InterrogationSystem`, `ScareDirector` | Gece 11'in ("Yusuf") kalbi: Hüsrev'in kırk yıllık sırrı çözülür ve Gece 12 final sorgusunun üç zorunlu kanıt bayrağı (`clue_name`, `clue_from`, `clue_to`) burada toplanır. |
| **Avlu ve Dış Mekân** (`Yard / Exterior`) | `x: -6..18`, `z: -9..16` (görünmez çit sınırı) | `Door_Yard` (`x=0, z=6`); `PorchLight`; `Indoor_House` / `Indoor_Annex` dışı | Odun yığını + 5× `Pickup_YardWood`, Kuyu (`x=-3.5, z=1.5`) + `Doc_Well` (Gece 3+), kar ayak izleri (`Trail_N3/N7/N11`), `SnowFX`, `Figure_Stalker` | `ColdSystem`, `IndoorVolume`, `HealthBarUI`, `OutdoorStalker`, `PickupItem`, `NoteInteractable`, `NightOnly`, `TensionDirector` | Ölümcül soğuk (~60–70 sn) nedeniyle kısa ve riskli odun toplama çıkışları. Her gece kapıya yaklaşan kar izleri, kuyu notu (ses yankısı ipucu) ve dışarıda takip eden silüet (`OutdoorStalker`). |

## Builder Yerleşim Yüzeyi Eşleştirmesi (`MysteryBuilder`)

`Assets/_Project/Editor/MysteryBuilder.cs` içindeki beş yüzey sabiti, Köy Kartları (`VillageCards`), belgeler ve kasetlerin bırakıldığı masaları/rafları temsil eder:

| Sabit Adı | Temel Konum `(x, z)` | Sahnedeki Gerçek Oda / Mobilya |
|---|---|---|
| `Kitchen` | `(9.4, 2.25)` | Mutfak masası (`Kitchen_Table`) — kasetçalar, fotoğraf parçası 1, kartlar |
| `Grandfather` | `(2.4, 10.4)` | Yatak Odası komodin yüzeyi (Gece 3+ notlar, `Doc_Envelope`, `Doc_MotherLetter`, `Tape1`, kartlar) |
| `Pantry` | `(8.2, 10.2)` | Kiler raf yüzeyi (`Shelf_Low` / `Shelf_High`) — `Doc_Ledger`, `Doc_Doctor`, kartlar |
| `Shelf` | `(11.2, 8.8)` | Dede'nin Odası yatak/sandık yanı yüzeyi — `Doc_PantryJars`, `Tape2`, kartlar |
| `Cellar` | `(8.1, -3.8)` | Bodrum sandık yüzeyi (`Crate_Yusuf`) — `Doc_Scratches`, `Doc_GraveMap`, `Tape3`, `PhotoPiece3`, kartlar |

## Geceye Göre Mekân Değişimi (`NightOnly` & `NightData`)

- **Gece 1 (Cenaze sonrası):** Ev içi tanıtım, Mutfak'ta defter + Kiler anahtarı, Koridor'da ilk telefonlar, Oturma Odası'nda anne sesi ve Kiler'de bebek ağlaması.
- **Gece 3 (Tarak):** Kiler, Yatak Odası ve Ahır'da 4 demir tarak belirir; Mutfak'ta `CombChest` ve `TapeRecorder`, Avlu'da `Doc_Well` ile ilk kar ayak izleri açılır.
- **Gece 7 (Kuymak):** Mutfak ışığı söner; Kiler'de mısır unu/tereyağı/peynir, Oturma Odası'nda `KuymakPot` ve `Doorstep_Bowl` açılır; kapıda dedenin sesi ve sahte anne telefonu devreye girer.
- **Gece 11 (Yusuf):** Ahır'daki `Cellar_Boards` kalkar; Bodrum açılır (`Crate_Yusuf`, Yusuf'un eşyaları, 3 final ipucu, Kaset 3, Fotoğraf Parçası 3); avlu izleri kuyuya kadar uzanır.
- **Gece 12 (Sorgu):** `Door_Front` kendiliğinden açılır, `Figure_Door` görünür ve Oturma Odası'nda `InterrogationSystem` üç soruyu başlatır.
