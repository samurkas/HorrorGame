# İlerleme Günlüğü

Yeni bir oturum buradan devam eder. Önce `CLAUDE.md`, `Docs/Lore/Zemheri_Hikaye.md`, sonra bu dosya.

## Aşama 1 — Temel oynanış (gri kutu): TAMAMLANDI

Plan: `Docs/Design/Plan_Asama1.md`

### Yapılanlar
- Cinemachine paketi kuruldu (`com.unity.cinemachine`), TMP Essential Resources içe aktarıldı.
- Girdi: `Assets/_Project/Input/Zemheri_Input.inputactions` (Move, Look, Sprint, Crouch,
  Interact [E], Flashlight [F], Cancel [Esc]; klavye-fare + gamepad).
- Oyuncu (`Scripts/Player/`): `PlayerInputReader`, `FirstPersonController`, `PlayerLook`,
  `PlayerInteractor`, `Flashlight`, `Inventory`.
- Etkileşim (`Scripts/Interaction/`): `IInteractable`, `Door` (kilit + anahtar), `Drawer`
  (çekmece ya da sandık kapağı), `NoteInteractable`, `PickupItem`, `NoteData`/`ItemData` (SO).
- UI (`Scripts/UI/`): `InteractionPromptUI`, `NoteReaderUI`; nişangâh + ipucu + not paneli.
- Sahne: `Assets/_Project/Scenes/House_Blockout.unity` (Build Settings'te tek sahne).
  5 oda + koridor: oturma odası (ocak), mutfak (masa/not, çekmece+anahtar), yatak odası,
  kiler (tarak), dede odası (sandık+yırtık sayfa). Ön kapı kilitli, kiler kapısı anahtarlı.
- Sahne üreticileri (Editor, tekrar çalıştırılabilir; sahneyi sıfırdan kurar):
  menü `Zemheri/Build/House Blockout`, sonra `Zemheri/Build/Player, Props and HUD`.
  Dosyalar: `Assets/_Project/Editor/HouseBlockoutBuilder.cs`, `PlayerAndPropsBuilder.cs`.
  Not: sahneyi elle değiştirdiysen bu menüleri çalıştırma, değişiklikler silinir.

### Doğrulama (MCP ile)
- Console'da hata/uyarı yok. Play modunda: kilitli kapı reddediyor, anahtarla kiler açılıyor,
  çekmece/not/eşya/fener çağrıları beklenen sonucu veriyor, not açılınca hareket kilitleniyor.
- Gerçek klavye/fare hissi (hız, bakış hassasiyeti) henüz insan elinden test edilmedi.

### Bilinen eksikler / notlar
- Ses yok (kapı sesleri vb. Aşama 2-3). Malzemeler düz renk; gerçek doku Aşama 3.
- UI metinleri (ipuçları, not içerikleri) şimdilik asset/sahne içinde İngilizce; Aşama 3'te
  Localization tablosuna taşınacak.
- Çok sayıda gölgeli ışık atlas uyarısı verebilir; Aşama 2'de atmosfer/URP ayarında çözülecek.
- Ekran görüntüleri `Assets/Screenshots/` (git'te yok sayılıyor).

## Sıradaki: Aşama 2 — Korku sistemleri
1. Scare event sistemi (ScriptableObject: tetikleyici → koşul → olay)
2. Kapıdan gelen sesler (ElevenLabs gerektirir; önce kısa deneme, kredi sınırına dikkat)
3. Soğuk/ocak mekaniği
4. Gece yöneticisi
5. Atmosfer: sis, kar, post-processing, ortam sesleri
