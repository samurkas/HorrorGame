# CLAUDE.md — ZEMHERİ Proje Rehberi

> Claude Code (öncelikle **CLI**) her oturumda bu dosyayı okur. Hikâyenin ayrıntıları
> `Docs/Lore/Zemheri_Hikaye.md` içindedir — hikâyeyle ilgili her işten önce onu oku.

## Proje özeti

- **Oyun:** ZEMHERİ — Anadolu/Karadeniz folklorundaki **Karakoncolos** inanışına
  dayanan, birinci şahıs, psikolojik/paranormal korku oyunu.
- **Hikâye:** Dedesinin cenazesi için Doğu Anadolu – Doğu Karadeniz geçidindeki karlı bir dağ
  köyüne (**Kardere**) dönen şehirli torun (**Deniz**), tipide köy evinde mahsur kalır.
  Zemherinin son gecesinde sevdiklerinin sesiyle kapıya gelen Karakoncolos'a karşı elinde yalnızca dedesinin
  beş kuralı vardır; beşincisinin üstü çizilmiştir. Ayrıntı: `Docs/Lore/Zemheri_Hikaye.md` (v2.0).
- **Mekân:** Tek bir köy evi + avlu, ahır, kiler, bodrum. Kapsam dar ve kapalı.
- **Yapı:** Tek ve kesintisiz bir gece (23.00–03.00), olaylarla ilerleyen beş bölüm. Her bölüm oyuncuya bir
  kuralı bozdurur. Teknik tasarım: `Docs/Design/Yeniden_Tasarim.md`.
- **Süre hedefi:** 1–3 saat. **Tek oyunculu**, ağ kodu yok.
- **Geliştirici:** Tek kişi (İsmail), Unity'de yeni. Claude kod, sahne kurulumu,
  ışık/atmosfer, oyun sistemleri ve **asset bulma/indirme** işlerinden sorumlu.

## İsmail'in beklentileri (öncelik sırasıyla)

1. Oyun **hikâye odaklı** olacak; her sistem hikâyeye hizmet etmeli. Hikâye dokümanı tek
   kaynaktır, değişiklik önce orada yapılır.
2. **Ücretsiz asset'ler** Claude tarafından bulunacak, **doğrudan proje klasörüne
   indirilecek** ve oradan kullanılacak (bkz. "Asset iş akışı").
3. Geliştirme aşama aşama yapılacak (bkz. "Yol haritası"); her aşama bitmeden diğerine
   geçilmez.
4. Ana araç **Claude Code CLI** (proje klasöründe `claude`). Kod düzenlemeleri için
   VS Code eklentisi de kullanılabilir.

## Yol haritası

Durum işaretlerini (☐ / ☑) her aşama bitince güncelle.

**Aşama 1 — Temel oynanış (gri kutu)**
- ☑ Birinci şahıs kontrolcü: yürüme, koşma, eğilme, bakma (Input System + Cinemachine)
- ☑ El feneri / gaz lambası (açma-kapama, titreme)
- ☑ Etkileşim sistemi: kapı, çekmece, sandık, not/defter okuma, eşya alma
- ☑ Küplerle 3–5 odalı gri kutu köy evi (`Assets/_Project/Scenes/House_Blockout.unity`)

**Aşama 2 — Korku sistemleri**
- ☑ Scare event sistemi (tetikleyici → koşul → olay), ScriptableObject tabanlı
- ☑ Kapıdan gelen sesler sistemi (ses + "kapıyı açma/cevap verme" kararı)
- ☑ Soğuk/ocak mekaniği (ocaktan uzaklaşınca soğuk efekti, ocağı yanık tutma)
- ☑ Gece (bölüm) yöneticisi: her gece evin durumunu değiştirir
- ☑ Atmosfer: sis, kar/tipi parçacıkları, URP post-processing, ortam sesleri

**Aşama 3 — İçerik**
- ☑ Asset'lerle gerçek ev (doku, mobilya, eşya) — Poly Haven CC0 modelleri, `ModelDecorBuilder`
- ☑ Defter/not sistemi ve hikâye metinleri (TR + EN)
- ☑ Diyalog metinleri (`Docs/Lore/Diyaloglar.md`) ve ElevenLabs seslendirmesi (TR + EN; çocuk bilerek sessiz, yalnızca yazı)
- ☑ Bulmacalar ve ritüeller (taraklar, kuymak, ocak)
- ☑ Final sorgusu ve sonlar

**Aşama 4 — Yayın hazırlığı**
- ☑ Ana menü, ayarlar, kayıt sistemi (gece başında otomatik kayıt)
- ☑ Yerelleştirme kontrolü, build (FPS ölçümü İsmail'in makinesinde yapılacak)
- ☐ Steamworks entegrasyonu: `SteamService` + metin taslağı hazır; Steamworks.NET paketi ve AppID bekliyor (`Docs/Design/Steam_Sayfasi.md`)
- ☑ Credits ekranı ve lisans kontrolü (`Docs/Credits.md`)

## Teknik yığın

- **Motor:** Unity 6 (6000.7 LTS), **URP**. Proje: `C:\Users\ismailPC\develop\HorrorGame`
- **Platform:** Önce **Windows / Steam**. Mobil (Android) sonraki aşama; kod ve URP ayarları
  mobil taşımayı engellememeli.
- **Dil:** C#
- **Giriş:** Unity **Input System** (yeni). Eski `Input.GetKey` kullanılmaz. Klavye-fare + gamepad.
- **Kamera:** Cinemachine (birinci şahıs)
- **UI:** uGUI + TextMeshPro (aksi kararlaştırılmadıkça)
- **Yerelleştirme:** Unity **Localization** paketi. Diller: İngilizce (varsayılan) + Türkçe.
  Oyuncuya görünen hiçbir metin koda sabit yazılmaz.
- **Steam:** Steamworks.NET, tek bir `SteamService` sarmalayıcısı içinde; Steam yokken sessizce
  devre dışı kalır.
- **Versiyon kontrolü:** Git + Git LFS, GitHub: `samurkas/HorrorGame` (private). `gh` CLI kurulu.

## Klasör yapısı

```
Assets/
  _Project/              # Bizim yazdığımız her şey
    Scripts/
      Core/              # GameManager, NightManager, SaveSystem, servisler
      Player/            # Hareket, kamera, etkileşim, fener, soğuk
      Interaction/       # IInteractable, kapılar, çekmeceler, notlar
      Horror/            # Scare event sistemi, kapı sesleri, Karakoncolos davranışı
      Puzzles/           # Ritüeller, taraklar, final sorgusu
      UI/
      Audio/
    ScriptableObjects/   # Olay, eşya, not, gece verileri
    Prefabs/
    Scenes/
    Materials/
    Audio/
    Localization/
  ThirdParty/            # İndirilen dış asset'ler (kaynak adına göre alt klasör)
    PolyHaven/
    AmbientCG/
    Sonniss/
    AssetStore/
Docs/
  Lore/                  # Zemheri_Hikaye.md, Kaynaklar.md
  Design/                # Gece akışları, ev planı, bulmaca tasarımları
  Credits.md             # Tüm dış asset'ler ve lisansları
Tools/                   # Asset indirme betikleri vb. (Unity dışı)
```

## Asset iş akışı (Claude'un sorumluluğu)

**Kural:** Claude asset'i **bulur, indirir, projeye yerleştirir, `Docs/Credits.md`'ye yazar**.
İndirme betikleri `Tools/` altında tutulur, böylece tekrarlanabilir.

### İzinli lisanslar
- ✅ **CC0** (tercih edilen) — atıf gerekmez
- ✅ **CC-BY** — sadece `Docs/Credits.md` ve oyun içi credits'e atıfla
- ✅ Unity Asset Store ücretsiz paketleri (Standard EULA), Sonniss GDC bundle (royalty-free)
- ❌ **CC-BY-NC, CC-BY-ND, "editorial only", lisansı belirsiz** her şey — kullanılmaz
- ❌ Telifli oyun/film içerikleri, marka logoları

### Kaynaklar (öncelik sırası)
1. **Poly Haven** — CC0 dokular, HDRI, modeller. Public API: `https://api.polyhaven.com`
   (`/assets?type=textures|models|hdris`, `/files/{id}`). API kullanıldığı için oyun
   credits'ine "Powered by Poly Haven" yazılır.
2. **ambientCG** — CC0 PBR dokular. API: `https://ambientcg.com/api/v3/assets`
3. **Kenney**, **Quaternius** — CC0 modeller (manuel zip indirme sayfaları)
4. **ElevenLabs** (MCP üzerinden) — karakter sesleri ve özel ses efektleri; ayrıntı
   "Seslendirme" bölümünde. Çıktılar `Assets/_Project/Audio/` altına, `Credits.md`'de
   "AI: ElevenLabs" olarak işaretli.
5. **Sonniss GDC Audio Bundle** — royalty-free ses efektleri (büyük; İsmail manuel indirir,
   Claude gereken dosyaları seçip `ThirdParty/Sonniss/` altına kopyalar)
6. **Freesound** — sadece CC0 veya CC-BY olanlar
7. **Unity Asset Store** — ücretsiz paketleri İsmail hesabıyla Package Manager'dan ekler;
   Claude hangi paketin alınacağını önerir

### İndirme kuralları
- Windows'ta PowerShell + `curl.exe` veya `Invoke-WebRequest` kullan.
- Dokular için **2K** çözünürlük varsayılan (performans + depo boyutu); yakın plan
  kahramanlık objeleri için 4K'ya izin iste.
- Her asset kendi klasörüne: `Assets/ThirdParty/<Kaynak>/<asset_adı>/`
- İndirdikten sonra: URP malzemesi oluştur (Lit shader, normal map'i "Normal Map" olarak
  işaretle), `Docs/Credits.md`'ye satır ekle, commit at.
- Büyük toplu indirme yapmadan önce listeyi İsmail'e göster.
- Tema: Doğu Anadolu köy evi, kış — ahşap, kerpiç/sıva, taş, kilim, bakır kaplar, soba/tandır,
  gaz lambası, kar, çam ağaçları, gece gökyüzü HDRI.

## Tasarım ilkeleri

- Korku kovalamaca değil; **atmosfer, ses, karar verme (kapıyı açma/cevap verme) ve folklor**.
- Folklor saygılı ve araştırılmış işlenir; kaynaklar `Docs/Lore/Kaynaklar.md`'de.
- Oyuncu silah kullanmaz. Etkileşimler: yürümek, bakmak, objeyle etkileşim, fener/lamba,
  defter okuma, küçük envanter, ritüeller, bulmacalar.
- Korku olayları **veri odaklı**: İsmail kod yazmadan yeni olay ekleyebilmeli.
- Önce ışık, sis, ses ve post-processing; sonra detay. Karanlık asset eksikliğini örter.
- Jump scare az ve hak edilmiş (gece başına en fazla 1–2).

## Kod kuralları

- Kod, sınıf/değişken adları ve yorumlar **İngilizce**.
- Sınıflar `PascalCase`, private alanlar `_camelCase`, Inspector alanları `[SerializeField] private`.
- `Update()` içinde `GetComponent` / `Find` / string karşılaştırma yok; referanslar
  `Awake`/`Start`'ta önbelleğe alınır.
- Bileşenler arası iletişim: C# event'leri veya ScriptableObject event kanalları. Gereksiz
  singleton yok (`GameManager` ve servisler hariç).
- Veri (eşya, not, gece, korku olayı) **ScriptableObject** olarak tutulur.
- `ThirdParty/` altındaki dosyalar düzenlenmez; gerekiyorsa sarmalayıcı/kopya yapılır.
- Yeni sistem yazmadan önce mevcut sistemleri kontrol et.

## Bağlı araçlar (MCP / eklentiler)

- **UnityMCP** (MCP for Unity, CoplayDev, HTTP `127.0.0.1:8080`): Sahne, GameObject,
  bileşen, asset ve Console işlemleri. Bağlanamazsa İsmail'e Unity'de
  **Window → MCP for Unity → Toggle MCP Window (Ctrl+Shift+M) → Start Server** yaptırt.
- **Unity eklentisi** (`unity@unity-agent-plugin`, resmî): Unity skill'leri (`/unity:`).
  Unity işlerinde önce ilgili skill'i kullan.
- **blender** (MCP for Blender, `localhost:9876`): Basit modeller, sahne taslağı, Poly Haven
  asset'leri. Blender açık ve eklenti "Connected" olmalı. Blender'dan Unity'ye aktarım
  FBX/GLB ile `Assets/_Project/Models/` altına.
- **elevenlabs**: Seslendirme ve ses efektleri (bkz. "Seslendirme" bölümü).
- claude.ai bağlantıları bu projede kapalı (`.claude/settings.local.json`).

## Çalışma şekli (Claude için)

- Büyük bir sistem eklemeden önce **plan çıkar ve onay iste**.
- İsmail Unity'de yeni: Editör'de elle yapılacak adımları **numaralı ve kısa** yaz.
- İsmail'e bilgisayarında çalıştıracağı komutları **tek tek** ver: ne çıktı beklendiğini,
  neye bakacağını ve sonuca göre sıradaki komutu söyle.
- Unity MCP bağlıysa sahne ve konsol hatalarını oradan kontrol et.
- `.unity` / `.prefab` dosyalarını metin olarak elle düzenleme; Editor veya MCP kullan.
- Her anlamlı adımdan sonra commit at (mesajlar İngilizce, kısa) ve uygun yerlerde `git push`.
- Bir aşama bitince bu dosyadaki yol haritasını güncelle.

## İş dağıtımı (subagent'lar)

Ana oturum (Opus) işi böler, sonucu denetler ve commit atar. Agent'lar `.claude/agents/` altındadır:

- `haiku-scout`: salt okunur arama ve özet.
- `sonnet-coder`: C# yazımı. Terminali yok, commit atamaz.
- `gemini-neon` (zor analiz, büyük kod) ve `gemini-carbon` (toplu, tekrarlı iş): `agy` ile çalışır.

Kurallar: Her agent'a sahip olduğu dosyalar açıkça yazılır, iki agent aynı dosyaya dokunmaz. Unity Editor'ü,
derlemeyi, testi ve git'i yalnızca ana oturum kullanır. Agent'ın "bitti" demesi kanıt değildir: `git diff` okunur,
Console ve Play mode kontrol edilir. Küçük işler dağıtılmaz.

## Atmosfer ve teknik notlar

- URP post-processing: vignette, film grain, color grading (soğuk mavi gece / sıcak turuncu
  ocak ışığı kontrastı), hafif chromatic aberration.
- Işık: Az sayıda gerçek zamanlı ışık; baked lighting + light probe (mobil taşımaya uygun).
- Ses: Uzamsal (3D) ses, katmanlı ortam sesi (rüzgâr, tipi), oda bazlı reverb.
- Performans hedefi: Orta seviye PC'de 1080p / 60 FPS.

## Seslendirme — ElevenLabs (yapay zekâ)

- Karakter sesleri (kapıdaki anne/dede sesleri, telefon konuşmaları, Karakoncolos'un
  soruları) **ElevenLabs** ile üretilir. Claude Code'a ElevenLabs MCP bağlı
  (`claude mcp add --transport http elevenlabs https://api.elevenlabs.io/v1/mcp`).
- **Lisans:** İsmail'in **ücretli ElevenLabs üyeliği var (Aralık 2026'dan itibaren)**.
  Oyuna konacak her ses abonelik aktifken üretilmelidir; abonelik dışında üretilen
  sesler ticari kullanılamaz. Üretim öncesi aboneliğin aktif olduğunu kontrol et.
  Plan durumu değişirse bu satırı güncelle.
- **Kullanım alanları:**
  - ✅ **Karakter sesleri** (ana kullanım)
  - ✅ **Ses efektleri** (ElevenLabs Sound Effects): Sonniss/Freesound'da bulunamayan özel
    sesler için (ör. tarak sürtme, kapıda tırnak, değişen fısıltılar)
  - ⚠️ **Müzik** (Eleven Music): Kullanmadan önce güncel Eleven Music koşullarını kontrol et
    (oyun kullanımıyla ilgili kısıtlamalar olabilir). Varsayılan: CC0 kaynaklar.
- **Kredi bütçesi:** Her üretimden önce tahmini karakter/kredi kullanımını söyle; toplu
  üretim öncesi İsmail'den onay al.
- **Ses klonlama:** Gerçek bir kişinin sesi **yalnızca o kişinin açık izniyle**
  klonlanır. Ünlü/tanınmış kişi sesi asla kullanılmaz. Tercihen Voice Design ile
  sıfırdan ses tasarlanır.
- Diyalog metinleri önce `Docs/Lore/Diyaloglar.md` dosyasına yazılır (TR + EN), İsmail
  onaylar, sonra seslendirilir. Her repliğin bir ID'si olur (ör. `N01_DOOR_MOTHER_01`).
- Çıktılar: `Assets/_Project/Audio/Voice/<dil>/<ID>.wav` (ör. `tr/N01_DOOR_MOTHER_01.wav`).
- Hangi sesin hangi ses kimliğiyle (voice) ve ayarla üretildiği
  `Docs/Lore/Diyaloglar.md`'de tutulur, böylece aynı karakter hep aynı sesle konuşur.
- "Taklit edilmiş ses" hissi için ham ses Unity'de efektlerle işlenir (Audio Mixer:
  hafif perde kaydırma, reverb, low-pass — kapı arkasından geliyormuş gibi).
- Kredi harcamamak için: önce kısa deneme, onaydan sonra toplu üretim.

## Yapay zekâ ve Steam

- Yapay zekâ ile üretilen her içerik (ses, görsel, model, metin) `Docs/Credits.md`'de
  işaretlenir; Steam mağaza sayfasında beyan edilir (ör. "This game uses AI-generated
  voice performances (ElevenLabs).").

## Henüz karar verilmedi (Açık işler)

- Steam Direct AppID, mağaza capsule görselleri ve oynanış fragmanı (`Docs/Design/Steam_Sayfasi.md`)
- v2 gecesinin oynanış denemesi: korku temposu, bulmaca ipuçları, zorluk (`Docs/Design/Gece_Raporu.md`)
- *(Oyun adı **ZEMHERİ**, köy adı **Kardere**, ev planı `Docs/Design/Ev_Plani.md`, kayıt sistemi ve final sorgusu metinleri `Docs/Lore/Zemheri_Hikaye.md` v2.0 ile kesinleşti.)*
