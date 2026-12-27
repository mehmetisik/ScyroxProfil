# Scyrox Profil – geliştirme kılavuzu

Bu dosya, programı ileride geliştirecek yapay zekâ (veya kişi) içindir. Değişiklikten önce tamamını okuyun.
Kılavuz ve kaynak kodun tamamı exe'nin içinde de gömülüdür: Hakkında → "Kılavuz ve kaynak kodu kaydet…".

## Program ne yapar
Scyrox oyuncu mouse'u için Windows tepsi uygulaması:
1. Listedeki oyun öne gelince mouse'un dahili profilini (1-4) değiştirir, çıkınca geri döner.
2. Masaüstüne gelince seçilen profile geçer. Masaüstü oyun sayılmaz: profil, başka bir oyuna girilene kadar kalır (`Engine.Desktop`).
3. DPI, sensör, tuş görevi, gecikme ve uyku ayarlarını yapar (makrolar hariç).

Mouse'ta 4 profil vardır. Kullanıcı 4 profille devam etmeye karar verdi; "bilgisayarda saklanan sınırsız profil" önerildi, istenmedi.

## Kullanıcı ve beklentileri
- Programcı değil, Türkçe konuşur. Arayüz ve anlatım sade Türkçe olmalı; yabancı terimin yanında açıklaması bulunmalı.
- Bilgisayarı zayıf: sürekli tarama/zamanlayıcı eklemeyin, boşta işlemci kullanımı 0 kalmalı.
- Biten exe masaüstüne sürüm numarasıyla kopyalanır (`ScyroxProfil-X.Y.exe`).

## Derleme ve test
- C# **5** / .NET Framework 4.8; Windows'taki hazır `csc.exe` kullanılır, kurulum gerekmez. `?.`, `$""`, `nameof`, `out var` gibi yeni C# yazımları derlenmez.
- `DERLE.bat` derler, sahte mouse ile bütün testleri çalıştırır; hata varsa durur. Çıktı: `Program\ScyroxProfil-X.Y.exe`.
- `DERLE.bat C:\klasor\ekran.png` verilirse pencere görüntüleri de oraya kaydedilir (adın sonuna `2.png`, `3.png`, `4.png`, `5.png`, `6.png` eklenir). Görünüm değiştiyse bakın.
- Kaynak dosyaları UTF-8'dir (Türkçe harfler bozulmasın).
- Her sürüm ayrı dosya adıyla çıkar, çünkü kullanıcının açık programı dosyayı kilitler. Kullanıcının çalışan programını kapatmayın; kapatmasını isteyin. Aynı anda tek kopya çalışır.

### Yeni sürüm çıkarırken
1. Sürümü üç yerde değiştirin: `DERLE.bat`, `App.cs` (AssemblyVersion), `Hakkinda.cs` (Surum, Tarih).
2. `Hakkinda.cs` → `GecmisPage` başına yenilikleri, gerekiyorsa `KullanimPage`'e anlatımı ekleyin.
3. Yeni ayar eklediyseniz `Help.cs`'ye açıklama, `Test.cs`'ye test ekleyin.
4. Bu dosyayı güncelleyin, `DERLE.bat`'ı çalıştırın, exe'yi masaüstüne kopyalayın.

## Dosyalar
- `src/Mouse.cs` – HID iletişimi, protokol, arka plan iş parçacığı (`MouseWorker`). Mouse ile yalnızca bu iş parçacığı konuşur.
- `src/MouseConfig.cs` – ayarların hafıza haritası, tuş görevleri (`KeyAction`), tuş kodları (`HidKeys`), yedek (`Backup`)
- `src/Games.cs` – program ayarları (`Settings`), karar mantığı (`Engine`), öne gelen pencere bildirimi
- `src/App.cs` – ana pencere, tepsi simgesi, profil isimleri
- `src/SettingsPanel.cs` – "Mouse ayarları" sekmesi
- `src/Help.cs` – soru işaretleri ve açıklama metinleri
- `src/Osd.cs` – profil değişince sağ üstte çıkan kutu (tarz: Ses Merkezi)
- `src/simge.ico` – program simgesi; 128'e kadar kareler BMP olmalı (.NET `Icon` PNG kareleri bozuk çizer). Tepside simge yerine etkin profilin numarası çizilir.
- `src/Hakkinda.cs` – Hakkında penceresi, gömülü kaynak kodunu dışarı verme
- `test/Test.cs` – sahte mouse (`FakeMouse`) ile testler

Kullanıcı verisi: `%APPDATA%\ScyroxProfil\ayarlar.txt` (`varsayilan`, `masaustu`, `bildirim`, `koru`, `oyun=profil|exe`, `isim=profil|ad`; profil 0-3) ve `yedek\`.
Otomatik başlatma: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\ScyroxProfil`, `/gizli` ile başlar.

## Protokol (www.scyrox.net JS kodundan, 2026-12-20)
- VID `0x3554`; PID kablosuz `F5F4 F5F7 F517`, kablolu `F5F6 F515`. Güncel liste: https://www.scyrox.net/cfg.json (sensör ayrıntısı: sensor.json)
- Rapor no 8, toplam 17 bayt: `[8, komut, 0, adresÜst, adresAlt, uzunluk, veri(10), sağlama]`; tüm baytların toplamı (mod 256) 85 olmalı.
- Cevap aynı komut ve adresle döner; `[2]==1` ise cihaz reddetti; veri `[6]`'dan başlar. Araya başka bildirimler girebilir, atlanır.

Komutlar:
- 1: el sıkışma; cevapta `[10]` CID, `[11]` MID, `[12]` bağlantı tipi (2 ve 3 = kablolu)
- 3: çevrimiçi mi (1 = açık)
- 4: pil; `[6]` yüzde, `[7]` şarj oluyor mu
- 7 / 8: etkin profilin hafızasına yaz / oku, tek seferde en çok 10 bayt
- 14 / 15: etkin profili oku / ayarla (0-3)
- 9 ve firmware komutları: **kullanmayın** (fabrika ayarı / yazılım güncelleme)

### Hafıza haritası (her profil için ayrı)
Tek değerler `[değer, 85-değer]` çiftidir; DPI, renk ve tuş 4 baytlıktır, son bayt `85 - diğerlerinin toplamı`. `FF FF` = model desteklemiyor.

- 0: polling rate (8=125, 4=250, 2=500, 1=1000, 16=2000, 32=4000, 64=8000 Hz)
- 2 / 4: kademe sayısı / etkin kademe (0'dan başlar)
- 8: 20K tarama (yarış modu ister)
- 10: LOD (3=0.7, 1=1, 2=2 mm)
- 12 + 4n: DPI (`DPI/50 - 1`, X ve Y aynı, üst bitler 3. baytta)
- 44 + 4n: kademe rengi R G B
- 96 + 4n: tuş görevi (tür, p1, p2; sıra: sol, sağ, teker, geri, ileri, DPI)
- 169 / 171 / 173: tuş gecikmesi (ms) / Motion Sync / uyku (x10 sn)
- 175 / 177: Angle Snapping / Ripple Control
- 181 / 183 / 185: yarış modu / süresi (uyku ile aynı yazılır) / sensör modu
- 256 + 32n: tuşun kısayol içeriği
- 768 + 384n: tuşun makrosu (program yalnızca yedekler)

Tuş türleri: 0 kapalı, 1 mouse tuşu, 2 DPI, 3 yatay kaydırma, 4 ateş (p1 aralık, p2 sayı), 5 kısayol/medya, 6 makro, 7 polling rate, 11 dikey kaydırma.

## Yazma kuralları (bozmayın)
- Yalnızca değişen kayıtlar yazılır, hepsi geri okunup doğrulanır; etkin profil değiştiyse yazılmaz; en az bir tuş sol tık kalır.
- Yedek yoksa ilk yazmadan önce 4 profilin tam yedeği alınır.
- Ayarlar yalnızca 3950 sensörlü modellerde açık (CID 62, MID 1,2,10-13). 3955 sensörün DPI kaydı farklıdır (adres 6912, 6 bayt), eklenmedi.
- Gerçek mouse'ta deneme yapacaksanız önce `Backup.Take`, sonunda `Restore` ve bayt bayt karşılaştırma yapın.

## Denenenler
- Kullanıcının mouse'u: Scyrox V8 (CID 62, MID 1, yazılım v2.22). Kabloyla 15 farklı değişikliğin yazılıp geri yüklenmesi denendi (2026-12-20). Kablosuz alıcıyla geliştirici tarafında denenmedi.
- Yeni bir model tanınmazsa cfg.json'daki PID'i `Mouse.cs` içindeki `Pids` listesine ekleyin.

## Bilinen tuzaklar
- Windows Forms balonu yalnızca bulunduğu pencere etkinken açar.
- Kilitli (Enabled=false) bir kutunun içindeki soru işareti çalışmaz; bu yüzden ayar kutuları tek tek kilitlenir (`SettingsPanel.SetBody`).
- `DrawToBitmap` RichTextBox içeriğini boş çizer; testlerde `PrintWindow` kullanılır.
- Son pencere küçülünce Windows odağı görev çubuğuna verebilir; `ForegroundWatcher.NoOpenWindow` bu durumu masaüstü sayar.
- Sağ üstteki kutu, özel tam ekran (exclusive fullscreen) oyunların üstünde görünmez; kenarlıksız pencerede görünür.
- Tepsi yazısı en fazla 63 karakterdir, uzunsa hata verir.
- Kısayollar fiziksel tuş koduyla kaydedilir (Türkçe klavyede harfler kaymasın).
