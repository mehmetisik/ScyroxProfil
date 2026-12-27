using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ScyroxProfil
{
    /// "Mouse ayarlari" sekmesi: degisiklikler ekranda birikir, "Mouse'a yaz" ile yazilir.
    public class SettingsPanel : UserControl
    {
        class Option
        {
            public int Value; public string Text;
            public Option(int v, string t) { Value = v; Text = t; }
            public override string ToString() { return Text; }
        }

        static readonly string[] KeyNames = { "Sol tuş", "Sağ tuş", "Tekerlek", "Yan tuş (geri)", "Yan tuş (ileri)", "DPI tuşu" };
        readonly MouseWorker mouse;
        readonly string backupDir;
        readonly Func<int, string> label;
        readonly Label info = new Label();
        readonly TableLayoutPanel body = new TableLayoutPanel();
        readonly ComboBox stages = Combo(90), rate = Combo(130), lod = Combo(130), mode = Combo(130), sleep = Combo(130);
        readonly RadioButton[] active = new RadioButton[MouseConfig.MaxStages];
        readonly NumericUpDown[] dpi = new NumericUpDown[MouseConfig.MaxStages];
        readonly Button[] color = new Button[MouseConfig.MaxStages];
        readonly NumericUpDown debounce = new NumericUpDown { Maximum = 30, Width = 130 };
        readonly CheckBox motion = Check("Motion Sync"), ripple = Check("Ripple Control"), angle = Check("Angle Snapping (düz çizgi)"),
            competitive = Check("Yarış modu (en yüksek performans)"), scan20k = Check("20K tarama (yarış modu ister)");
        readonly ComboBox[] keys = new ComboBox[MouseConfig.KeyCount];
        readonly Button write = Btn("Mouse'a yaz"), undo = Btn("Vazgeç"), reload = Btn("Yenile"), backup = Btn("Yedek al"), restore = Btn("Yedeği geri yükle…");

        MouseConfig original, edited;
        int liveProfile = -1;
        bool filling, busy, online, bodyOn;
        readonly Dictionary<Control, bool> inputs = new Dictionary<Control, bool>(); // deger: bu ayar kullanilabilir mi
        readonly ToolTip tip = new ToolTip { ShowAlways = true, AutoPopDelay = 32000, InitialDelay = 300, ReshowDelay = 100 };

        public SettingsPanel(MouseWorker worker, string backups, Func<int, string> profileLabel)
        {
            mouse = worker; backupDir = backups; label = profileLabel;
            BuildUi();
            UpdateState(null);
        }

        static ComboBox Combo(int w) { return new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = w }; }
        static CheckBox Check(string t) { return new CheckBox { Text = t, AutoSize = true }; }
        static Button Btn(string t) { return new Button { Text = t, AutoSize = true, Padding = new Padding(4, 2, 4, 2) }; }

        static TableLayoutPanel Grid(int cols) { return new TableLayoutPanel { AutoSize = true, ColumnCount = cols, Dock = DockStyle.Fill }; }
        static Control Group(string title, Control content)
        {
            GroupBox g = new GroupBox { Text = title, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(8, 4, 8, 6), Margin = new Padding(4) };
            g.Controls.Add(content);
            return g;
        }
        static void Row(TableLayoutPanel t, string label, Control c, HelpMark help)
        {
            t.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
            t.Controls.Add(c);
            t.Controls.Add(help);
        }

        HelpMark Mark(string text) { return new HelpMark(tip, () => text); }
        Control Head(string text, string help) { return Help.Beside(new Label { Text = text, AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 4, 2, 3) }, Mark(help)); }

        // Kutular tek tek kilitlenir; tum panel kilitlenirse soru isaretleri de calismaz
        void Allow(Control c, bool usable) { inputs[c] = usable; c.Enabled = usable && bodyOn; }
        void SetBody(bool on)
        {
            bodyOn = on;
            foreach (KeyValuePair<Control, bool> i in inputs) i.Key.Enabled = i.Value && on;
        }

        void BuildUi()
        {
            AutoScroll = true;
            info.AutoSize = true; info.Dock = DockStyle.Top; info.Padding = new Padding(4, 6, 4, 6);
            info.MaximumSize = new Size(700, 0);

            TableLayoutPanel d = Grid(3);
            d.Controls.Add(new Label { Text = "Kademe sayısı", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
            d.Controls.Add(stages); d.Controls.Add(Mark(Help.Stages));
            d.Controls.Add(Head("Etkin", Help.Active)); d.Controls.Add(Head("DPI", Help.Dpi)); d.Controls.Add(Head("Renk", Help.Color));
            for (int i = 1; i <= MouseConfig.MaxStages; i++) stages.Items.Add(new Option(i, i.ToString()));
            for (int i = 0; i < MouseConfig.MaxStages; i++)
            {
                int n = i;
                active[i] = new RadioButton { Text = "Kademe " + (i + 1), AutoSize = true };
                dpi[i] = new NumericUpDown { Minimum = 50, Maximum = MouseConfig.MaxDpi, Increment = 50, Width = 90 };
                color[i] = new Button { Width = 46, Height = 25, FlatStyle = FlatStyle.Flat };
                d.Controls.Add(active[i]); d.Controls.Add(dpi[i]); d.Controls.Add(color[i]);
                active[i].CheckedChanged += delegate { if (active[n].Checked) Edit(c => c.Set(MouseConfig.CurrentDpi, n)); };
                dpi[i].ValueChanged += delegate
                {
                    int v = (int)Math.Round(dpi[n].Value / 50) * 50;
                    if (v != dpi[n].Value) { dpi[n].Value = v; return; } // 50'nin katina yuvarlar
                    Edit(c => c.SetDpi(n, v));
                };
                color[i].Click += delegate
                {
                    using (ColorDialog cd = new ColorDialog { Color = color[n].BackColor, FullOpen = true })
                        if (cd.ShowDialog(this) == DialogResult.OK) { color[n].BackColor = cd.Color; Edit(c => c.SetColor(n, cd.Color)); }
                };
            }
            stages.SelectedIndexChanged += delegate
            {
                int count = Value(stages);
                Edit(c =>
                {
                    c.Set(MouseConfig.Stages, count);
                    if (c.Get(MouseConfig.CurrentDpi) >= count) c.Set(MouseConfig.CurrentDpi, count - 1);
                });
                if (!filling) Fill();
            };

            TableLayoutPanel s = Grid(3);
            Row(s, "Polling rate", rate, Mark(Help.Rate)); Row(s, "LOD (kalkma mesafesi)", lod, Mark(Help.Lod)); Row(s, "Sensör modu", mode, Mark(Help.Mode));
            CheckBox[] checks = { motion, ripple, angle, competitive, scan20k };
            string[] checkHelp = { Help.Motion, Help.Ripple, Help.Angle, Help.Competitive, Help.Scan20K };
            for (int i = 0; i < checks.Length; i++)
            {
                Control row = Help.Beside(checks[i], Mark(checkHelp[i]));
                s.Controls.Add(row); s.SetColumnSpan(row, 3);
            }
            foreach (Option o in new[] { new Option(3, "0.7 mm"), new Option(1, "1 mm"), new Option(2, "2 mm") }) lod.Items.Add(o);
            mode.Items.Add(new Option(0, "LP (normal)")); mode.Items.Add(new Option(1, "HP (yüksek)"));
            Bind(rate, MouseConfig.ReportRate); Bind(lod, MouseConfig.Lod); Bind(mode, MouseConfig.SensorMode);
            Bind(motion, MouseConfig.MotionSync); Bind(ripple, MouseConfig.Ripple); Bind(angle, MouseConfig.Angle);
            Bind(competitive, MouseConfig.Competitive); Bind(scan20k, MouseConfig.Scan20K);
            competitive.CheckedChanged += delegate { if (!filling) Allow(scan20k, competitive.Checked && edited.Get(MouseConfig.Scan20K) >= 0); };

            TableLayoutPanel k = Grid(3);
            for (int i = 0; i < keys.Length; i++)
            {
                int n = i;
                keys[i] = Combo(250); keys[i].MaxDropDownItems = 20;
                Row(k, KeyNames[i], keys[i], new HelpMark(tip, () => keys[n].SelectedItem == null ? "Tuş görevi\nBu tuşa basınca mouse'un ne yapacağını seçersin. Mouse bağlanınca görevi burada görünür." : Help.Task((KeyAction)keys[n].SelectedItem)));
                keys[i].SelectionChangeCommitted += delegate { KeyChosen(n); };
            }

            TableLayoutPanel o2 = Grid(3);
            Row(o2, "Tuş gecikmesi (ms)", debounce, Mark(Help.Debounce)); Row(o2, "Uyku süresi", sleep, Mark(Help.Sleep));
            Label hint = new Label { Text = "8 ms altındaki gecikme çift tıklamaya yol açabilir.", AutoSize = true, ForeColor = SystemColors.GrayText };
            o2.Controls.Add(hint); o2.SetColumnSpan(hint, 3);
            foreach (Option o in new[] { new Option(1, "10 saniye"), new Option(3, "30 saniye"), new Option(6, "1 dakika"), new Option(30, "5 dakika"), new Option(60, "10 dakika"), new Option(180, "30 dakika") }) sleep.Items.Add(o);
            debounce.ValueChanged += delegate { Edit(c => c.Set(MouseConfig.Debounce, (int)debounce.Value)); };
            // Site ikisini birlikte yazar
            sleep.SelectedIndexChanged += delegate { Edit(c => { c.Set(MouseConfig.Sleep, Value(sleep)); if (c.Get(MouseConfig.CompetitiveTime) >= 0) c.Set(MouseConfig.CompetitiveTime, Value(sleep)); }); };

            foreach (Control c in new Control[] { stages, rate, lod, mode, sleep, debounce, motion, ripple, angle, competitive, scan20k }) inputs[c] = true;
            foreach (Control c in active) inputs[c] = true;
            foreach (Control c in dpi) inputs[c] = true;
            foreach (Control c in color) inputs[c] = true;
            foreach (Control c in keys) inputs[c] = true;
            tip.SetToolTip(write, "Değiştirdiğin ayarları etkin profile yazar ve doğrular.");
            tip.SetToolTip(undo, "Henüz yazılmamış değişiklikleri geri alır.");
            tip.SetToolTip(reload, "Ayarları mouse'dan yeniden okur.");
            tip.SetToolTip(backup, "4 profilin bütün ayarlarını (makrolar dahil) bilgisayara kaydeder.");
            tip.SetToolTip(restore, "4 profili seçtiğin yedekteki hâline döndürür.");

            FlowLayoutPanel left = Column(), right = Column();
            left.Controls.Add(Group("DPI", d)); left.Controls.Add(Group("Sensör", s));
            right.Controls.Add(Group("Tuş görevleri", k)); right.Controls.Add(Group("Diğer", o2));
            body.AutoSize = true; body.Dock = DockStyle.Top; body.ColumnCount = 2; body.RowCount = 1;
            body.Controls.Add(left, 0, 0); body.Controls.Add(right, 1, 0);

            FlowLayoutPanel bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(2) };
            bar.Controls.AddRange(new Control[] { write, undo, reload, backup, restore });
            write.Click += delegate { Write(); };
            undo.Click += delegate { edited = original.Clone(); Fill(); UpdateState(null); };
            reload.Click += delegate { Reload(null); };
            backup.Click += delegate { Run("4 profil yedekleniyor…", m => Save(Backup.Take(m)), "Yedek alındı."); };
            restore.Click += delegate { Restore(); };

            Panel scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            scroll.Controls.Add(body);
            Controls.Add(scroll); Controls.Add(bar); Controls.Add(info);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) tip.Dispose();
            base.Dispose(disposing);
        }

        static FlowLayoutPanel Column() { return new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0) }; }
        static int Value(ComboBox c) { return ((Option)c.SelectedItem).Value; }
        void Bind(ComboBox c, int offset) { c.SelectedIndexChanged += delegate { Edit(x => x.Set(offset, Value(c))); }; }
        void Bind(CheckBox c, int offset) { c.CheckedChanged += delegate { Edit(x => x.Set(offset, c.Checked ? 1 : 0)); }; }

        void Edit(Action<MouseConfig> change)
        {
            if (filling || edited == null) return;
            change(edited);
            UpdateState(null);
        }

        bool Dirty { get { return edited != null && edited.ChangesFrom(original).Count > 0; } }

        void Select(ComboBox c, int value, string unknown)
        {
            Allow(c, value >= 0);
            foreach (object o in c.Items) if (((Option)o).Value == value) { c.SelectedItem = o; return; }
            if (value < 0) { c.SelectedIndex = -1; return; }
            c.Items.Add(new Option(value, unknown)); // listede olmayan mevcut deger korunur
            c.SelectedIndex = c.Items.Count - 1;
        }

        void Select(CheckBox c, int offset) { int v = edited.Get(offset); Allow(c, v >= 0); c.Checked = v > 0; }

        void Fill()
        {
            filling = true;
            try
            {
                int count = edited.Get(MouseConfig.Stages), cur = edited.Get(MouseConfig.CurrentDpi);
                Select(stages, count, count.ToString());
                for (int i = 0; i < MouseConfig.MaxStages; i++)
                {
                    bool used = i < count;
                    Allow(active[i], used); Allow(dpi[i], used); Allow(color[i], used);
                    active[i].Checked = i == cur;
                    dpi[i].Value = Math.Max(50, Math.Min(MouseConfig.MaxDpi, edited.GetDpi(i)));
                    color[i].BackColor = used ? edited.GetColor(i) : SystemColors.Control;
                }
                rate.Items.Clear();
                foreach (int hz in new[] { 125, 250, 500, 1000, 2000, 4000, 8000 })
                    if (hz <= edited.Device.MaxHz) rate.Items.Add(new Option(MouseConfig.HzToRate(hz), hz + " Hz"));
                int r = edited.Get(MouseConfig.ReportRate);
                Select(rate, r, MouseConfig.RateToHz(r) + " Hz (alıcıyla)");
                int l = edited.Get(MouseConfig.Lod); Select(lod, l, "Özel (" + l + ")");
                int m = edited.Get(MouseConfig.SensorMode); Select(mode, m, "Özel (" + m + ")");
                int s = edited.Get(MouseConfig.Sleep); Select(sleep, s, s * 10 + " saniye");
                Select(motion, MouseConfig.MotionSync); Select(ripple, MouseConfig.Ripple); Select(angle, MouseConfig.Angle);
                Select(competitive, MouseConfig.Competitive); Select(scan20k, MouseConfig.Scan20K);
                if (!competitive.Checked) Allow(scan20k, false);
                int db = edited.Get(MouseConfig.Debounce);
                Allow(debounce, db >= 0 && db <= 30); debounce.Value = Math.Max(0, Math.Min(30, db));
                for (int i = 0; i < keys.Length; i++) FillKey(i);
            }
            finally { filling = false; }
        }

        static readonly KeyAction CustomShortcut = new KeyAction { Text = "Özel kısayol seç…" }, CustomFire = new KeyAction { Text = "Ateş tuşu ayarla…" };

        void FillKey(int i)
        {
            KeyAction now = edited.GetKey(i), found = null;
            keys[i].Items.Clear();
            foreach (KeyAction a in KeyAction.Presets()) { keys[i].Items.Add(a); if (a.Same(now)) found = a; }
            keys[i].Items.Add(CustomShortcut); keys[i].Items.Add(CustomFire);
            if (found == null) { keys[i].Items.Insert(0, now); found = now; }
            keys[i].SelectedItem = found;
        }

        void KeyChosen(int i)
        {
            KeyAction a = (KeyAction)keys[i].SelectedItem;
            if (a == CustomShortcut) a = KeyDialogs.AskShortcut(this);
            else if (a == CustomFire) a = KeyDialogs.AskFire(this);
            if (a != null && !a.Same(edited.GetKey(i))) edited.SetKey(i, a);
            filling = true; FillKey(i); filling = false;
            UpdateState(null);
        }

        /// Profil ismi degisti
        public void RefreshText() { if (!busy) UpdateState(null); }

        /// Ana pencere her durum degisiminde cagirir
        public void OnStatus(MouseStatus st)
        {
            online = st.Online;
            liveProfile = st.Online ? st.Profile : -1;
            if (busy) return;
            if (Visible && online && (original == null || original.Profile != liveProfile) && !Dirty) Reload(null);
            else UpdateState(null);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible && online && !busy && !Dirty) Reload(null);
        }

        void UpdateState(string message)
        {
            bool support = edited != null && edited.Device.SettingsSupported, dirty = Dirty, same = edited != null && edited.Profile == liveProfile;
            SetBody(support && !busy && online);
            write.Enabled = undo.Enabled = support && dirty && !busy;
            write.Enabled &= online && same;
            reload.Enabled = online && !busy;
            backup.Enabled = restore.Enabled = support && online && !busy && !dirty;
            if (message == null)
                message = !online ? "Mouse bağlı değil veya uykuda."
                    : edited == null ? "Ayarlar okunuyor…"
                    : !support ? "Bu Scyrox modelinin ayarları henüz desteklenmiyor; profil geçişi çalışır."
                    : dirty && !same ? label(edited.Profile) + " için yazılmamış değişiklik var ama etkin profil değişti. O profile dönün ya da Vazgeç'e basın."
                    : dirty ? label(edited.Profile) + ": yazılmamış değişiklik var."
                    : label(edited.Profile) + " ayarları. Başka profili düzenlemek için yukarıdan o profile geçin.";
            info.Text = message;
            info.ForeColor = dirty ? Color.FromArgb(176, 84, 0) : SystemColors.ControlText;
        }

        /// Isi arka planda yapar, bitince ekrana doner
        void Run(string text, Action<MouseProtocol> work, string done)
        {
            busy = true; UpdateState(text);
            MouseConfig fresh = null;
            mouse.Run(m =>
            {
                try { work(m); }
                finally { try { fresh = MouseConfig.Read(m); } catch (IOException) { } } // hata olsa da ekran gercek durumu gosterir
            }, error =>
            {
                try { BeginInvoke(new Action(() => Finish(fresh, error, done))); } catch (InvalidOperationException) { }
            });
        }

        void Finish(MouseConfig fresh, Exception error, string done)
        {
            busy = false;
            if (fresh != null)
            {
                original = fresh; edited = fresh.Clone(); liveProfile = fresh.Profile;
                if (fresh.Device.SettingsSupported) Fill();
            }
            UpdateState(error == null ? done : "Hata: " + error.Message);
            if (error != null && done != null) MessageBox.Show(this, error.Message, "Scyrox Profil", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void Reload(string done)
        {
            if (Dirty && MessageBox.Show(this, "Yazılmamış değişiklikler silinsin mi?", "Scyrox Profil", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            Run("Ayarlar okunuyor…", m => { }, done);
        }

        void Write()
        {
            string error = edited.Validate();
            if (error != null) { MessageBox.Show(this, error, "Scyrox Profil"); return; }
            MouseConfig from = original, to = edited.Clone();
            bool first = !Directory.Exists(backupDir) || Directory.GetFiles(backupDir, "*.txt").Length == 0;
            Run(first ? "Önce 4 profil yedekleniyor, sonra yazılacak…" : "Mouse'a yazılıyor…", m =>
            {
                if (first) Save(Backup.Take(m));
                to.WriteChanges(m, from);
            }, label(to.Profile) + " yazıldı ve doğrulandı.");
        }

        void Save(Backup b) { b.Save(Path.Combine(backupDir, DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".txt")); }

        void Restore()
        {
            Directory.CreateDirectory(backupDir);
            using (OpenFileDialog f = new OpenFileDialog { InitialDirectory = backupDir, Filter = "Yedek (*.txt)|*.txt", Title = "Geri yüklenecek yedek" })
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                if (MessageBox.Show(this, "4 profilin tüm ayarları yedekteki hâline dönecek. Devam edilsin mi?", "Scyrox Profil", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                string file = f.FileName;
                Run("Yedek geri yükleniyor…", m => Backup.Load(file).Restore(m), "Yedek geri yüklendi ve doğrulandı.");
            }
        }
    }

    static class KeyDialogs
    {
        class KeyBox : TextBox
        {
            public int Hid;
            protected override bool ProcessCmdKey(ref Message msg, Keys data)
            {
                int h = HidKeys.FromLParam(msg.LParam.ToInt64());
                if (h != 0) { Hid = h; Text = HidKeys.Name(1 << 16 | h); }
                return true;
            }
        }

        static Form Dialog(string title, Control body)
        {
            Form f = new Form { Text = title, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, Font = new Font("Segoe UI", 9.75f), Padding = new Padding(12) };
            FlowLayoutPanel p = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Location = new Point(12, 12) };
            Button ok = new Button { Text = "Tamam", DialogResult = DialogResult.OK, AutoSize = true, Anchor = AnchorStyles.Right };
            p.Controls.Add(body); p.Controls.Add(ok);
            f.Controls.Add(p);
            return f;
        }

        public static KeyAction AskShortcut(IWin32Window owner)
        {
            string[] names = { "Ctrl", "Shift", "Alt", "Win" };
            CheckBox[] mods = new CheckBox[4];
            FlowLayoutPanel p = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            p.Controls.Add(new Label { Text = "Yanında basılacakları işaretleyin, sonra kutuya tıklayıp tuşa basın.", AutoSize = true });
            FlowLayoutPanel row = new FlowLayoutPanel { AutoSize = true };
            for (int i = 0; i < 4; i++) row.Controls.Add(mods[i] = new CheckBox { Text = names[i], AutoSize = true });
            p.Controls.Add(row);
            KeyBox box = new KeyBox { Width = 220, ReadOnly = true, BackColor = SystemColors.Window };
            p.Controls.Add(box);
            using (Form f = Dialog("Özel kısayol", p))
            {
                f.Shown += delegate { box.Focus(); };
                while (f.ShowDialog(owner) == DialogResult.OK)
                {
                    List<int> codes = new List<int>();
                    for (int i = 0; i < 4; i++) if (mods[i].Checked) codes.Add(1 << i);
                    if (box.Hid != 0) codes.Add(1 << 16 | box.Hid);
                    if (codes.Count >= 1 && codes.Count <= 3) return new KeyAction { Type = KeyAction.Shortcut, Codes = codes.ToArray() };
                    MessageBox.Show(owner, codes.Count == 0 ? "Bir tuş seçin." : "En fazla 3 tuş birleştirilebilir.", "Scyrox Profil");
                }
            }
            return null;
        }

        public static KeyAction AskFire(IWin32Window owner)
        {
            NumericUpDown times = new NumericUpDown { Maximum = 3, Value = 2 }, gap = new NumericUpDown { Minimum = 10, Maximum = 255, Value = 30 };
            TableLayoutPanel t = new TableLayoutPanel { AutoSize = true, ColumnCount = 2 };
            t.Controls.Add(new Label { Text = "Tıklama sayısı (0 = basılı tuttukça)", AutoSize = true }); t.Controls.Add(times);
            t.Controls.Add(new Label { Text = "Aralık (10-255)", AutoSize = true }); t.Controls.Add(gap);
            using (Form f = Dialog("Ateş tuşu", t))
                return f.ShowDialog(owner) == DialogResult.OK ? new KeyAction { Type = KeyAction.Fire, P1 = (byte)gap.Value, P2 = (byte)times.Value } : null;
        }
    }
}
