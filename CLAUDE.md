# CLAUDE.md — Proje Rehberi

> Bu dosya Claude Code'un (CLI ve VS Code) her oturumda okuduğu proje rehberidir.
> Proje adı henüz belli değil; karar verilince `[OYUN_ADI]` yerlerini güncelle.

## Proje özeti

- **Oyun:** `[OYUN_ADI]` — Anadolu folkloruna dayanan, birinci şahıs psikolojik/paranormal korku oyunu.
- **Mekân:** Eski bir köy evi (ve yakın çevresi: avlu, ahır, bodrum vb.). Kapsam dar ve kapalı tutulacak.
- **Süre hedefi:** 1–3 saatlik oynanış.
- **Tek oyunculu.** Multiplayer yok, ağ kodu yazılmayacak.
- **Geliştirici:** Tek kişi (İsmail). Sanat varlıkları (asset) çoğunlukla hazır paketlerden gelecek; Claude kod, sahne kurulumu, ışık/atmosfer ve oyun sistemlerinden sorumlu.

## Tasarım ilkeleri

- Korku **kovalamaca/dövüş** üzerine değil; **atmosfer, ses, paranormal olaylar ve folklor** üzerine kurulu.
- Folklor öğeleri (al karısı, karabasan, cin vb.) saygılı ve araştırılmış şekilde işlenir; kaynak notları `Docs/Lore/` altında tutulur.
- Oyuncu silah kullanmaz. Temel etkileşimler: yürümek, bakmak, objeyle etkileşim, el feneri/gaz lambası, not okuma, envanter (küçük), bulmaca.
- Korku olayları (scare event) veri odaklı tasarlanır: tetikleyici + koşul + olay. Tasarımcı (İsmail) kod yazmadan yeni olay ekleyebilmeli.
- Karanlık atmosfer asset eksikliğini örter: önce ışık, sis, ses ve post-processing; sonra detay.

## Teknik yığın

- **Motor:** Unity 6 (LTS), **URP** (Universal Render Pipeline)
- **Platform:** Önce **Windows / Steam**. Mobil (Android / Google Play) sonraki aşamada; bu yüzden URP ayarları ve kod mobil taşımayı engellememeli.
- **Dil:** C#
- **Giriş:** Unity **Input System** (yeni sistem). Eski `Input.GetKey` kullanılmaz. Klavye-fare + gamepad desteklenir.
- **Kamera:** Cinemachine (birinci şahıs)
- **UI:** UI Toolkit veya uGUI + TextMeshPro (karar verilince güncelle)
- **Yerelleştirme:** Unity **Localization** paketi. Diller: **İngilizce (varsayılan) + Türkçe**. Oyundaki hiçbir metin koda sabit yazılmaz; hepsi String Table'dan gelir.
- **Steam:** Steamworks.NET (başarımlar, bulut kayıt). Steam kodu tek bir sarmalayıcı (`SteamService`) içinde tutulur ve Steam yokken (editörde, mobilde) sessizce devre dışı kalır.
- **Versiyon kontrolü:** Git + GitHub (`gh` CLI kurulu), büyük dosyalar için **Git LFS**.

## Klasör yapısı

```
Assets/
  _Project/            # Bizim yazdığımız her şey burada
    Scripts/
      Core/            # GameManager, SaveSystem, servisler
      Player/          # Hareket, kamera, etkileşim, fener
      Interaction/     # IInteractable, kapılar, çekmeceler, notlar
      Horror/          # Scare event sistemi, paranormal olaylar
      Puzzles/
      UI/
      Audio/
    ScriptableObjects/ # Olay, eşya, not, bulmaca verileri
    Prefabs/
    Scenes/
    Materials/
    Audio/
    Localization/
  ThirdParty/          # Asset Store / Fab / Poly Haven paketleri (dokunulmaz)
Docs/
  Lore/                # Folklor araştırması, hikâye notları
  Design/              # Oyun tasarımı, bölüm akışı
```

## Kod kuralları

- Kod, değişken, sınıf adları ve yorumlar **İngilizce**. Oyuncuya görünen metin her zaman Localization'dan gelir.
- Adlandırma: sınıflar `PascalCase`, private alanlar `_camelCase`, Inspector'a açılan alanlar `[SerializeField] private`.
- `public` alan yerine `[SerializeField] private` + gerekiyorsa property.
- `Update()` içinde `GetComponent`, `Find`, `FindObjectOfType` ve string karşılaştırma yapılmaz; referanslar `Awake`/`Start`'ta önbelleğe alınır.
- Bileşenler arası iletişim için C# event'leri veya ScriptableObject tabanlı event kanalları kullanılır; gereksiz singleton yazılmaz (`GameManager` ve servisler hariç).
- Veri (eşyalar, notlar, korku olayları, bulmacalar) **ScriptableObject** olarak tutulur.
- `ThirdParty/` altındaki dosyalar düzenlenmez; gerekiyorsa sarmalayıcı yazılır.
- Yeni bir sistem yazmadan önce mevcut sistemler kontrol edilir; tekrar eden kod yazılmaz.

## Çalışma şekli (Claude için)

- Büyük bir sistem (kayıt sistemi, scare event sistemi, envanter vb.) eklemeden önce **plan çıkar ve onay iste.**
- İsmail Unity'de yeni sayılır: Editörde elle yapılması gereken adımları (bileşen ekleme, Inspector ayarı, Layer/Tag) **numaralı ve kısa** yaz.
- Unity MCP bağlıysa sahne ve konsol hatalarını oradan kontrol et.
- Sahne veya prefab dosyalarını (`.unity`, `.prefab`) metin olarak elle düzenleme; Unity Editor veya MCP üzerinden değiştir.
- Her anlamlı adımdan sonra commit öner. Commit mesajları İngilizce ve kısa olsun.

## Atmosfer ve teknik notlar

- URP post-processing: Volume ile vignette, film grain, color grading, hafif chromatic aberration (abartmadan).
- Işık: Gerçek zamanlı ışık sayısı düşük tutulur; mümkün olan yerde baked lighting + light probe kullanılır (mobil taşımaya da uygun).
- Ses: Uzamsal (3D) ses kaynakları, ortam sesi katmanları, oda bazlı reverb. Ses en önemli korku aracıdır.
- Performans hedefi: Orta seviye PC'de 1080p / 60 FPS.

## Asset kaynakları ve lisans

- Kullanılan her dış asset `Docs/Credits.md` dosyasına kaynak + lisans ile yazılır.
- Tercih sırası: Poly Haven (CC0) → Fab/Quixel → Unity Asset Store → Sketchfab (sadece CC0/CC-BY).
- Yapay zekâ ile üretilen asset kullanılırsa `Docs/Credits.md`'de işaretlenir (Steam'in yapay zekâ içerik beyanı için gerekli).

## Henüz karar verilmedi

- Oyunun adı ve hikâyenin ana çizgisi
- Hangi folklor varlığının merkezde olacağı
- UI sistemi (UI Toolkit mi, uGUI mu)
- Kayıt sistemi şekli (checkpoint mi, serbest kayıt mı)
