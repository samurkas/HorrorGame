# Aşama 2 Planı — Korku Sistemleri

Hedef: Gece 1'i oynanabilir kılan korku omurgası: ocak/soğuk baskısı, zamanlı korku olayları,
kapıdan gelen sesler ve "aç / cevap ver / yok say" kararı, atmosfer.

## Sistemler

1. **Soğuk / ocak** — `Stove` (yakıt, odun ekleme), `ColdSystem` (sıcaklık 0..1), `ColdUI`
   (buz/vinyet), nefes buharı. Soğudukça eller titrer, fener titrer. Sıcaklık 0'da uzun süre
   kalırsan donarak ölürsün (son "Donma").
2. **Scare event sistemi (veri odaklı)** — `ScareEventData` (ScriptableObject): tetikleyici
   (gece saati / bölge / elle) + koşul (ocak yanık mı) + eylem listesi (`ScareAction`: ses çal,
   kapı çalma, fener/ışık titret, kapı çarp, altyazı, titreme, kapı sesi başlat). Kod yazmadan
   yeni olay = yeni asset. `ScareDirector` çalıştırır, `ScareZone` bölge tetikler.
3. **Kapıdan gelen sesler** — `DoorVoiceData` + `DoorVoiceSystem`: kapı çalınır, tanıdık ses
   çağırır. Oyuncu: **E** = kapıyı açmayı dener (kötü son "Kapı"), **R** = cevap verir (sonuç:
   korku/titreme + ek olay), hiçbir şey yapmazsa ses sabrı tükenip gider (başarı).
4. **Gece yöneticisi** — `NightData` + `NightManager`: gece numarası (1, 3, 7, 11, 12),
   süre, fırtına şiddeti, ocak yanma çarpanı, olay listesi. Gece sonunda geçiş ekranı ve
   sonraki geceye geçiş. Şimdilik Gece 1 içerikli; diğerleri iskelet.
5. **Atmosfer** — Procedural geçici sesler (rüzgâr, ocak çıtırtısı, kapı vurma; gerçek ses
   Aşama 3 + Sonniss/ElevenLabs), pencere dışı kar parçacıkları, nefes buharı, mevcut
   sis + post-processing.
6. **Diyaloglar** — `Docs/Lore/Diyaloglar.md` (TR+EN, ID'li). ElevenLabs ile kısa deneme.

## Kararlar
- Singleton yok: `NightManager` ve `ScareDirector` sahne referanslarıyla çalışır.
- Olay verisi SO; sahne bağlantıları (kapı, ışık) `ScareDirector` içindeki "anchor" listesiyle
  isimle bulunur.
- Sesler geçici üretilir (kodla), böylece sistem ses dosyası olmadan test edilebilir.

## Bitiş ölçütü
Play'e bas: gece 1 başlar → ocak yanık tutulmalı → gece ilerleyince rüzgâr artar → kapı çalınıp
ses çağırır → karar ver → gece süresi dolunca Gece 1 biter. Console temiz.
