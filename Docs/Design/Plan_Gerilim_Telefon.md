# Plan — Gerilim Yönetmeni + Telefon (Aşama 6)

Durum: İsmail onayladı (2026-12-13, "ikisi için planını hazırla, sonra sırasıyla yap").
Hikâye kaynağı `Zemheri_Hikaye.md` (Gece 1: "telefon, zayıf çekim"; anne kapıda taklit edilir).

## A) Gerilim yönetmeni (`TensionDirector`)

**Amaç:** Korku olayları sadece saat çizelgesine bağlı kalmasın; oyuncunun o anki durumuna göre
nefes aldırsın ya da sıkıştırsın. Hikâye olayları (kapı sesi, final) hiç değişmez; yönetmen
yalnızca **ortam havuzundaki** küçük olayları ne zaman oynatacağına karar verir.

1. **Gerilim değeri (0..1)**, her karede yumuşatılarak hesaplanır:
   soğukluk, ocak sönük, dışarıda olmak, fener kapalı (karanlık), fırtına şiddeti,
   kapı sesi sürüyor, can düşük + son korku olaylarından kalan "ürperti" (zamanla söner).
2. **Tempo döngüsü:** `Build` (sakin, baskı birikir) → `Peak` (olay oynandı) → `Relax`
   (olay sonrası zorunlu dinlenme; havuzdan olay çıkmaz).
3. **Havuz olayı seçimi:** Her `ScareEventData` artık `PoolWeight`, `MinTension`,
   `MaxTension`, `Cooldown` alanlarına sahip. Sakin süre uzadıkça olay olasılığı artar;
   gerilim zaten yüksekse (olayın `MaxTension` sınırını aşarsa) olay verilmez. Böylece oyuncu
   sakinken ürpertilir, panikteyken rahat bırakılır.
4. **Her gece** `NightData` içinde `AmbientPool` listesi ve `TensionPace` (sıklık çarpanı) var;
   iş "yeni olay = yeni asset" kuralına uyar (kod gerekmez).
5. **Geri bildirim:** gerilimle artan kalp atışı sesi (üretilmiş), biraz fazladan el titremesi.
6. **Dokunulmayanlar:** zamanlı/bölge olayları, kapı sesi, final sorgusu, jump-scare bütçesi.
7. Test günlüğü: `PlaytestLog` içine `tension_event` yazılır.

## B) Telefon (`PhoneSystem`)

**Fikir:** Deniz'in telefonu elinde. Köyde çekim yok denecek kadar zayıf; yalnızca birkaç
noktada çeker (en iyisi **ön kapının yanında**). Aramalar çekim yeterliyse akar, çekim giderse
kopar; oyuncu çekim noktasına gidip geri arar.

1. **Tuş:** `T` (gamepad: D-pad yukarı). Telefonu kaldırır/indirir; çalarken açar; kapı sesi
   sürerken ve çekim varsa "anneyi ara" kontrolü yapar.
2. **Çekim:** `PhoneSignalZone` (küre + düşüş) sahneye konur; fırtına çekimi düşürür,
   `NightData.PhoneSignal` gece bazında ölçekler (Gece 12 = 0, telefon ölü).
3. **Arama verisi:** `PhoneCallData` ScriptableObject (arayan, repliklerin kayıtları, gereken
   çekim, bitince bayrak, sahte arama mı?). Olay tetikleme: yeni `ScareActionType.RingPhone`.
4. **Gece planı:**
   - Gece 1 — **Anne** arar: İstanbul'da, yollar kapalı, sabah arar. (Gece yarısı kapıdaki
     "yolda kaldım" sesi artık bir **yalan** olarak sezilebilir.) Bayrak `call_mother_1`.
   - Gece 1 (kapı sesi sürerken) — oyuncu anneyi arayabilir: anne uykulu, evde. Bayrak
     `mother_checked`. Telefon sesi hedefi gürültüyle ürkütür (el titremesi artar).
   - Gece 3 — **Muhtar** arar: yol açılmadı, "defteri oku, tarakları sakla". `call_muhtar_3`.
   - Gece 7 — "Anne" yeniden arar ama açınca ses **taklit**: ("Deniz, aç kapıyı"). Cevap
     verildiyse korku + sonraki olay. `answered_fake_call`.
   - Gece 11 — **Bilinmeyen numara**: ahizede yalnızca nefes ve tarak sesi.
   - Gece 12 — telefon ölü (çekim 0).
5. **Seslendirme:** İlk sürüm altyazı + üretilmiş çalma / parazit sesi. Replik ID'leri
   `Diyaloglar.md` içinde; ElevenLabs üretimi kredi onayından sonra (CLAUDE.md kuralı).
6. **UI:** Sağ altta küçük telefon paneli: çekim çubukları, arayan adı, durum, pil.

## Dosyalar
`Scripts/Horror/TensionDirector.cs`, `Scripts/Phone/{PhoneSystem,PhoneCallData,PhoneSignalZone,PhoneUI}.cs`,
`ScareEventData`/`NightData`/`ScareDirector`/`PlayerInputReader`/`ProceduralAudio` küçük eklemeler,
`Editor/Phase6Builder.cs`, `Strings.txt`, `Zemheri_Input.inputactions` (Phone eylemi).
