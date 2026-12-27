// "Hakkında" penceresi. Program her geliştirildiğinde burası da güncellenir: Surum, Tarih ve GecmisPage().
// (App.cs içindeki AssemblyVersion ve DERLE.bat içindeki dosya adı da aynı sürüme getirilir.)
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace ScyroxProfil
{
    public class AboutForm : Form
    {
        const string Program = "Scyrox Profil";
        public const string Surum = "2.3";
        const string Tarih = "20.12.2026";
        const string Gelistiren = "Mehmet Işık";
        const string Kodlayan = "Claude (Anthropic'in yapay zekâ asistanı)";

        static AboutForm current;
        public static AboutForm Current { get { return current; } }

        readonly Font normal = new Font("Segoe UI", 9.5f), bold = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            heading = new Font("Segoe UI", 11f, FontStyle.Bold), title = new Font("Segoe UI", 15f, FontStyle.Bold);
        readonly Bitmap picture = LoadPicture();
        static Bitmap LoadPicture() { using (Icon i = MainForm.LoadIcon(128)) return i.ToBitmap(); }

        // Zaten açıksa öne getirir. Ana pencereyi kilitlemez; ana pencere gizlenince kapanır.
        public static void Open(Form owner)
        {
            if (current != null) { current.Activate(); return; }
            current = new AboutForm(owner);
            current.Show(owner);
        }

        AboutForm(Form owner)
        {
            SuspendLayout();
            Text = "Hakkında — " + Program;
            Font = new Font("Segoe UI", 9f);
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(620, 560);
            MinimumSize = new Size(480, 400);
            MinimizeBox = false;
            ShowInTaskbar = false;
            ShowIcon = false;

            PictureBox pic = new PictureBox { Image = picture, SizeMode = PictureBoxSizeMode.Zoom };
            pic.SetBounds(14, 12, 64, 64);
            Controls.Add(pic);
            AddLabel(Program, title, SystemColors.ControlText, 90, 8, 510, 30);
            AddLabel("Sürüm " + Surum + " · " + Tarih, normal, SystemColors.GrayText, 92, 38, 510, 20);
            AddLabel(Gelistiren + " için Claude ile birlikte geliştirildi", normal, SystemColors.ControlText, 92, 58, 510, 20);

            TabControl tabs = new TabControl();
            tabs.SetBounds(12, 88, 596, 426);
            tabs.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(tabs);
            ProgramPage(AddPage(tabs, "Ne işe yarar?"));
            KullanimPage(AddPage(tabs, "Nasıl kullanılır?"));
            NasilPage(AddPage(tabs, "Nasıl yapıldı"));
            EmekPage(AddPage(tabs, "Emeği geçenler"));
            GecmisPage(AddPage(tabs, "Sürüm geçmişi"));
            GelistirmePage(AddPage(tabs, "Geliştirme"));
            foreach (TabPage p in tabs.TabPages) ((RichTextBox)p.Controls[0]).Select(0, 0);

            Button source = new Button { Text = "Kılavuz ve kaynak kodu kaydet…" };
            source.SetBounds(12, 522, 240, 28);
            source.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            source.Click += delegate { SaveSource(); };
            Controls.Add(source);

            Button close = new Button { Text = "Kapat" };
            close.SetBounds(508, 522, 100, 28);
            close.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            close.Click += delegate { Close(); };
            Controls.Add(close);
            CancelButton = close; // Esc ile de kapanır
            ActiveControl = close;

            EventHandler ownerHidden = delegate { if (!owner.Visible) Close(); };
            owner.VisibleChanged += ownerHidden;
            FormClosed += delegate { owner.VisibleChanged -= ownerHidden; current = null; };
            ResumeLayout(false);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing) return;
            picture.Dispose(); normal.Dispose(); bold.Dispose(); heading.Dispose(); title.Dispose();
        }

        void SaveSource()
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog { Description = "Kılavuz ve kaynak kodu nereye kaydedilsin?" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string dir = ExportSource(d.SelectedPath);
                    Process.Start("explorer.exe", "\"" + dir + "\"");
                }
                catch (Exception e)
                {
                    if (!(e is IOException || e is UnauthorizedAccessException)) throw;
                    MessageBox.Show(this, "Kaydedilemedi:\n" + e.Message, Program, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        /// DERLE.bat kaynak dosyalarini exe'ye gomer; burada ayni klasor duzeniyle disari yazilir
        public static string ExportSource(string parent)
        {
            string dir = Path.Combine(parent, "ScyroxProfil-" + Surum + "-kaynak");
            if (Directory.Exists(dir)) throw new IOException("Bu klasör zaten var: " + dir);
            Assembly a = typeof(AboutForm).Assembly;
            foreach (string name in a.GetManifestResourceNames())
            {
                string file = Path.Combine(dir, name.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using (Stream s = a.GetManifestResourceStream(name))
                using (FileStream f = File.Create(file)) s.CopyTo(f);
            }
            return dir;
        }

        public static string Guide()
        {
            using (StreamReader r = new StreamReader(typeof(AboutForm).Assembly.GetManifestResourceStream("AGENTS.md"), Encoding.UTF8)) return r.ReadToEnd();
        }

        void GelistirmePage(RichTextBox r)
        {
            Head(r, "Programı ileride geliştirmek");
            Para(r, "Programın kaynak kodu ve geliştirme kılavuzu bu exe'nin içindedir. Başka bir yapay zekâyla devam etmek için:");
            Steps(r,
                "Aşağıdaki \"Kılavuz ve kaynak kodu kaydet…\" düğmesine basın, bir klasör seçin.",
                "Çıkan klasörü yapay zekâya açın ya da içindeki dosyaları ona verin.",
                "Şöyle yazın: \"Önce AGENTS.md dosyasını oku. Sonra şunu yapmanı istiyorum: …\"");
            Para(r, "Derlemek için ek program gerekmez; klasördeki DERLE.bat yeni exe'yi Program klasörüne çıkarır.");
            Head(r, "Kılavuzun tamamı");
            Para(r, Guide().Replace("\r\n", "\n"));
        }

        void ProgramPage(RichTextBox r)
        {
            Para(r, "Scyrox Profil, oyuna girdiğinizde mouse'unuzun profilini kendiliğinden değiştirir ve mouse ayarlarını " +
                    "tarayıcı açmadan yapmanızı sağlar.");
            Head(r, "Otomatik profil");
            Items(r,
                "Her oyuna bir mouse profili seçersiniz; oyun öne gelince o profil açılır.",
                "Oyundan çıkınca önceki profile ya da seçtiğiniz profile döner.",
                "Masaüstüne gelince de seçtiğiniz profile geçebilir.",
                "Profil değişince sağ üstte kısa süre adı görünür.",
                "Mouse uykudaysa bekler, uyanınca profili uygular.");
            Head(r, "Mouse ayarları");
            Items(r,
                "DPI kademeleri ve renkleri, polling rate, LOD, Motion Sync, Ripple Control ve diğer sensör ayarları.",
                "Altı tuşun görevi: tıklama, DPI, medya, kısayol, ateş tuşu.",
                "Tuş gecikmesi ve uyku süresi.",
                "Her ayarın yanındaki soru işareti ne işe yaradığını anlatır.");
            Head(r, "Güvenlik");
            Items(r,
                "İlk yazmadan önce dört profilin yedeği alınır; istediğinizde geri yüklenir.",
                "Yalnızca değiştirdiğiniz ayar yazılır ve geri okunarak doğrulanır.",
                "Oyunların dosyalarına ya da belleğine dokunulmaz; yalnızca öndeki programın adına bakılır.",
                "İnternete hiçbir şey gönderilmez.");
        }

        void KullanimPage(RichTextBox r)
        {
            Head(r, "Önce bilmeniz gerekenler");
            Items(r,
                "Pencereyi küçültünce ya da çarpıdan kapatınca program saatin yanında çalışmaya devam eder.",
                "Simgedeki sayı etkin profildir. Simgeye tıklayınca pencere açılır, sağ tıklayınca menü çıkar.",
                "Simge görünmüyorsa saatin yanındaki ^ okuna basın.",
                "Tamamen kapatmak için: simgeye sağ tık → Çıkış.");
            Head(r, "Oyun eklemek");
            Steps(r,
                "Oyunu açın.",
                "Oyunlar sekmesinde \"Açık programlardan ekle\"ye basıp oyunu seçin.",
                "Yanındaki listeden mouse profilini seçin.");
            Head(r, "Masaüstü profili");
            Para(r, "Oyunlar sekmesinde \"Masaüstüne gelince\" listesinden profili seçin. Pencereleri küçültüp masaüstüne gelince o profil açılır.");
            Head(r, "Profillere isim vermek");
            Para(r, "Sağ üstteki \"Profillere isim ver\"e ya da bir profil düğmesine sağ tıklayın. İsim yalnızca bu programda görünür, mouse'a yazılmaz.");
            Head(r, "Mouse ayarını değiştirmek");
            Steps(r,
                "Yukarıdaki düğmelerden düzenleyeceğiniz profile geçin.",
                "Mouse ayarları sekmesinde değişiklikleri yapın. Anlamadığınız ayarın yanındaki soru işaretinin üzerine gelin.",
                "\"Mouse'a yaz\"a basın. Basmadan hiçbir şey değişmez; \"Vazgeç\" değişiklikleri geri alır.");
            Head(r, "Yedek");
            Steps(r,
                "\"Yedek al\" dört profilin bütün ayarlarını kaydeder.",
                "\"Yedeği geri yükle…\" ile istediğiniz yedeğe dönersiniz.");
            Head(r, "Çalışmıyorsa");
            Items(r,
                "\"Mouse bulunamadı\" yazıyorsa alıcıyı ya da kabloyu çıkarıp takın.",
                "\"Uykuda\" yazıyorsa mouse'u hareket ettirip Yenile'ye basın.",
                "Oyunda profil değişmiyorsa listedeki adın oyunun exe adıyla aynı olduğuna ve otomatik geçişin duraklatılmadığına bakın.");
        }

        void NasilPage(RichTextBox r)
        {
            Head(r, "Kullanılan teknolojiler");
            Pair(r, "C# ve .NET Framework 4", "programlama dili ve altyapı; Windows'ta hazır gelir, ek kurulum gerekmez");
            Pair(r, "Windows Forms", "pencere, sekmeler, tepsi simgesi");
            Pair(r, "Windows HID", "mouse ile doğrudan haberleşme");
            Head(r, "Kullanılan yöntemler");
            Pair(r, "Mouse komutları", "scyrox.net sitesinin mouse'a gönderdiği komutlar incelenip aynıları kullanıldı");
            Pair(r, "Oyun algılama", "Windows öne gelen pencere değişince haber verir; program sürekli tarama yapmaz, işlemciyi yormaz");
            Head(r, "Bilinmesi gerekenler");
            Items(r,
                "Bu, Scyrox'un resmî programı değildir.",
                "Makrolar ve mouse yazılımı (firmware) güncellemesi siteden yapılır.",
                "Ayar sekmesi 3950 sensörlü Scyrox modellerinde açılır.");
        }

        void EmekPage(RichTextBox r)
        {
            Head(r, "Emeği geçenler");
            Pair(r, "Fikir, istekler, tasarım kararları ve testler", Gelistiren);
            Pair(r, "Programlama", Kodlayan);
            Head(r, "Nasıl geliştirildi?");
            Para(r, "Program, " + Gelistiren + " ile Claude arasındaki sohbette adım adım geliştirildi. " + Gelistiren +
                    " neye ihtiyacı olduğunu anlattı ve programı kendi mouse'uyla denedi; Claude kodu yazdı ve düzeltti.");
        }

        // En yeni en üstte
        void GecmisPage(RichTextBox r)
        {
            Head(r, "Sürüm 2.3 — 20.12.2026");
            Items(r,
                "Yeni: Profil değişince sağ üstte adını gösteren kutu.",
                "Yeni: Masaüstüne gelince seçilen profile geçme.",
                "Yeni: Program simgesi.");
            Head(r, "Sürüm 2.2 — 20.12.2026");
            Items(r,
                "Yeni: Profillere isim verme.",
                "Yeni: Geliştirme kılavuzu ve kaynak kodu programın içinde (Geliştirme sekmesi).");
            Head(r, "Sürüm 2.1 — 20.12.2026");
            Items(r,
                "Yeni: Ayarların yanında ne işe yaradıklarını anlatan soru işaretleri.",
                "Yeni: Hakkında penceresi.",
                "Pencere küçültülünce program saatin yanına iner.");
            Head(r, "Sürüm 2.0 — 20.12.2026");
            Items(r,
                "Yeni: Mouse ayarları sekmesi (DPI, sensör, tuş görevleri, gecikme, uyku).",
                "Yeni: Dört profili yedekleme ve geri yükleme.");
            Head(r, "Sürüm 1.0 — 20.12.2026");
            Items(r, "Oyuna göre otomatik profil değiştirme.");
        }

        void AddLabel(string text, Font f, Color c, int x, int y, int w, int h)
        {
            Label l = new Label { Text = text, Font = f, ForeColor = c };
            l.SetBounds(x, y, w, h);
            Controls.Add(l);
        }

        static RichTextBox AddPage(TabControl tabs, string name)
        {
            TabPage p = new TabPage(name) { Padding = new Padding(8), BackColor = SystemColors.Window };
            RichTextBox r = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BackColor = SystemColors.Window, BorderStyle = BorderStyle.None, DetectUrls = false, LanguageOption = RichTextBoxLanguageOptions.UIFonts };
            p.Controls.Add(r);
            tabs.TabPages.Add(p);
            return r;
        }

        static void Add(RichTextBox r, string text, Font f) { r.Select(r.TextLength, 0); r.SelectionFont = f; r.SelectedText = text; }
        void Head(RichTextBox r, string text) { Add(r, (r.TextLength > 0 ? "\n" : "") + text + "\n", heading); }
        void Para(RichTextBox r, string text) { Add(r, text + "\n", normal); }
        void Items(RichTextBox r, params string[] items) { foreach (string s in items) Add(r, "•  " + s + "\n", normal); }
        void Steps(RichTextBox r, params string[] items) { for (int i = 0; i < items.Length; i++) Add(r, (i + 1) + ".  " + items[i] + "\n", normal); }
        void Pair(RichTextBox r, string key, string value) { Add(r, key + ": ", bold); Add(r, value + "\n", normal); }
    }
}
