# Diyaloglar — ZEMHERİ

Her repliğin bir ID'si vardır (`N<gece>_<KONUM>_<KARAKTER>_<sıra>`). Sesler
`Assets/_Project/Audio/Voice/<dil>/<ID>.wav` olarak tutulur (ör. `tr/N01_DOOR_MOTHER_01.wav`).
Metinler oyunda `DoorVoiceData` / not asset'lerinden okunur; Aşama 3'te Localization tablosuna taşınır.
Durum: **Taslak** (İsmail onayına açık; yeni repliklerde önce burası güncellenir, sonra seslendirilir).

## Ses kimlikleri (ElevenLabs)

| Karakter | Voice | voice_id | Not |
|---|---|---|---|
| Anne | Zemheri - Anne (Voice Design, 3 önizlemeden 1. seçildi; dinlenmeden kaydedildi, beğenilmezse yeniden tasarlanır) | 6aPWuEzqMuo2yGu0TqKS | Sıcak, yorgun, endişeli; yetişkin kadın. Kapı arkasından gelen "taklit" hissi için Unity'de Audio Mixer efektleri (low-pass, hafif reverb) |
| Dede (Hüsrev) | Zemheri - Dede (Voice Design, 3 önizlemeden 1. seçildi) | `iZRtELwCeARaViBN9yS1` | Yaşlı, çatlak, boğuk; kapı arkasından |
| Karakoncolos | Zemheri - Karakoncolos (Voice Design, 3 önizlemeden 1. seçildi) | `JtGRvrr1ZYUJcI2n0XbC` | Derin, kuru, sabırlı; insan dışı |

## Gece 1 — Kapıdaki anne sesi (`DoorVoice_Mother_N01`)

Bağlam: Gece yarısı kapı üç kez çalınır. Ses, Deniz'in annesinin sesidir (ama anne şehirdedir).
Doğru davranış: açma, cevap verme. Metinler cinsiyet belirtmez.

| ID | TR | EN |
|---|---|---|
| `N01_DOOR_MOTHER_01` | Deniz... Aç kapıyı. Benim. Yolda kaldım. | Deniz... open the door. It's me. I got stuck on the road. |
| `N01_DOOR_MOTHER_02` | Burada donuyorum. Neden cevap vermiyorsun? | I'm freezing out here. Why won't you answer me? |
| `N01_DOOR_MOTHER_03` | Deniz... Deniz... n'olur. | Deniz... Deniz... please. |

## Oyun içi altyazı / sistem metinleri (seslendirilmez)

| ID | EN | TR |
|---|---|---|
| `SYS_ANSWERED` | You answered. It knows you are here. | Cevap verdin. Burada olduğunu biliyor. |
| `SYS_RESOLVED` | The voice goes quiet. Footsteps fade into the snow. | Ses susar. Ayak sesleri karın içinde kaybolur. |
| `SYS_PANTRY_SCRATCH` | Something is dragging along the wall. | Duvar boyunca bir şey sürükleniyor. |
| `SYS_STOVE_OUT` | The stove is out. It knows. | Ocak söndü. Biliyor. |
| `END_DOOR_TITLE` | The Door | Kapı |
| `END_DOOR_BODY` | You opened the door to a voice you loved. The winter let itself in. | Sevdiğin bir sese kapıyı açtın. Kış kendi kendine içeri girdi. |
| `END_FROZEN_TITLE` | Frozen | Donma |
| `END_FROZEN_BODY` | The stove went out. The cold took you before the morning. | Ocak söndü. Soğuk seni sabahtan önce aldı. |

## Sonraki geceler (planlanan, henüz yazılmadı)

- Gece 3: tarak sesi, ahır/kiler keşfi (yalnızca ses efekti; diyalog yok)
- Gece 7: kapıda dedenin sesi — "Deniz, aç, üşüdüm." (`N07_DOOR_GRANDFATHER_*`)
- Gece 11: Yusuf'un eşyaları, defter sayfaları
- Gece 12: Karakoncolos'un üç sorusu — "Adın ne?", "Nereden geliyorsun?", "Nereye gidiyorsun?"
  (`N12_QUESTION_KARAKONCOLOS_01..03`); metinler final tasarımıyla birlikte yazılacak

## Üretim kaydı

| Tarih | Ne | Model | Kredi |
|---|---|---|---|
| 2026-12-13 | Voice Design (3 önizleme) + N01_DOOR_MOTHER_01..03 (TR, 1 take) | eleven_ttv_v3 / eleven_v4 | ~54 kredi (konuşma) + tasarım |

Not: Sesler şimdilik mp3 olarak Assets/_Project/Audio/Voice/tr/ altında. İngilizce (en/) sesler henüz üretilmedi; altyazı Türkçe klip varken Türkçe gösterilir.

## Gece 7 — Kapıdaki dede (`DoorVoice_Grandfather_N07`)

| ID | TR | EN |
|---|---|---|
| `N07_DOOR_GRANDFATHER_01` | Deniz, aç. Üşüdüm. | Deniz, open up. I'm cold. |
| `N07_DOOR_GRANDFATHER_02` | Pencerede ışığı görüyorum evladım. Ocağı yakmışsın. | I see the light in the window, child. You kept the stove burning. |
| `N07_DOOR_GRANDFATHER_03` | Aç kapıyı. Kırk yıldır dışarıdayım. | Open the door. I have been out here forty years. |

## Gece 12 — Sorgu (`Interrogation_Night12`)

| ID | TR | EN |
|---|---|---|
| `N12_QUESTION_KARAKONCOLOS_01` | Adın ne? | What is your name? |
| `N12_QUESTION_KARAKONCOLOS_02` | Nereden geliyorsun? | Where do you come from? |
| `N12_QUESTION_KARAKONCOLOS_03` | Nereye gidiyorsun? | Where are you going? |

Doğru cevaplar (ipucu bayrağı gerektirir): Hüsrev (`clue_name`, dedenin son sayfası) · "O gecenin karından"
(`clue_from`, eski fotoğraf) · "Yusuf'u eve getirmeye" (`clue_to`, köy kayıt defteri).
"Deniz" ve "Yusuf" anında son; 2./3. soruda yanlış cevap = "Tarak" sonu.

## Üretim kaydı (devam)

| Tarih | Ne | Kredi |
|---|---|---|
| 2026-12-13 | Voice Design Dede + Karakoncolos; `N07_DOOR_GRANDFATHER_01..03`, `N12_QUESTION_KARAKONCOLOS_01..03` (TR, 1 take) | ~76 kredi (konuşma) + tasarım |
