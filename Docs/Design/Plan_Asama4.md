# Aşama 4 — Yayın hazırlığı (plan)

1. **Kayıt sistemi:** `SaveSystem` (gece indeksi + hikâye bayrakları; gece başında/sonunda otomatik). Zaten PlayerPrefs'te tutuluyor; Devam / Yeni oyun mantığı eklenir.
2. **Ayarlar:** `GameSettings` (ses, fare hassasiyeti, dil) + `SettingsPanel` (hem ana menüde hem duraklatmada).
3. **Ana menü:** `MainMenu.unity` (Devam, Yeni oyun, Ayarlar, Credits, Çıkış). Build Settings: MainMenu=0, House_Blockout=1.
4. **Duraklatma menüsü:** Esc → Devam / Ayarlar / Ana menü.
5. **Credits ekranı:** `Docs/Credits.md` ile uyumlu, yerelleştirilmiş, yapay zekâ beyanı dahil.
6. **Steamworks:** `SteamService` sarmalayıcısı (`STEAMWORKS_NET` tanımı yokken sessizce devre dışı). Paketi eklemek İsmail'in adımı.
7. **Yerelleştirme kontrolü + performans + build:** eksik anahtar taraması, kalite ayarları, Windows build denemesi.
8. **Steam sayfası metinleri:** `Docs/Design/Steam_Sayfasi.md` (yapay zekâ beyanı dahil).
