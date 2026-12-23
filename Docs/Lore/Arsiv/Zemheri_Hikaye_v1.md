# ZEMHERİ — Hikâye Dokümanı (Story Bible)

> Oyun adı: **ZEMHERİ** (kesinleşti). Durum: **v1.0 — Tek Kaynak**.
> Bu belge hikâyenin tek kaynağıdır; değişiklikler önce burada yapılır, sonra bağlı tasarım dokümanlarına ve oyuna taşınır.

## Tek cümlelik özet

Dedesinin cenazesi için Doğu Anadolu – Doğu Karadeniz geçidindeki karlı bir dağ köyü mezrasına dönen şehirli torun **Deniz**, tipide dedesinin evinde mahsur kalır; zemherinin on iki gecesinde kapıya gelip sevdiklerinin sesiyle onu çağıran **Karakoncolos**'tan, dedesinin kırk yıl önce verdiği yanlış bir cevabın bedelini çözerek kurtulmaya çalışır.

---

## Mekân ve Bölge

- **Köy / Mezra adı:** **Kardere** — Doğu Anadolu ile Doğu Karadeniz geçiş kuşağında (yüksek dağ geçidi), kışın yolları tipi ve çığla kapanan dağ köyü.
- **Ev:** Köy merkezinin birkaç kilometre üstünde, orman sınırında tek katlı taş-ahşap bir dağ evi + ahır altında bodrum ve kapalı tavan arası/dam boşluğu. Bu konum hem sert zemheri tipisini hem Doğu Karadeniz–Anadolu **Karakoncolos / kuymak / demir yün tarağı** folklorunu doğal biçimde birleştirir; ayrıca tipide yaya olarak köye inmeyi ölümcül kılar.
- **Ön kapı vs. Avlu kapısı:**
  - **Ön kapı (`Door_Front`):** Eve kabul eşiğidir; Gece 12'ye kadar kilitli kalır ("kapıyı açma" kuralı bozulmaz).
  - **Avlu kapısı (`Door_Yard`):** Koridorun batı ucunda, odun ve kuyu işleri için kullanılan arka çıkıştır. Eşikte Hüsrev'in çaktığı eski demir koruması ve içeride yanan ocağın etkisi yüzünden yaratık kapı kapalıyken içeri giremez; ancak kapı açık bırakılırsa eşiğe dayanır. Dışarısı ölümcül soğuktur (~60–70 sn içinde donma riski; can çubuğu yalnızca dışarıdayken veya can eksikken görünür).

---

## Folklor temeli (gerçek inanış ve uyarlama)

Oyundaki temel kurallar gerçek Anadolu/Karadeniz **Karakoncolos** inanışlarından beslenir; final sorgusunun cevapları ise Hüsrev'in kırk yıllık borcuna uyarlanmıştır (folklor saygılı ve karikatürleştirilmeden işlenir, kaynaklar: `Docs/Lore/Kaynaklar.md`):

| İnanış | Oyundaki karşılığı |
|---|---|
| Karakoncolos kışın en sert dönemi olan **zemheri**de, özellikle **On İki Gece** döngüsünde ortaya çıkar | Oyun zemherinin 12 gecelik kırılma döngüsünde (seçilmiş geceler: Gece 1, 3, 7, 11, 12) geçer |
| Kapının önüne gelip evden birinin **adını seslenir**, insanı **taklit edebilir** | Kapıdan gelen tanıdık sesler (anne, dede) ve geçmişte öğrendiği bebek ağlaması; kapıyı açmamak ve cevap vermemek |
| Rastladığına **"Adın ne? Nereden gelip nereye gidiyorsun?"** diye sorar; geleneksel koruyucu cevaplar *"kara"* kelimesi içerir (ör. *"Karasu'dan gelip Karadağ'a giderim"*), yanlış cevaba **demir yün tarağıyla** vurur | Final sorgusu (Gece 12): Geleneksel *"kara"* inanışı İnanış Kartı'nda anılır; oyunda ise kırk yıllık borç yüzünden cevaplar Hüsrev'in sırrına ve oyun boyunca toplanan kanıtlara bağlanır |
| Evlerdeki ağır **demir yün tarakları** zemheride saklanır | Evde kalan 4 demir tarağı bulup mutfaktaki sandığa kilitleme görevi (Gece 3) |
| Kapıya **kuymak** (mısır unu, tereyağı, peynir) bırakılır | Ritüel: Gece 7'de eşiğe sıcak kuymak bırakma |
| Gelişini **fırtına / tipi** haber verir | Tipi şiddetlendikçe tehlike artar; Gece 3 sonrası çığ yolu ve hatları kapatır |
| **Ateşten** korkar; zemheri döngüsü bitip havalar dönünce çekilir | Ocak sürekli yanık tutulmalı; Gece 12'de borç kapandığında sabah güneş açar ve çatıdan karlar çözülür |

- **Görünüm ilkesi:** Karakoncolos neredeyse hiç tam görünmez (sis, kar, pencere silüeti, ayak izleri, tarak sürtmesi). Çocuk çiziminde bile Batı/Slav boynuzlu/dallı klişelerinden kaçınılır: **kardan uzun, kapkara tüylü/gölgeli, elinde demir dişli yün tarağı taşıyan bir kış varlığı**.

---

## Zaman Çizelgesi ve Aile (Kesinleşmiş Kronoloji)

- **1970'ler:** Hüsrev (~20'li yaşlar) ve küçük kardeşi Yusuf (çocuk) Kardere'deki evde büyür; çocukluklarından kalma eski bir kar tarlası fotoğrafları vardır.
- **1984 Kışı:** Hüsrev artık ~32–34 yaşlarında evli bir adamdır; eşi, küçük kızı **Elif** ve ~18–20 yaşlarındaki küçük kardeşi **Yusuf** aynı evde yaşamaktadır. Hüsrev o kış tarakçıya hane halkı için **7 demir yün tarağı** dövdürür (babası, annesi, eşi, kızı Elif, kendisi, kardeşi Yusuf ve bir hane büyüğü — 7 isim saplara kazınır). Kiler kavanozları o kışa kadar iki el yazısıyla (Hüsrev ve eşi) ev halkı için tutulur.
- **14 Ocak 1985 (O Gece):** Ağır zemheri tipisinde Hüsrev ve Yusuf sürüye bakmak için dışarı çıkar. Tipide Karakoncolos karşılarına çıkar. *"Adın ne?"* sorusuna Hüsrev korkudan **kendi adı yerine kardeşi Yusuf'un adını** söyler. Karakoncolos o gece Yusuf'u alır; Yusuf'un **7. tarağı** karda kalır. Hüsrev eve tek başına döndüğünde koridordaki ayna ortasından çatlar. Doktor raporuna göre 14 Ocak 1985'te Hüsrev sağ salim bulunur, ancak Yusuf'tan ne iz ne ceset vardır.
- **16 Ocak 1985 (Tarih Kayması):** Hüsrev olayı iki gün sakladıktan sonra muhtarlığa bildirir; Köy Kayıt Defteri'ne *"16 Ocak 1985 — tipide kayboldu, mezar kazılmadı"* diye düşülür (Doktor Raporu'ndaki 14 Ocak ile 2 günlük **tarih kayması**).
- **1985 Baharı:** Travma ve Hüsrev'in eve kapanması üzerine eşi ve küçük kızı Elif şehre (İstanbul'a) taşınır. Hüsrev o günden sonra **kırk kış** boyunca evde **tek başına** kalır; kiler kavanozları artık tek kişi için yazılır, odun stoğu iki katına çıkarılır.
- **40 Kış Boyunca (1985–2025):** Karakoncolos her zemheri kapıya gelir ve **"doğru adı"** ister. Hüsrev kendi adını vermeye korktuğu ve suçluluğuyla yüzleşemediği için kırk yıl boyunca yalnızca ritüellerle (ocak, tarak saklama, kuymak, saat 03:00'te durdurma) onu eşikte oyalar. 7 demir taraktan **1'i** 1985'te Yusuf'la karda kalmış, **2'si** kırk kış içinde paslanıp kırıldığı için gömülmüş, geriye evde saklanan **4 sağlam tarak** kalmıştır. Hüsrev *"adını ve sırrını açıkta bırakırsan O evde iz sürer"* inancıyla sırrını tek bir yere açıkça yazmaz; yalnızca kendi kanından biri parça parça çözsün diye şifreli bölmelere, kasetlere (gündüzleri ocak harlıyken fısıldayarak) ve bodruma kilitler.
- **~15 Yıl Önce (Deniz'in Çocukluk Ziyareti):** Elif, küçük çocuğu Deniz'i kışın bir kez Kardere'ye getirir. Gece Deniz evde olmayan bir bebek ağlamasıyla uyanınca Elif bir daha kışın köye hiç dönmez; yıllar içinde bunu "çocukluk kâbusu ve babasının yaşlılık takıntısı" olarak bastırır.
- **2025 Ocak (Oyun Zamanı):** Hüsrev ~72–75 yaşında vefat eder. Ölmeden bir hafta önce Gülsüm Nine'ye *"kanımdan biri gelince ver"* diye bir zarf bırakır. Yetişkin torun **Deniz** (~23–26 yaş) cenaze için İstanbul'dan Kardere'ye gelir. Köylüler hava kararmadan inerken Deniz'i köye çağırır; ancak Deniz dedesinin eşyalarını toplayıp ertesi sabah dönmek ve evin ocağını ilk gece söndürmemek için kalmakta ısrar eder. Gece tipi yolu kapatır, ritüeller bozulur ve evde Hüsrev'in kanından biri vardır: **Deniz**.

---

## Karakterler

- **Deniz (Oyuncu):** Cinsiyeti belirsiz bırakılan ad; ~23–26 yaş, İstanbul'da büyümüş. **Seslendirilmez** (oyuncu sesi yoktur); telefon cevapları, düşünceleri ve giriş anlatısı yazılı altyazı ve **Dava Defteri** (`J`) üzerinden aktarılır. İnanışları bilmez; oyuncu bu dünyayı Deniz'le birlikte öğrenir.
- **Dede — Hüsrev:** Cenazesi oyunun başında kalkmış. Kırk yıl boyunca suçluluk ve korku arasında sıkışıp sırrını kimseye anlatmamış, yalnızca ritüellerle Karakoncolos'u kapıda tutmuştur. Bıraktığı defter, kasetler ve kilitli bölmeler ana anlatı aracıdır.
- **Küçük Kardeş — Yusuf:** Hüsrev'in küçük kardeşi; 14 Ocak 1985 gecesi Hüsrev'in yanlış cevabı yüzünden Karakoncolos tarafından alınmıştır. Köyde "tipide dondu" diye bilinir; köyün üstündeki tepede adına ayrılmış **boş, isimsiz bir mezar taşı** durur.
- **Anne — Elif:** Hüsrev'in kızı, İstanbul'da yaşar. Çocukluk ziyaretindeki bebek ağlaması yüzünden kışın köye bir daha gelmemiş, ancak olayı bastırdığı için Gece 1'deki telefonda bile açıkça konuşamayıp *"Ve o evde... neyse"* diye yarım bırakır. Gece 3'ten sonra çığ köy hatlarını kopardığı için bir daha Deniz'e ulaşamaz.
- **Gülsüm Nine, Muhtar ve İmam:** Köyün yaşlıları evin "kendi havası olduğunu" bilir. İmam eve girmez, Gülsüm Nine hava kararmadan zarfı bırakıp iner, Muhtar Gece 3'te sabit hattan arayıp tarakları kilitlemesini ve kapıyı açmamasını tembihler. Deniz'in kalmakta ısrar etmesi ve tipinin aniden bastırması yüzünden onu alamadan inmişlerdir.
- **Karakoncolos:** Yıllar önce bu evde ilk taklit ettiği ses **bebek ağlamasıdır**; Deniz'in kapısında kullandığı ilk insan sesi ise **annesinin sesidir**. Gece 7'de dedenin sesiyle *"Kırk yıldır dışarıdayım"* demesi, taklidin maskesinin düştüğü kasıtlı bir kaymadır (kırk yıl içeride kalan Hüsrev'di, dışarıda olan Yusuf/Karakoncolos'tur).
  - *Görünüş:* İnanıştaki gibi **uzun boylu, kıllı ve uzun tırnaklı**: keçeleşmiş kara kıllarla kaplı, sıska, ön kapıdan ancak eğilerek geçecek boyda bir gövde; yüzü kılsız, dişleri açıkta. Gözleri karanlıkta iki sönük köz gibidir; fener ışığı üstüne gelince hayvan gözü gibi **kızıl** parlar. Kıpırtısı bozuk bir film şeridi gibidir: bir an donar, sonra fazla hızlı devam eder; başı arada seğirir, çenesi bir çenenin açılabileceğinden fazla sarkar.

---

## Oyuncunun Amacı — Dava Defteri

Dava Defteri evin içinde bir yerdir: koridorda, sabit telefonun yanındaki küçük sehpada açık duran deri kaplı defter. Oyuncu onu okumak için oraya yürür; `J` yalnızca defterin nerede olduğunu hatırlatır. Yeni bir iz yazıldığında defterin üstündeki sıcak ışık hafifçe nabız gibi atar.

Oyunun çekirdek gizemi Dava Defteri'nde üç soru etrafında toplanır:
1. **Dedem kırk yıl neden saklandı?** (Gece 1–3)
2. **Yusuf'a ne oldu?** (Gece 3–11)
3. **Bana ne soracak, ne cevap vermeliyim?** (Gece 11–12)

- **Köy Kartları:** Evde saklı toplanabilir **24 kart** (8 Kişi, 8 İnanış, 8 Eşya/İz). 24 kartın tamamlanması veya temel gizem bulmacalarının (kasetler + 4 parçalı fotoğraf) çözülmesi finalde genişletilmiş gizem varyasyonlarını açar.
- **Sahte iz (red herring):** Gece 1–7 arasında oyuncu dışarıdaki varlığı *"Yusuf'un intikamı"* sanabilir; bu yanılgı Gece 11 bodrum belgeleriyle kırılır.
- **Penceredeki mezar kazıcı:** Evin tek buzlanmamış camı oturma odasının güney penceresidir. Oradan, avlu çitinin ötesinde, kazığa asılı bir fenerin ışığında koyu paltolu, kalpaklı bir adam **donmuş toprağı kazmayla** kırar (zemheride toprak kürek tutmaz); arada eğilip çukuru eliyle temizler (Gece 1–11). Kim olduğu ve kimin için kazdığı söylenmez. Uzun bakılırsa (~6 sn) kazmayı bırakıp ona yaslanır; **önce yalnızca başı** eve döner — bir boynun dönebileceğinden fazla — gövdesi ancak sonra gelir. Eve dönük dururken başı hafifçe yana yatar, gözlerinde fenerin ışığı parlar. Oyuncu gözünü çekince yok olur, yalnızca çukur ve fener kalır; birkaç dakika sonra yine kazar. Avluya çıkınca orada kimse yoktur. Bayrak: `seen_grave_digger`.
- **Dedenin televizyonu:** Oturma odasının doğu duvarında, alçak dolabın üstünde, tepesi dantel örtülü eski siyah-beyaz bir tüplü televizyon. Fişi duvardan çekilmiş, yerde durur ("Dedem bunu hiç açmazdı"); 3. bölümde elektrik gidince de akım yoktur. Yine de ara sıra, oyuncu oturma odasındayken (tercihen sırtı dönükken) **kendiliğinden açılır**: tok bir tık, cızırtı, karın içinden gelip giden bir görüntü. Gösterdiği, evin kapısının önüdür: **14 Ocak 1985 gecesi**, sağ alt köşede tarih damgasıyla. Her bölüm o gecenin bir parçasını sırayla oynatır:
  1. *02:12* — Kapının önü boş, pencerede ışık. Sinyal kesilip gelince avlunun ışık sınırında uzun bir karaltı durur; bir sonraki kesintide yoktur.
  2. *02:41* — Kapı açılır; Hüsrev elinde fenerle, Yusuf bir adım arkasında tipiye çıkar. Hüsrev bir kez dönüp eve bakar.
  3. *03:00* — Fener karanlıktan tek başına, koşarak döner. Arkasındaki uzun şey her sinyal kesintisinden sonra biraz daha yakındadır. Hüsrev içeri girer, kapı kapanır, pencere söner; şey artık kapının önündedir.
  4. *(tarih yok) 03:00* — Şey hâlâ kapıdadır. Üç kez vurur; vuruşlar ekrandan değil, **arkadaki gerçek ön kapıdan** gelir. Sonra kameraya döner ve merceğe yürür; görüntü patlayarak kapanır.
  Bir bölümün parçası görüldükten sonra televizyon o bölümde yalnızca kısa kırıntılar gösterir (çoğu kar, arada kapının önü, bazen boş değil). Oyuncu açıkken kapatabilir; bir süre sonra yine açılır. Final sorgusunda (5. bölüm) susar. Bayraklar: `tv_episode_1..4`.
- **Aynadaki göz:** Koridordaki çatlak ayna, Yusuf'un alındığı gece ortasından çatlayan aynadır. Oyuncu ona uzun süre (~5 sn, yakından) bakarsa yansıma donar ve camın içinde **bir göz** açılır: annesinin, Elif'in gözü — O'nun sesini öğrendiği gibi gözünü de öğrenmiştir. Kızarık, damarlı, alt kapağından koyu bir iz süzülen kahverengi göz oyuncuyu izler; fener üstüne gelince göz bebeği küçülür ve göz kısılır. Bir kez yavaşça kırpar ve annenin sesiyle fısıldar: *"Deniz... Deniz... n'olur."* Deniz tanır: *"O göz... nerede görsem tanırım. Annemin gözü."* Oyuncu bakışını çekerse geri döndüğünde göz yoktur; bakmaya devam ederse göz bir anda irileşip cama atılır, cam çatırdar. En az ~80 sn arayla tekrarlanabilir (1–4. bölümler).
- **Kapı/Telefon kararlarının kalıcı etkisi:** Kapıdaki sese `R` ile cevap vermek (`answered_door_n1`, `answered_door_n7`) veya Gece 7 sahte aramayı açmak (`answered_fake_call`) sonraki gecelerde gerilimi artırır ve Karakoncolos'un Deniz'in sesini hatırladığına dair ek tepki tetikler.

---

## Yapı — Giriş Sinematiği ve Geceler

Oyun aynı evde, zemherinin **12 gecelik döngüsünün seçilmiş 5 kırılma gecesinde** geçer (hedef süre: 1–3 saat). Ara geceler (Gece 2, 4–6, 8–10) yalnızca ocak yakılıp hayatta kalınan sakin geçiş geceleridir.

### Giriş Sinematiği (45–55 sn, yalnızca Yeni Oyun, atlanabilir)
Cenaze akşamüstü biter; köylüler Deniz'in kalma ısrarı üzerine hava kararmadan iner ve tipi Kardere yolunu kapatır. Deniz içeri girip ocağı yakar; annesinin İstanbul'dan son uyarısı (`N01_MOTHER_04`) kulağında yankılanır. Mutfak masasında dedenin defteri beklerken kilitli ön kapıya üç yavaş tıklama duyulur. *(Kural veya sandık/ayna şifreleri sinematikte ifşa edilmez; oyuncu bunları Gece 1'de defterden öğrenir.)* Ayrıntı: `Docs/Design/Gizem_ve_Giris.md`.

### Geceler (Bölümler)

Her bölüm başında ekranın üstünde bir **bölüm bandı** belirir ("Bölüm 2 · Taraklar" ve tek satırlık giriş cümlesi); hedef değişince kısa bir "Yeni hedef" bandı çıkar. Bölüm adları: **1 Cenaze Gecesi · 2 Taraklar · 3 Kuymak · 4 Yusuf · 5 Sorgu**. Giriş cümleleri `Strings.txt` içindeki `act.N.line` anahtarlarındadır. Bir bölümün bulmacası o bölüm gelmeden çözülemez: duvar saati 3. bölümden önce kıpırdamaz ("Saatin kolları kıpırdamıyor. Henüz değil.").

1. **Gece 1 — Cenaze sonrası.** Ev tanıtımı: ocak yakma, fener, sabit telefon (anne araması + kapı sesi sonrası doğrulama araması), Mutfak'ta Defter 1 ve çekmecede Kiler Anahtarı. Kiler'de ilk **bebek ağlaması** (`N01_BABY`) ve duvar sürtünmesi. Gece yarısı kapı çalar: **annenin sesi** (ilk insan sesi taklidi). *Öğrenilen kural:* Kapıyı açma, cevap verme.
   - *Gizem katmanı:* Takvim yaprağı (`14 Ocak 1985`) → Koridordaki **Çatlak Ayna (`1401`)** açılır; notta 14 Ocak gecesi aynanın çatladığı ve bodrum kasası ipucu yer alır (Yusuf'un sırrı henüz ifşa edilmez). Odun Defteri ve Gülsüm Nine'nin zarfı ilk soruları başlatır.
2. **Gece 3 — Tarak.** Muhtar sabit hattan arar: yol kapalı, kepçe en erken öbür gün gelir; defteri oku, tarakları kilitle, kapıyı açma. Tavan arasında/damda demir sürtünmesi, bebek ağlaması, ilk kısa pencere görünmesi. Evdeki **4 sağlam demir tarağı** (Kiler, Yatak Odası, Ahır ×2) bulup mutfaktaki sandığa kilitleme. Avlu kuyusunda Hüsrev'in notu ve karda ilk ayak izleri.
   - *Gizem katmanı:* Kiler pervaz çetelesi → **Kiler Demir Kutusu (`0740` — 7 tarak, 40 kış)** açılır; içinden **Yusuf'un Pirinç Tarak Künyesi (`YUSUF — 7`)** çıkar (7 taraktan 1'i karda kaldı, 2'si kırıldı, 4'ü evde). Pilli kasetçalar (Mutfak) ve Kaset 1 bulunur; Annemin Mektubu ve Kiler Kavanozları (Kiler'de) okunur.
3. **Gece 7 — Kuymak.** Gece 3 sonrasında dağ geçidine **çığ düşmüş**, yol bir hafta daha kapanmış ve köyün dış telefon hatları kesilmiştir. Elektrik gider; yalnızca ocak, gaz lambaları ve pilli teyp çalışır. Kilerden mısır unu, tereyağı ve peynirle **kuymak** pişirip eşiğe bırakma. Kapıda **dedenin sesi** (*"Aç kapıyı. Kırk yıldır dışarıdayım"* — kasıtlı taklit kayması). Dış hat kesik olmasına rağmen sabit telefondan **sahte anne araması** gelir. Defter 3'te elektrik kesintisi, kuymak ritüeli ve bebek ağlamasının kökeni açıklanır; yırtık sayfalar (2–4), Doktor Raporu (`14 Ocak 1985`), Kaset 2 ve Fotoğraf Parçası 1 bulunur.
   - *Gizem katmanı:* `1985` yılı kesinleşir → Dede'nin odasındaki (kuzeydoğu) **Şifreli Sandık (`1985`)** (Çocuk Resmi, 1984 Tarakçı Makbuzu, Fotoğraf Parçası 2) ve oturma odasındaki **Duvar Saati (`0300`)** (Vakit notu, Fotoğraf Parçası 4) çözülür.
4. **Gece 11 — Yusuf.** Ahır zeminindeki tahtalar kalkar ve **Bodrum** açılır. Bilinmeyen numaradan nefes ve demir tarak sürtmesi sesi gelir. Bodrumda Yusuf'un eşyaları, **Son Sayfa (`clue_name`)**, **Eski Fotoğraf (`clue_from`)**, **Köy Kayıt Defteri (`clue_to`, 16 Ocak 1985 tarih kaymasıyla)**, 40 Çizik, Boş Mezar Haritası, Kaset 3 ve Fotoğraf Parçası 3 bulunur; tüm gerçek açığa çıkar ve "Yusuf'un intikamı" yanlış izi kırılır. *(Not: Opsiyonel Karabasan kâbus sahnesi mevcut kapsam dışındadır, ileriki sürüm için ayrılmıştır.)*
   - *Gizem katmanı:* **Bodrum Demir Kasası (`4085` — 40 kış + 1985)** açılır; içinden **Hüsrev'in Mühürlü Vasiyeti** ve Yusuf'un boş mezar taşının yazıtı çıkar.
5. **Gece 12 — Sorgu (Final).** Zemheri'nin on ikinci gecesinde borç vakti dolar; ocak ateşi zayıflar ve ön kapının sürgüsü kendiliğinden açılır. Karakoncolos eşikte **üç soruyu** sorar; cevaplar toplanan kanıt bayraklarına göre açılır.

---

## Final Sorgusu ve İpucu–Son Bağlantıları

| Soru | Doğru Cevap(lar) | Açan Kanıt Yolu (İpucu Bayrağı) |
|---|---|---|
| **1. "Adın ne?"** | **"Hüsrev."** *(veya mühürlü vasiyet varyantı: "Hüsrev — 14 Ocak 1985'in mühürlü vasiyetiyle geldim.")* | `clue_name`: Bodrum Son Sayfa **VEYA** `1985` Sandığı + 3 Kaset (Kaset 3 borcun Hüsrev'in adında olduğunu söyler) **VEYA** Bodrum Mühürlü Vasiyeti (`read_last_will`) |
| **2. "Nereden geliyorsun?"** | **"O gecenin karından."** *(veya künye/ayna varyantı: "Aynanın çatladığı, yedinci tarağın karda kaldığı geceden.")* | `clue_from`: Bodrum Eski Fotoğraf **VEYA** 4 Parçalı Fotoğraf (`photo_complete` — 4. parça arkasında yarım cümle) / `read_yusuf_tag` (künye notu ayna çatlağına ve 7. tarağa bağlanır) |
| **3. "Nereye gidiyorsun?"** | **"Yusuf'u eve getirmeye."** *(veya vasiyet varyantı: "Köyün üstündeki tepeye, boş taşa Yusuf'un adını kazımaya.")* | `clue_to`: Bodrum Köy Kayıt Defteri ("kardeşim eve dönmeden, adı taşına kazınmadan...") **VEYA** `03:00` Duvar Saati + Kuyu Notu (kuyu notu Yusuf'u eve getirme yeminini içerir) / `read_last_will` |

- **Özel yaratık tepkileri:** Oyuncu hem Mühürlü Vasiyeti hem Yusuf'un Pirinç Künyesini okumuşsa (`read_last_will && read_yusuf_tag`) Karakoncolos `N12_KARAKONCOLOS_WILL_ACK` ile başlar; yoksa gizem ustalığı varsa (`tapes_played && photo_complete` veya `24 kart`) `N12_KARAKONCOLOS_MYSTERY_ACK` tetiklenir.

---

## Sonlar (Tam Liste)

| Son | Koşul | Özet |
|---|---|---|
| **İyi Son — "Hüsrev — Mühürlü Vasiyet"** *(En kapsamlı iyi son)* | 3 doğru cevap + `read_last_will && read_yusuf_tag` (Bodrum kasası + Kiler künyesi) | 14 Ocak 1985 borcu mühürlü vasiyetle ve 7. pirinç künyeyle tamamen kapanır; çatlak aynaya sabah ışığı vurur, tepedeki boş taşa Yusuf'un adı kazınır. |
| **İyi Son — "Hüsrev — Kapanan Borç"** *(Gizem ustalığı varyantı)* | 3 doğru cevap + kasetler & 4 parçalı fotoğraf veya 24 Köy Kartı (vasiyet+künye ikilisi olmadan) | Kasetler, birleşen fotoğraf ve duran saat arkandayken 1985 borcu kapanır; sabaha tepedeki kar erir, Yusuf'un taşı adını alır. |
| **İyi Son — "Hüsrev"** *(Standart iyi son)* | 3 doğru cevap | Ölünün adını vererek borcu kapatırsın; sabaha çatıdan kar erir, tepedeki boş taş bir ad bekler. |
| **Kötü Son — "Tarak"** | 1. soru doğru ("Hüsrev"), 2. veya 3. soruda yanlış cevap | Ad doğru ama gerisi eksik; demir yün tarağı bir kez vurur, ocak söner. |
| **Kötü Son — "Deniz"** | 1. soruda kendi adını ("Deniz") vermek | Anında son: Deniz kaybolur; ertesi kış biri karın içinde bir kapıda durup senin sesinle çağırır. |
| **Gizli Döngü Sonu — "Yusuf"** *(+ Gizem/vasiyetle "Yusuf — Karın İçine")* | 1. soruda "Yusuf" adını tekrar vermek | Anında son: Kardeşin adını bir kez daha verirsin; kırk yıllık döngü başa sarar (tüm sırrı bilerek verdiysen *"Bir kardeş eve döner; bir başkası tipiye yürür"* varyantı açılır). |
| **Kötü Son — "Kapı"** | Herhangi bir gece ön kapıyı tanıdık sese açmak | Kapı dışarıdan içeri savrulur, tipi içeri dolar; Karakoncolos eşikte bir nefes fazla durur, sonra üstüne atılır. Deniz yere yığılır, O üstüne eğilir, ekran kararır. Kart: Sevdiğin bir sese kapıyı açtın; kış kendi kendine içeri girdi. |
| **Kötü Son — "Donma"** | Evde ocak sönüp donmak veya avluda canın tükenmesi | Anında son: Ocak söndü / soğuk seni sabahtan önce aldı. |

---

## Ton ve Korku İlkeleri

- Kovalamaca yok (ya da çok az). Gerilim: ses, bekleme, karar, karanlık ve soğuk.
- Jump scare sayısı az ve hak edilmiş olmalı; her gece en fazla 1–2 (`NightData.MaxJumpScares`).
- Soğuk bir mekanik olarak hissedilir: ocaktan uzak kalınca ekran buğulanır, nefes buharı, titreyen el feneri; avluda hızlı can kaybı.
- Ses tasarımı birinci öncelik: rüzgâr, kar sürtünmesi, ahşap gıcırtısı, uzaktan çan, kapıda tırnak, demir tarak sesi.

---

## Değişiklik Özeti (v0.1–v0.5 → v1.0)

- **Tek kaynak birleştirmesi:** Dağınık v0.2/v0.3/v0.4/v0.5 ekleri ana bölümlere entegre edildi; tüm 8 son/varyant tek tabloda toplandı.
- **Zaman çizelgesi ve aile düzeltmesi:** 1985'te Hüsrev ~32–34 yaşlarında evli (eşi ve küçük kızı Elif o bahar şehre taşınır; Yusuf ~18–20 yaşlarında küçük kardeş) olarak sabitlendi; Deniz'in çocukluk ziyaretiyle Giriş Sinematiği arasındaki çelişki giderildi.
- **Tarak sayısı ve tarih kayması:** 7 tarak 1984 kışında dövüldü (1'i 14 Ocak 1985'te Yusuf'la karda kaldı, 2'si kırk kışta kırıldı, 4'ü Gece 3'te toplanır). Doktor Raporu (`14 Ocak 1985`) ile Köy Kayıt Defteri (`16 Ocak 1985`) arasına 2 günlük gerçek tarih kayması eklendi.
- **Karakter motivasyonu ve gece akışı:** Köylülerin Deniz'i çağırması ama Deniz'in kalmakta ısrarı, Gece 3 sonrası çığla yol/hat kesilmesi, Hüsrev'in *"açıkta bırakırsan O duyar"* tabusu ve gizem kilitlerinin gecelere kademeli yayılımı netleştirildi.
- **Folklor ve mekân uyumu:** Kardere Doğu Anadolu–Doğu Karadeniz geçiş kuşağına konumlandırıldı; "başında dallar" yerine Anadolu Karakoncolos betimlemesi, "üst kat" yerine "tavan arası/dam", Gece 7 dede repliğindeki kasıtlı taklit kayması, pilli teyp/bakır hat ve `read_last_will && read_yusuf_tag` final kuralı sabitlendi.
