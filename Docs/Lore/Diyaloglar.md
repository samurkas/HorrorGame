# Diyaloglar — ZEMHERİ

Her repliğin bir ID'si vardır (`N<gece>_<KONUM>_<KARAKTER>_<sıra>`). Üretilen sesler
`Assets/_Project/Audio/Voice/<dil>/<ID>.mp3` olarak tutulur (ör. `tr/N01_DOOR_MOTHER_01.mp3`; ham yedekler gerekirse `.wav`).
Metinler oyunda `DoorVoiceData` / not asset'lerinden ve `Assets/_Project/Localization/Strings.txt` tablosundan okunur.
Durum: **v1.0** (`Docs/Lore/Zemheri_Hikaye.md` v1.0 ile hizalı; yeni repliklerde önce burası güncellenir, sonra seslendirilir).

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

## Sonraki geceler özeti

- Gece 3: tarak sesi, ahır/kiler keşfi (yalnızca ses efekti ve Muhtar araması; kapı diyaloğu yok)
- Gece 7: kapıda dedenin sesi (`N07_DOOR_GRANDFATHER_01..03`) ve sahte anne araması (`N07_FAKE_01..03`)
- Gece 11: Yusuf'un eşyaları, defter sayfaları, bodrum kasası (`4085`) ve bilinmeyen arama (`N11_UNKNOWN_01..02`)
- Gece 12: Karakoncolos'un üç sorusu (`N12_QUESTION_KARAKONCOLOS_01..03`) ve gizem/vasiyet tepkileri (aşağıda)

## Üretim kaydı

| Tarih | Ne | Model | Kredi |
|---|---|---|---|
| 2026-12-13 | Voice Design (3 önizleme) + N01_DOOR_MOTHER_01..03 (TR, 1 take) | eleven_ttv_v3 / eleven_v4 | ~54 kredi (konuşma) + tasarım |

Not: Sesler şimdilik mp3 olarak Assets/_Project/Audio/Voice/tr/ altında. İngilizce (en/) sesler henüz üretilmedi; altyazı Türkçe klip varken Türkçe gösterilir.

## Gece 7 — Kapıdaki dede (`DoorVoice_Grandfather_N07`)

> Not: `N07_DOOR_GRANDFATHER_03` (*"Kırk yıldır dışarıdayım."*) kasıtlı bir **taklit kaymasıdır** (uncanny slip): Hüsrev kırk yıl evin içinde kalmıştır; kırk yıldır dışarıda olan Yusuf / Karakoncolos'un kendisidir.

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

Doğru cevaplar (ipucu bayrağı gerektirir): Hüsrev (`clue_name` — dedenin son sayfası, `1985` sandığı + 3 kaset [Kaset 3 borcun Hüsrev'in adında olduğunu söyler] veya mühürlü vasiyet `read_last_will`) · "O gecenin karından" (`clue_from` — eski fotoğraf veya 4 parçalı fotoğraf [4. parça arkasında yarım cümle]) · "Yusuf'u eve getirmeye" (`clue_to` — köy kayıt defteri veya `03:00` saati + kuyu notu [kuyu notu Yusuf'u eve getirme yeminini içerir]).
Bodrum kasasından (`4085`) çıkan mühürlü vasiyet (`read_last_will`) ve kiler kutusundan (`0740`) çıkan Yusuf künyesi (`read_yusuf_tag`) okunmuşsa ilgili sorularda ek doğru cevap seçenekleri açılır; `N12_KARAKONCOLOS_WILL_ACK` ve "Hüsrev — Mühürlü Vasiyet" sonu **ikisi birden** (`read_last_will && read_yusuf_tag`) okunduğunda tetiklenir. Vasiyet okunmamışsa oyun mevcut üç cevapla yine bitirilebilir.
"Deniz" ve "Yusuf" anında son; 2./3. soruda yanlış cevap = "Tarak" sonu.

### Gece 12 — Gizem / Vasiyet Tepkileri (yalnızca metin; ses üretilmez)

> Not: Aşağıdaki replikler için ElevenLabs sesi üretilmemiştir. Ses dosyası olmadığından oyun içi mevcut altyazı kuralı (`LocalizedAudio.ShouldShowVoiceSubtitle`, sesi olmayan replik her zaman yazılı) geçerlidir.

| ID | Strings.txt Anahtarı | TR | EN |
|---|---|---|---|
| `N12_KARAKONCOLOS_MYSTERY_ACK` | `karakoncolos.mystery_ack` | Onun sesini dinledin, kardaki izi birleştirdin... Öyleyse doğru cevap ver. | You listened to his voice and pieced together the snow... Then answer me truly. |
| `N12_KARAKONCOLOS_WILL_ACK` | `voice.N12_KARAKONCOLOS_WILL_ACK` | Bodrumdaki mührü kırdın, pirinç künyeyi buldun... Öyleyse doğru adı söyle. | You broke the seal in the cellar and found the brass tag... Speak the name, then. |
| `N12_REACT_KARAKONCOLOS_WILL` | `voice.N12_REACT_KARAKONCOLOS_WILL` | ...O mühür kırk kış toprağın altındaydı. Yine de onun adını taşıyorsun. | ...That seal was buried forty winters deep. Yet you carry his name. |
| `N12_REACT_KARAKONCOLOS_TAG` | `voice.N12_REACT_KARAKONCOLOS_TAG` | ...Yedinci tarak. Ayna çatladı, gerisini kar sakladı. | ...The seventh comb. The glass split, and the snow kept the rest. |
| `N12_REACT_KARAKONCOLOS_EPITAPH` | `voice.N12_REACT_KARAKONCOLOS_EPITAPH` | ...Tepede boş bir taş. Öyleyse kışın burada alacağı kalmadı. | ...An empty stone on the hill. Then the winter has nothing left to claim here. |

## Üretim kaydı (devam)

| Tarih | Ne | Kredi |
|---|---|---|
| 2026-12-13 | Voice Design Dede + Karakoncolos; `N07_DOOR_GRANDFATHER_01..03`, `N12_QUESTION_KARAKONCOLOS_01..03` (TR, 1 take) | ~76 kredi (konuşma) + tasarım |

## Telefon aramaları (Aşama 6)

Metinler `Assets/_Project/Localization/Strings.txt` içinde (`phone.<ID>`), altyazı olarak çalışır. Ses dosyası
`Assets/_Project/Audio/Voice/tr/<ID>.mp3` olarak eklenirse `Phase6Builder` otomatik bağlar (menü: Zemheri/Build/Phase 6).
Ses kimlikleri: Anne (`6aPWuEzqMuo2yGu0TqKS`), Dede/Muhtar için yeni ses tasarımı gerekir. Üretim öncesi kredi onayı alınacak.

> Not: Deniz seslendirilmez; telefon cevapları yalnızca yazılı altyazıdır. `N01_MOTHER_04.mp3` Giriş Sinematiği'nde annenin uyarısının yankısı olarak da kullanılır. Gece 3 sonrasında çığ köyün dış telefon hatlarını koparır; bu yüzden Gece 7'deki sahte anne araması (`N07_FAKE_01..03`) elektrik ve dış hat yokken eski bakır hattan gelen doğaüstü bir müdahaledir.

| ID | Konuşan | TR |
|---|---|---|
| `N01_MOTHER_01` | Anne | Deniz? Alo? Sesim geliyor mu? Cenaze nasıl geçti? |
| `N01_MOTHER_02` | Deniz (sessiz) | Geçti. Herkes gitti. Tipi başladı, yol kapanmış. |
| `N01_MOTHER_03` | Anne | Biliyorum, haberlerde dediler. Ben İstanbul'dayım, bu hâlde yola çıkamam. Sabah ararım. |
| `N01_MOTHER_04` | Anne | Ocağı sönük bırakma. Ve o evde... neyse. Kendine dikkat et. |
| `N01_CHECK_01` | Anne (uykulu) | Deniz? Saat kaç şimdi... Ben evdeyim, yataktayım. İyi misin? |
| `N01_CHECK_02` | Deniz (sessiz) | Yani yolda değilsin. |
| `N01_CHECK_03` | Anne | Ne yolu? Tipide kim yola çıkar? Deniz, ne oluyor orada? |
| `N01_CHECK_04` | Deniz (sessiz) | Hiçbir şey. Uyumana devam et. Sabah ararım. |
| `N03_MUHTAR_01..03` | Muhtar | Yol hâlâ kapalı, kepçe en erken öbür gün gelir; defteri oku, tarakları sandığa kilitle; kim gelirse gelsin açma. |
| `N07_FAKE_01..03` | Taklit (Anne sesi) | Deniz... ben yoldayım. Kapının önündeyim. / Aç kapıyı. Üşüdüm. / Neden cevap vermiyorsun? Sen de mi gidiyorsun? |
| `N11_UNKNOWN_01..02` | — | Nefes ve yün üstünde demir tarak sürtmesi (ElevenLabs SFX). |

## Telefon repliklerinin ses kayıtları (ElevenLabs, 2026-12-13, model eleven_v4, 1 üretim)
- Anne sesi `6aPWuEzqMuo2yGu0TqKS`: N01_MOTHER_01/03/04, N01_CHECK_01/03 (ton etiketleri: warm/tired/softly/sleepy/alarmed). N07_FAKE_01..03 aynı ses, `[eerie, flat/cold/hollow]` etiketleriyle.
- Muhtar sesi (yeni, Voice Design) `YHb6hJAXV0V0OhWg9UQu` "Zemheri - Muhtar": N03_MUHTAR_01..03.
- Dosyalar: `Assets/_Project/Audio/Voice/tr/<ID>.mp3`. Harcanan: ~440 kredi. Deniz replikleri ve N11_UNKNOWN (nefes/tarak sesi) seslendirilmedi.

## Ses efektleri (ElevenLabs Sound Effects, eleven_text_to_sound_v3, ~25 kredi)
- `Audio/SFX/phone_ring.mp3`: eski ahizeli telefon zili (6 sn). Sabit telefon bunu çalar; yoksa kodla üretilen zile döner.
- `Voice/tr/N11_UNKNOWN_01.mp3`: telefonda yavaş, nemli, insan olmayan nefes. `N11_UNKNOWN_02.mp3`: uzaktan yün üstünde demir tarak sürtmesi.
