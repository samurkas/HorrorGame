# ZEMHERİ — Giriş Sinematiği, Gizem Noktaları ve Psikolojik Korku Tasarımı

> Bu belge `Docs/Lore/Zemheri_Hikaye.md` ana hikâye dokümanına dayanır. Yeni metinler ve hikâye genişlemeleri önce `Zemheri_Hikaye.md` içine işlenmiş, ardından bu tasarım üzerinden oyuna aktarılmıştır.

---

## 1. Giriş Sinematiği (45–55 sn, Yalnızca Yeni Oyunda, Atlanabilir)

### Amaç
Oyuncu oyuna doğrudan karanlık bir odada bağlamsız başlamamalı; **ilk 50 saniyede** nerede olduğunu, kimin öldüğünü, neden dışarı çıkamadığını, annesinin İstanbul'da olduğunu ve **ilk ne yapması gerektiğini** hissetmelidir.

### Kurallar
- **Yalnızca Yeni Oyun:** `SaveSystem.NightIndex == 0` ve `intro_seen` bayrağı henüz set edilmemişken oynar. Bitince veya atlanınca `intro_seen` kaydedilir; `SaveSystem.NewGame()` bayrakları sıfırladığı için her yeni oyunda tekrar oynar.
- **Atlanabilir:** Ekranın sağ altında yerelleştirilmiş ipucu görünür (`[ESC / B] Geç` / `[ESC / B] Skip`). Cancel tuşu (klavye `Esc` veya gamepad `B`) sinematiği anında yumuşak bir kararmayla bitirip Gece 1'e geçer.
- **Yeni ElevenLabs sesi üretilmez:** Mevcut ses dosyaları (`wind_loop`, `step_snow_1..3`, `door_close`, `stove_loop`, `N01_MOTHER_04`, `house_creak`) ve prosedürel kapı vurma sesi kullanılır.
- **Veri odaklı:** Tüm sahne adımları `IntroSequenceData` (`ScriptableObject`) varlığında tutulur (`Assets/_Project/ScriptableObjects/Intro/Intro_NewGame.asset`).

### 5 Sahne Akışı (~48 saniye)

| Sahne | Süre | Kamera Hareketi | Ses | Metin Kartı / Altyazı (TR) |
|---|---|---|---|---|
| 1. Kar Yolunda Varış | 0–10 sn | Avludan sundurma ışığına doğru yavaş yaklaşma (`(-5.5, 2.2, 4.0) -> (-2.2, 1.85, 6.2)`) | Tipi rüzgârı + karda yavaş adımlar | **KARDERE — OCAK, ZEMHERİ** / Dedem Hüsrev'in cenazesi bitti. Köylüler hava kararmadan indi; tipi yolu kapattı. |
| 2. Ocak ve Kapanan Kapı | 10–20 sn | Oturma odasından yanan ocağa yavaş süzülüş | Ağır kapı kapanışı + ocak çıtırtısı | Kırk yıldır bu eve kışın kimse girmedi. Yalnız o kaldı — ocağı hiç sönük bırakmadan. |
| 3. Annenin Son Sözleri | 20–31 sn | Koridorda sabit telefona doğru kayış | `N01_MOTHER_04.mp3` (annenin gerçek sesi) | İstanbul'dan annemin son sözleri hâlâ kulağımda: *"Ocağı sönük bırakma. Ve o evde... neyse. Kendine dikkat et."* |
| 4. Yarım Kalan Defter | 31–41 sn | Mutfak masasında mum ışığındaki deftere iniş | Eski ahşap gıcırtısı | Masada dedemin yarım kalmış defteri duruyor. Kuzey odada şifreli bir sandık, koridorda çatlak bir ayna... |
| 5. İlk Kanca ve Kapı | 41–48 sn | Ön kapıya doğru ağır yakınlaşma | Kilitli ön kapıda 3 yavaş vurma | **İLK HEDEF** / Mutfaktaki defteri oku, ocağı yanık tut — ve kapıdan kim seslenirse seslensin, sakın açma. |

Sinematiğin sonunda Gece 1 kısa kartla başlar ve oyuncuya net ilk görev verilir: mutfaktaki defteri okumak ve evdeki gizemleri çözmeye başlamak.

---

## 2. Evde Çözülecek Şifreli ve Gizemli Noktalar

Mevcut iki şifreli nokta (**Kuzey Sandık `1985`** ve **Duvar Saati `0300`**) korunur; bunlara hikâyeyi ilk geceden itibaren katmanlandıran **3 yeni şifreli gizem noktası** eklenir. Her biri mevcut `CodeLock` + `CodeLockUI` + `NoteInteractable` + `CaseJournalUI` (Dava Defteri) sistemlerini kullanır.

### A. Çatlak Ayna Arkası Gizli Bölme — `Mirror_Cache` (Gece 1+)
- **Konum:** Koridor kuzey duvarı (`x = 5.40, y = 1.65, z = 8.62`), Yatak Odası ile Kiler kapıları arasında.
- **Şifre:** `1401` (14 Ocak — Yusuf'un tipide kaybolduğu gün).
- **İpucu Zinciri:**
  1. Mutfak dolabı üstündeki yırtık takvim yaprağı (`Doc_Calendar1985`, Gece 1): *"14 Ocak 1985 kırmızıyla daire içine alınmış. Hüsrev'in notu: 'Aynanın arkasında dört rakam: günü ve ayı — 1401.'"*
  2. Doktor Raporu (`Doc_Doctor`, 14 Ocak 1985) tarihi doğrular.
- **Ödül:** Ayna kapağı açılır; içinden **Aynanın Arkasındaki İtiraf (`Note_MirrorSecret`)** çıkar. Hüsrev, Yusuf'un kaybolduğu gece aynanın kendi kendine çatladığını, kırk kışın hesabını bodrumdaki kutuda sakladığını yazar. Dava Defteri'ne (`q1`, `mirror_cache_open`) düşer.

### B. Kilerdeki Demir Kutu — `IronBox_Pantry` (Gece 1+, Kiler Anahtarı ile kilere girilince)
- **Konum:** Kiler raf/sandık alanı (`x = 8.95, y = 0.68, z = 11.60`, `wooden_crate_02` üstünde).
- **Şifre:** `0740` (7 demir tarak, 40 kış).
- **İpucu Zinciri:**
  1. `Note_Journal_01` → Mutfak çekmecesinden `Pickup_PantryKey` → Kiler kapısı açılır.
  2. Kiler rafındaki **Kapı Pervazı Çetelesi (`Doc_WallMarks`, Gece 1)**: *"Yedi demir tarak dövdürdüm, kırk zemheri saydım. Kutunun ağzı bu iki sayıyla açılır: önce yedi, sonra kırk."*
  3. Tarakçı Makbuzu (`Receipt`) ve Odun Defteri (`Doc_Ledger`) 7 tarak ve 40 kış sayısını doğrular.
- **Ödül:** Kutu açılır; içinden **Yusuf'un Tarak Künyesi (`Note_YusufNameTag`)** çıkar. Yedinci tarağın sapındaki adın neden kazındığı ve Hüsrev'in kırk yıl boyunca kimin adını sakladığı netleşir. Dava Defteri'ne (`q2`, `pantry_box_open`) düşer.

### C. Bodrum Demir Kasası — `Cellar_Lockbox` (Gece 11+)
- **Konum:** Bodrum (`x = 12.10, y = -3.18, z = -3.80`).
- **Şifre:** `4085` (40 kış, 1985 yılı).
- **İpucu Zinciri:**
  1. `Note_MirrorSecret` (Ayna arkası): *"Bodrumdaki demir kutuyu yalnızca kırk kışla o yılın son iki hanesi açar."*
  2. `Doc_Scratches` (40 çizik) + `Chest_North` (`1985`) iki parçayı birleştirir → `4085`.
- **Ödül:** Kasa açılır; içinden **Hüsrev'in Mühürlü Vasiyeti (`Note_LastWill`)** çıkar. Gece 12'deki üç sorunun ardındaki son sır ve Yusuf'un boş mezar taşının yazıtı açılır. Dava Defteri'ne (`q3`, `cellar_box_open`) düşer.

### D. Mevcut İki Bulmaca ile Bütünlük
- **Kuzey Sandık (`Chest_North`, `1985`):** Gülsüm Nine'nin Zarfı + 1985 Takvim Yaprağı + Odun Defteri ile artık Gece 1'den itibaren net çözülebilir.
- **Duvar Saati (`WallClock`, `0300`):** Odun Defteri kenar notu ile bağlantılı; Gece 1+ çözülebilir.

---

## 3. Psikolojik Korku Katmanı ve Yeni Veri Odaklı Olaylar

### Tasarım Kuralı
- **Jump scare bütçesi korunur:** Gece başına en fazla 1–2 (`NightData.MaxJumpScares`). Eklenen tüm yeni olaylar `IsJumpScare = false` (hafif, sinir bozucu, atmosferik korku).
- **Gerilime duyarlı ışık titremesi:** `OilLampFlicker`, `TensionDirector.Tension` değerini okur. Gerilim `0.35` üstüne çıktıkça evdeki tüm mum ve gaz lambaları daha hızlı ve daha derin titrer; `0.65` üstünde kısa ürpertici kararmalar yaşar.

### Yeni `ScareActionType` Eylemleri (`ScareEventData` + `ScareDirector`)
1. `ExtinguishCandle`: Belirtilen mum/lamba anchor'ını `Duration` saniyeliğine üfleyip söndürür (soğuk hava esintisi / hafif puf sesiyle), süre bitince tekrar yakar.
2. `ShiftProp`: Belirtilen mobilya/eşya anchor'ını (ör. sandalye, tabure) oyuncu bakmıyorken sessizce (veya ahşap sürtünme sesiyle) ~0.45 m kaydırıp 35° döndürür.
3. `DistantFootsteps`: Belirtilen odada veya kapı dışında 4 aralıklı ahşap/kar ayak sesi çalar (boş odada biri yürüyormuş hissi).

### Gece Başına Eklenen 2–3 Yeni Hafif Korku Olayı (`ScriptableObject`)

- **Gece 1 (+3 olay):**
  1. `Scare_N01_CandleOut` (65. sn): Koridordaki batı mumu cereyanla söner + ahşap gıcırtısı + altyazı.
  2. `Scare_N01_DistantSteps` (125. sn): Boş olan Dede'nin Odası'nda yavaş ahşap ayak sesleri.
  3. `Scare_N01_ChairShift` (200. sn): Oturma odasındaki ahşap sandalye kayıp döner + Yatak Odası kapısı kendiliğinden kapanır.
- **Gece 3 (+3 olay):**
  1. `Scare_N03_DoorClose` (35. sn): Dede'nin Odası kapısı kendiliğinden kapanır.
  2. `Scare_N03_StoolShift` (95. sn): Mutfak taburesi yer değiştirir + telefon yanındaki mum söner.
  3. `Scare_N03_SnowSteps` (175. sn): Ön kapı dışında karda yavaş ayak sesleri + koridor ışıkları titrer.
- **Gece 7 (+3 olay):**
  1. `Scare_N07_CandleAndSteps` (28. sn): Koridor doğu mumu söner + yatak odasından ayak sesleri.
  2. `Scare_N07_PantryDoor` (105. sn): Kiler kapısı sertçe kapanır + el titremesi.
  3. `Scare_N07_ChairAndCeiling` (245. sn): Dede'nin odasında sandalye sürüklenir + tavan üstünde ayak sesleri.
- **Gece 11 (+2 olay):**
  1. `Scare_N11_CellarCandle` (50. sn): Bodrum mumu söner + bodrumda yavaş adımlar.
  2. `Scare_N11_HouseStir` (160. sn): Yatak odası kapısı kapanır + oturma odası sandalyesi döner + koridor ışıkları titrer.
- **Gece 12 (+2 olay):**
  1. `Scare_N12_LivingCandle` (15. sn): Oturma odası masa mumu söner + kapı dışında yaklaşan kar adımları.
  2. `Scare_N12_LastWarning` (48. sn): Dede'nin kapısı kapanır + koridor ışıkları titrer + el titremesi (ön kapı açılmadan hemen önce).
