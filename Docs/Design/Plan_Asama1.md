# Aşama 1 Planı — Temel Oynanış (Gri Kutu)

Hedef: Küplerle kurulmuş 3–5 odalı köy evinde, birinci şahıs gezinti + fener + etkileşim.
Hikâye bağı: Gece 1'in omurgası (ev tanıtımı, ocak, fener, kapı, defter).

## Sıra

1. **Paketler:** Cinemachine (3.x) kurulumu. Input System zaten kurulu.
2. **Girdi:** `Assets/_Project/Input/Zemheri_Input.inputactions` (Move, Look, Sprint, Crouch,
   Interact, Flashlight; klavye-fare + gamepad). Varsayılan `InputSystem_Actions` dokunulmaz.
3. **Oyuncu** (`Scripts/Player/`): `PlayerInputReader`, `FirstPersonController`
   (CharacterController: yürü/koş/eğil), `PlayerLook` (kamera bakışı), `PlayerInteractor`
   (ekran ortasından ışın, ipucu metni olayı).
4. **Fener / gaz lambası** (`Player/Flashlight`): aç/kapa, titreme (veri: ayarlanabilir
   parametreler).
5. **Etkileşim** (`Scripts/Interaction/`): `IInteractable`, `Door` (menteşe), `Drawer`
   (çekmece/sandık kapağı), `NoteInteractable` + `NoteData` (ScriptableObject), `PickupItem`
   + `ItemData` (SO) + minimal `Inventory`.
6. **UI** (`Scripts/UI/`): ekran ortası nişangâh noktası, etkileşim ipucu, not okuma paneli
   (TextMeshPro). Metinler şimdilik SO içinde; yerelleştirme Aşama 3'te tabloya taşınır
   (hardcode yok kuralı: UI metinleri kod içinde değil, veri/ScriptableObject'te).
7. **Gri kutu ev** (`Scenes/House_Blockout.unity`): Giriş/oturma odası (ocak), mutfak,
   yatak odası, kiler, koridor + dış kapı. Küp/plane + basit malzeme. Işık: loş, tek ocak
   ışığı + fener.
8. **Test:** Console temiz, Play Mode duman testi (MCP ile), commit + push.

## Kararlar

- CharacterController (Rigidbody değil): basit, mobil taşımaya uygun.
- Etkileşim arayüz tabanlı; yeni eylemler yeni sınıf olarak eklenir.
- Singleton yok; bileşenler olaylarla konuşur.

## Bitiş ölçütü

Play'e basınca: ev içinde yürünür, kapılar/çekmeceler açılır, not okunur, eşya alınır,
fener açılıp kapanır, Console'da hata yok.
