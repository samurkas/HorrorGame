# Plan — Aşama 3: İçerik

Hedef: Gece 1'den Gece 12'ye oynanabilir hikâye. Her adım ayrı commit; adım bitmeden sonrakine geçilmez.

## Adımlar

1. **Yerelleştirme altyapısı** — Unity Localization paketi, EN (varsayılan) + TR. Oyuncuya görünen
   tüm metin (not, altyazı, HUD, başlık kartları, ipuçları) String Table'dan gelir.
   Mevcut `NoteData`, `DoorVoiceData`, `HudMessages` çağrıları tabloya taşınır.
2. **Defter / not içeriği** — Dedenin defteri (Hüsrev): gece başına sayfalar (TR+EN), yırtık sayfalar,
   Yusuf'un eşyaları, köy kaydı. Sahneye yerleştirme (`Docs/Design/Notlar.md` listesi).
3. **Gece 3 — Tarak:** 4 demir tarak (ahır/kiler/odalar), sandığa kilitleme bulmacası, pencerede kısa görünme.
   Yeni: `CombPickup` (ItemData + sayaç), `CombChest` (hepsi konunca kilitlenir, gece hedefi).
4. **Gece 7 — Kuymak:** Mutfakta kuymak hazırlama (malzeme topla → ocakta pişir), eşiğe bırakma,
   elektrik kesilir (yalnız gaz lambası/ocak), kapıda dedenin sesi.
5. **Gece 11 — Yusuf:** Bodrum odası (yeni mekân), Yusuf'un eşyaları, fotoğraf, köy kaydı; gerçek açığa çıkar.
6. **Gece 12 — Sorgu:** `InterrogationSystem`: üç soru (ad / nereden / nereye), cevap seçenekleri
   bulunan ipuçlarına bağlı; sonlar: Hüsrev (iyi), Deniz, Kapı, (gizli) Yusuf.
7. **Ses:** Dede ve Karakoncolos sesleri (Voice Design), İngilizce anne sesleri. Bütçe < 20.000 karakter.
8. **Ev detayı:** gerçek dokulu kapı/mobilya, ahır + avlu geçişi. Poly Haven CC0.
9. **Kapanış:** Ilerleme.md, CLAUDE.md işaretleri, commit + push.

## Kararlar / kısıtlar
- Her gece = `NightData` asset'i + olay listesi; yeni kod yalnızca yeni mekanikler için.
- Hikâye dokümanı kaynak; önemli sapma olursa önce orada yazılır.
- Jump scare gece başına ≤ 2.
- Final cevapları (Gece 12) ipuçlarıyla açılır: ad = Hüsrev (defter), nereden = ?, nereye = ?
  (cevaplar `Docs/Design/Final_Sorgu.md` içinde sabitlenecek).
