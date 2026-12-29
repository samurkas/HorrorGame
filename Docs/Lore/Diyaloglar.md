# Diyaloglar — ZEMHERİ

Her repliğin bir ID'si vardır (`N<gece>_<KONUM>_<KARAKTER>_<sıra>`). Üretilen sesler
`Assets/_Project/Audio/Voice/<dil>/<ID>.mp3` olarak tutulur (ör. `tr/N01_DOOR_MOTHER_01.mp3`; ham yedekler gerekirse `.wav`).
Metinler oyunda `DoorVoiceData` / not asset'lerinden ve `Assets/_Project/Localization/Strings.txt` tablosundan okunur.
Durum: **v2.0** (`Docs/Lore/Zemheri_Hikaye.md` v2.0 ile hizalı; hikâyenin anlamı v2.0'da değişti, v1 geçmiş kayıtları aşağıda korunmaktadır. Yeni repliklerde önce burası güncellenir, sonra seslendirilir).

## Ses kimlikleri (ElevenLabs)

| Karakter | Voice | voice_id | Not |
|---|---|---|---|
| Anne | Zemheri - Anne (Voice Design, 3 önizlemeden 1. seçildi; dinlenmeden kaydedildi, beğenilmezse yeniden tasarlanır) | `6aPWuEzqMuo2yGu0TqKS` | Sıcak, yorgun, endişeli; yetişkin kadın. Kapı arkasından gelen "taklit" hissi için Unity'de Audio Mixer efektleri (low-pass, hafif reverb) |
| Dede (Hüsrev / v2.0'da gerçekte Yusuf) | Zemheri - Dede (Voice Design, 3 önizlemeden 1. seçildi) | `iZRtELwCeARaViBN9yS1` | Yaşlı, çatlak, boğuk; kapı arkasından ve kasetlerde |
| Karakoncolos | Zemheri - Karakoncolos (Voice Design, 3 önizlemeden 1. seçildi) | `JtGRvrr1ZYUJcI2n0XbC` | Derin, kuru, sabırlı; insan dışı |
| Muhtar | Zemheri - Muhtar (Voice Design) | `YHb6hJAXV0V0OhWg9UQu` | Yaşlı, yorgun, temkinli köy muhtarı; telefon hattından |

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
| 2026-12-24 | Mevcut 23 konuşmalı TR repliğin EN karşılıkları (`Voice/en/`) + 11 yeni v2.0 repliği (`tr` + `en`, her biri 1 take; `END_MOTHER_01` iki dilde aynı dosya) + 12 yeni SFX seti (34 dosya, `Audio/SFX/`) | `eleven_v4` / `eleven_text_to_sound_v3` | Ücretli plan aktif |

Not: Sesler şimdilik mp3 olarak Assets/_Project/Audio/Voice/tr/ altında. İngilizce (en/) sesler henüz üretilmedi; altyazı Türkçe klip varken Türkçe gösterilir. *(24 Aralık 2026 güncellemesi: konuşmalı 23 Türkçe repliğin tamamı ve yeni v2.0 replikleri için `Assets/_Project/Audio/Voice/en/` üretildi; ayrıntılar aşağıdaki "v2.0 replikleri (24 Aralık 2026)" bölümünde.)*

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

> **v1, artık kullanılmıyor (eski doğru cevaplar ve vasiyet/künye akışı):** Aşağıdaki doğru cevaplar ve mühürlü vasiyet / Yusuf künyesi dalları v1 kurgusuna aittir, v2.0'da artık kullanılmıyor (v2.0 final cevapları: *"Bir adım yok."* / *"Kardan."* / *"Kara."*; bkz. `Docs/Lore/Zemheri_Hikaye.md` v2.0 ve aşağıdaki **v2.0 replikleri** bölümü).
>
> Doğru cevaplar *(v1, artık kullanılmıyor)* (ipucu bayrağı gerektirir): Hüsrev (`clue_name` — dedenin son sayfası, `1985` sandığı + 3 kaset [Kaset 3 borcun Hüsrev'in adında olduğunu söyler] veya mühürlü vasiyet `read_last_will`) · "O gecenin karından" (`clue_from` — eski fotoğraf veya 4 parçalı fotoğraf [4. parça arkasında yarım cümle]) · "Yusuf'u eve getirmeye" (`clue_to` — köy kayıt defteri veya `03:00` saati + kuyu notu [kuyu notu Yusuf'u eve getirme yeminini içerir]).
> Bodrum kasasından (`4085`) çıkan mühürlü vasiyet (`read_last_will`) ve kiler kutusundan (`0740`) çıkan Yusuf künyesi (`read_yusuf_tag`) okunmuşsa ilgili sorularda ek doğru cevap seçenekleri açılır *(v1, artık kullanılmıyor)*; `N12_KARAKONCOLOS_WILL_ACK` ve "Hüsrev — Mühürlü Vasiyet" sonu **ikisi birden** (`read_last_will && read_yusuf_tag`) okunduğunda tetiklenir. Vasiyet okunmamışsa oyun mevcut üç cevapla yine bitirilebilir.
> "Deniz" ve "Yusuf" anında son; 2./3. soruda yanlış cevap = "Tarak" sonu *(v1, artık kullanılmıyor)*.

### Gece 12 — Gizem / Vasiyet Tepkileri (yalnızca metin; ses üretilmez — v1, artık kullanılmıyor)

> Not (**v1, artık kullanılmıyor**): Aşağıdaki replikler v1 dönemine aittir ve v2.0'da artık kullanılmıyor (yerlerini aşağıdaki `N12_REACT_*` sesli replikleri almıştır). Bu replikler için ElevenLabs sesi üretilmemiştir. Ses dosyası olmadığından oyun içi mevcut altyazı kuralı (`LocalizedAudio.ShouldShowVoiceSubtitle`, sesi olmayan replik her zaman yazılı) geçerlidir.

| ID | Strings.txt Anahtarı | TR | EN | Durum |
|---|---|---|---|---|
| `N12_KARAKONCOLOS_MYSTERY_ACK` | `karakoncolos.mystery_ack` | Onun sesini dinledin, kardaki izi birleştirdin... Öyleyse doğru cevap ver. | You listened to his voice and pieced together the snow... Then answer me truly. | v1, artık kullanılmıyor |
| `N12_KARAKONCOLOS_WILL_ACK` | `voice.N12_KARAKONCOLOS_WILL_ACK` | Bodrumdaki mührü kırdın, pirinç künyeyi buldun... Öyleyse doğru adı söyle. | You broke the seal in the cellar and found the brass tag... Speak the name, then. | v1, artık kullanılmıyor |
| `N12_REACT_KARAKONCOLOS_WILL` | `voice.N12_REACT_KARAKONCOLOS_WILL` | ...O mühür kırk kış toprağın altındaydı. Yine de onun adını taşıyorsun. | ...That seal was buried forty winters deep. Yet you carry his name. | v1, artık kullanılmıyor |
| `N12_REACT_KARAKONCOLOS_TAG` | `voice.N12_REACT_KARAKONCOLOS_TAG` | ...Yedinci tarak. Ayna çatladı, gerisini kar sakladı. | ...The seventh comb. The glass split, and the snow kept the rest. | v1, artık kullanılmıyor |
| `N12_REACT_KARAKONCOLOS_EPITAPH` | `voice.N12_REACT_KARAKONCOLOS_EPITAPH` | ...Tepede boş bir taş. Öyleyse kışın burada alacağı kalmadı. | ...An empty stone on the hill. Then the winter has nothing left to claim here. | v1, artık kullanılmıyor |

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

## v2.0 replikleri (24 Aralık 2026)

`Docs/Lore/Zemheri_Hikaye.md` v2.0 ile ev, aile adları, folklor ve bulmaca kodları korunmuş, ancak **hikâyenin anlamı değişmiştir** (1985'te ağabeyinin adını verip onun yerine geçen kişinin Yusuf olduğu ve oynadığımız Deniz'in 2010 kışında kapıya gelen varlık olduğu kurgusuna geçilmiş; Gece 12 final cevapları ve tepkileri yenilenmiştir).

### Yeni replikler tablosu (`Assets/_Project/Audio/Voice/tr/` ve `en/`)

| ID | Konuşan | TR | EN | Ses |
|---|---|---|---|---|
| `TAPE_04` | Dede | Şimdi doğrusunu söylüyorum. O gece adımı sordu. Hüsrev dedim. Hüsrev abimdi. Sabah eve vardığımda yengem boynuma sarıldı, bana Hüsrev dedi. Muhtar Hüsrev dedi. Bütün köy Hüsrev dedi. Bir tek ayna demedi. Benim adım Yusuf. | Now I will say it right. That night it asked my name. I said Hüsrev. Hüsrev was my brother. When I reached the house at dawn, his wife threw her arms around me and called me Hüsrev. The headman called me Hüsrev. The whole village did. Only the mirror would not. My name is Yusuf. | Zemheri - Dede (`iZRtELwCeARaViBN9yS1`, `tr` + `en`) |
| `TAPE_05` | Dede | O kış kızım çocuğu getirdi. Gece ateş geçti. Uyandım, kapı açıktı, yatak boştu. Sabaha karşı kapı vuruldu. Çocuk karşımda duruyordu. Üstündeki kar erimiyordu. Adını sordum. Deniz, dedi. Biliyordum. Yine de içeri aldım. | That winter my girl brought the child. In the night the fire died. I woke; the door was open and the bed was empty. Before dawn, someone knocked. The child was standing there. The snow on its shoulders was not melting. I asked its name. Deniz, it said. I knew. I let it in anyway. | Zemheri - Dede (`iZRtELwCeARaViBN9yS1`, `tr` + `en`) |
| `WELL_GRANDFATHER_01` | Dede (kuyunun dibinden; Karakoncolos'un taklidi) | Efendim? | Yes...? Yes... You called? | Zemheri - Dede (`iZRtELwCeARaViBN9yS1`, `tr` + `en`; 26 Aralık 2026, `eleven_v4`, 2 deneme, ikincisi seçildi, toplam 128 kredi) |
| `FB_GRANDFATHER_01` | Dede | Gel içeri. Gel... Adın ne senin? | Come inside. Come... What is your name? | Zemheri - Dede (`iZRtELwCeARaViBN9yS1`, `tr` + `en`) |
| `N11_MOTHER_01` | Anne | Deniz? Hat bir gelip bir gidiyor... Dinle beni. O geceden sonra ellerin hiç ısınmadı. | Deniz? The line keeps dropping... Listen to me. After that night, your hands never got warm. | Zemheri - Anne (`6aPWuEzqMuo2yGu0TqKS`, `tr` + `en`) |
| `N11_MOTHER_02` | Anne | On beş yıl bekledim ısınsın diye. Seni yine de sevdim. Bunu bil. | I waited fifteen years for them to. I loved you anyway. I need you to know that. | Zemheri - Anne (`6aPWuEzqMuo2yGu0TqKS`, `tr` + `en`) |
| `END_MOTHER_01` | Anne | ...Deniz? | ...Deniz? | Zemheri - Anne (`6aPWuEzqMuo2yGu0TqKS`, `tr` ve `en` aynı dosya) |
| `WC_GRANDFATHER_01` | Dede | Elif duymasın. Çocuk geri geldi diyeceğiz. ...Geri geldi. | Elif must not hear of it. We will say the child came back. ...Came back. | Zemheri - Dede (`iZRtELwCeARaViBN9yS1`, `tr` + `en`) |
| `WC_MOTHER_01` | Anne | Baba, elleri yine buz gibi. Nefesini de hiç görmüyorum. | Dad, those hands are like ice again. And I never see a breath. | Zemheri - Anne (`6aPWuEzqMuo2yGu0TqKS`, `tr` + `en`) |
| `WC_MOTHER_02` | Anne | Uyurken üstünü açtım. Titremedi bile. Baba... biz kime bakıyoruz? | I pulled the covers off while it slept. Not even a shiver. Dad... who have we been raising? | Zemheri - Anne (`6aPWuEzqMuo2yGu0TqKS`, `tr` + `en`) |
| `WC_GRANDFATHER_02` | Dede | Ben gidince kapı yine çalacak. Bu sefer hangisi içeri girecek, sen söyle. | When I am gone, the door will knock again. This time, you say which one comes in. | Zemheri - Dede (`iZRtELwCeARaViBN9yS1`, `tr` + `en`) |
| `N12_REACT_DENIZ` | Karakoncolos | O ad dolu. | That name is taken. | Zemheri - Karakoncolos (`JtGRvrr1ZYUJcI2n0XbC`, `tr` + `en`) |
| `N12_REACT_HUSREV` | Karakoncolos | Kırk kış bekledi, bunu duymak için. | Forty winters he waited to hear it. | Zemheri - Karakoncolos (`JtGRvrr1ZYUJcI2n0XbC`, `tr` + `en`) |
| `N12_REACT_YUSUF` | Karakoncolos | Onu bugün gömdünüz. | You buried that one today. | Zemheri - Karakoncolos (`JtGRvrr1ZYUJcI2n0XbC`, `tr` + `en`) |
| `N12_REACT_NONAME` | Karakoncolos | Hatırladın. | You remember. | Zemheri - Karakoncolos (`JtGRvrr1ZYUJcI2n0XbC`, `tr` + `en`) |
| `N12_REACT_KARA` | Karakoncolos | Eve dön. | Come home. | Zemheri - Karakoncolos (`JtGRvrr1ZYUJcI2n0XbC`, `tr` + `en`) |
| `CHILD_01` | Çocuk | Sen üşümüyor musun? | Aren't you cold? | Ses yok (yalnızca yazılı) |
| `CHILD_02` | Çocuk | Dede önce kışları sayardı. Sonra o yılı. | Grandpa counted the winters first. Then the year. | Ses yok (yalnızca yazılı) |
| `CHILD_03` | Çocuk | Orası benim yatağımdı. | That was my bed. | Ses yok (yalnızca yazılı) |
| `CHILD_04` | Çocuk | Benim adım Deniz. | My name is Deniz. | Ses yok (yalnızca yazılı) |
| `CHILD_05` | Çocuk | Anne? Ben Deniz. Üşüdüm. | Mom? It's Deniz. I'm cold. | Ses yok (yalnızca yazılı) |

> **Çocuk replikleri (`CHILD_01..CHILD_05`) hakkında açık not:** `CHILD_01..CHILD_05` repliklerinin kasıtlı olarak sesi yoktur. ElevenLabs güvenlik gerekçeleriyle çocuk sesi tasarlamayı reddettiği için çocuk oyunda yalnızca yazılı satırlarla konuşur.

### Mevcut 23 Türkçe repliğin İngilizce (`Assets/_Project/Audio/Voice/en/`) sürümleri

`Docs/Design/EN_Ses_Listesi.md` listesindeki konuşmalı **23** Türkçe repliğin tamamı için İngilizce ses dosyaları üretilmiştir (`eleven_v4`, her biri 1 take):
- **Anne (`6aPWuEzqMuo2yGu0TqKS`, 11 replik):** `N01_CHECK_01`, `N01_CHECK_03`, `N01_DOOR_MOTHER_01`, `N01_DOOR_MOTHER_02`, `N01_DOOR_MOTHER_03`, `N01_MOTHER_01`, `N01_MOTHER_03`, `N01_MOTHER_04`, `N07_FAKE_01`, `N07_FAKE_02`, `N07_FAKE_03`
- **Muhtar (`YHb6hJAXV0V0OhWg9UQu`, 3 replik):** `N03_MUHTAR_01`, `N03_MUHTAR_02`, `N03_MUHTAR_03`
- **Dede (`iZRtELwCeARaViBN9yS1`, 6 replik):** `N07_DOOR_GRANDFATHER_01`, `N07_DOOR_GRANDFATHER_02`, `N07_DOOR_GRANDFATHER_03`, `TAPE_01`, `TAPE_02`, `TAPE_03`
- **Karakoncolos (`JtGRvrr1ZYUJcI2n0XbC`, 3 replik):** `N12_QUESTION_KARAKONCOLOS_01`, `N12_QUESTION_KARAKONCOLOS_02`, `N12_QUESTION_KARAKONCOLOS_03`
- **İstisna:** `N11_UNKNOWN_01` ve `N11_UNKNOWN_02` konuşma değil ses efektidir (nefes ve tarak sürtmesi); İngilizce sürümleri yoktur.

### Yeni ses efektleri (`Assets/_Project/Audio/SFX/`, `eleven_text_to_sound_v3`)

Klasördeki mevcut numaralı varyantlar (`_1.._4`, eksik numaralar üretilmeyen/elenen varyantlardır):
`child_run_wood_1/2/3/4.mp3`, `child_hum_1/2.mp3` (uzaktan müzik kutusu), `nail_tap_glass_2/3/4.mp3`, `cloth_drag_1/2/4.mp3`, `wood_knock_inside_1/2.mp3`, `breath_shiver_old_2/3/4.mp3`, `bone_crack_1/2/4.mp3`, `heavy_thud_above_1/2/3/4.mp3`, `whisper_many_1/2/3.mp3`, `cloth_fall_1/2.mp3`, `claws_ceiling_1/3/4.mp3`, `stones_fall_2/4.mp3`.

### Üretim kaydı (24 Aralık 2026)

| Tarih | Ne | Model | Plan / Not |
|---|---|---|---|
| 2026-12-24 | 23 mevcut konuşmalı repliğin EN sesleri (`Voice/en/`) + 11 yeni v2.0 repliği (`Voice/tr/` ve `Voice/en/`, her biri 1 take; `END_MOTHER_01` iki dilde aynı dosya; `CHILD_01..05` seslendirilmedi) + 12 yeni SFX grubu (34 dosya, `Audio/SFX/`) | `eleven_v4` (konuşma) / `eleven_text_to_sound_v3` (SFX) | ElevenLabs ücretli plan aktif |

## Kapıya gelenler (28 Aralık 2026, `gelistirme` dalı)

Durum: **seslendirildi** (28 Aralık 2026, İsmail'in onayıyla; `eleven_v4`, her cümle 1 deneme, iki dilde toplam 24 dosya, yaklaşık 745 kredi).
Dosyalar: `Voice/tr/<ID>.mp3` ve `Voice/en/<ID>.mp3`. Asset'ler bunlara bağlı, ama ses dosyaları henüz dalda değil: `kapi_sesleri.zip` proje klasörüne çıkarılınca yerlerine gelir. O zamana kadar cümleler altyazıyla görünür. Ton etiketleri: gerçek Muhtar `[breathless]`, `[firmly]`, `[softly]`, `[relieved]`, `[worried]`, `[tired]`; sahte Muhtar `[flat, cold]` ve `[eerie, slowly]`; Karakoncolos `[slowly]`. Kurallar: `Zemheri_Hikaye.md`, "Kapıya gelenler".

| ID | Konuşan | TR | EN | Ses |
|---|---|---|---|---|
| `N03_DOOR_MUHTAR_01` | Muhtar (gerçek) | Evladım, ben muhtar. Bacanın dumanı kesilmişti, ona geldim. | Child, it's the headman. Your chimney had stopped smoking, so I came. | Muhtar (`YHb6hJAXV0V0OhWg9UQu`), nefes nefese |
| `N03_DOOR_MUHTAR_02` | Muhtar (gerçek) | Kapıyı açma. Ben sana zaten açtırmam. | Don't open the door. I would never ask you to. | aynı, kesin |
| `N03_DOOR_MUHTAR_03` | Muhtar (gerçek) | Yaşıyorsan bir seslen, bana yeter. | If you're alive, just call out. That's enough for me. | aynı, yumuşak |
| `N03_DOOR_MUHTAR_04` | Muhtar (cevap verilirse) | Çok şükür. Avlu kapısının yanına odun bıraktım, çıkınca alırsın. | Thank God. I left firewood by the yard door. Take it when you go out. | aynı, rahatlamış |
| `N03_DOOR_MUHTAR_05` | Muhtar (cevap verilirse) | Bir de... kapına kadar küçük ayak izleri var. Çıplak ayak. Bu havada. | One more thing... there are small footprints up to your door. Bare feet. In this weather. | aynı, alçak sesle |
| `N03_DOOR_MUHTAR_06` | Muhtar (susulursa) | Ses yok... Sabah imamla gelirim. | No answer... I'll come back with the imam in the morning. | aynı, kendi kendine |
| `N11_DOOR_MUHTAR_01` | Sahte Muhtar | Evladım, ben muhtar. Odun getirdim. | Child, it's the headman. I brought firewood. | Muhtar sesi, düz ve soğuk (`N07_FAKE` gibi) |
| `N11_DOOR_MUHTAR_02` | Sahte Muhtar | Ellerim dolu. Aç da içeri bırakayım. | My hands are full. Open the door, I'll set it inside. | aynı |
| `N11_DOOR_MUHTAR_03` | Sahte Muhtar (gerçeğine cevap verildiyse) | Demin bana seslenmiştin. Bir daha söyle. | You called out to me before. Say it again. | aynı, yavaş |
| `N11_DOOR_MUHTAR_04` | Sahte Muhtar (verilmediyse) | Seni duyuyorum. Nefes almıyorsun ama duyuyorum. | I can hear you. You're not breathing, but I can hear you. | aynı, yavaş |
| `N12_DOOR_KNOWN` | Karakoncolos (final, taklide cevap verildiyse) | Sesini biliyorum. Bu gece bana cevap verdin. | I know your voice. You answered me tonight. | Karakoncolos (`JtGRvrr1ZYUJcI2n0XbC`) |
| `N12_DOOR_SILENT` | Karakoncolos (final, taklide hiç cevap verilmediyse) | Bütün gece bana cevap vermedin. Şimdi vereceksin. | All night you would not answer me. Now you will. | aynı |
