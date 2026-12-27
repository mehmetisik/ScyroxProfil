using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Scyrox Profil")]
[assembly: AssemblyProduct("Scyrox Profil")]
[assembly: AssemblyVersion("2.3.0.0")]

namespace ScyroxProfil
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            bool first;
            using (Mutex one = new Mutex(true, "ScyroxProfil_TekOrnek", out first))
            using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, "ScyroxProfil_Goster"))
            {
                if (!first) { show.Set(); return; } // zaten acik: penceresini goster
                SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScyroxProfil");
                MainForm.RefreshStartPath();
                using (MainForm f = new MainForm(Settings.Load(Path.Combine(dir, "ayarlar.txt")), HidChannel.OpenAll, Path.Combine(dir, "yedek")))
                {
                    IntPtr created = f.Handle; // gizli baslarken de bildirimler gelsin
                    RegisteredWaitHandle reg = ThreadPool.RegisterWaitForSingleObject(show,
                        delegate { try { f.BeginInvoke(new Action(f.ShowWindow)); } catch (InvalidOperationException) { } }, null, -1, false);
                    if (Array.IndexOf(args, "/gizli") < 0) f.ShowWindow();
                    Application.Run();
                    reg.Unregister(null);
                }
            }
        }
    }

    public class MainForm : Form
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        readonly Settings settings;
        readonly Engine engine;
        readonly MouseWorker mouse;
        readonly ForegroundWatcher watcher;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Label status = new Label(), gameLabel = new Label();
        readonly Button[] profileButtons = new Button[4];
        readonly ToolStripMenuItem[] profileItems = new ToolStripMenuItem[4];
        readonly DataGridViewComboBoxColumn profileColumn = new DataGridViewComboBoxColumn { HeaderText = "Mouse profili", FillWeight = 35, FlatStyle = FlatStyle.Flat };
        MouseStatus lastStatus = new MouseStatus();
        readonly DataGridView grid = new DataGridView();
        readonly ComboBox defaultBox = new ComboBox();
        readonly ComboBox desktopBox = new ComboBox();
        readonly Osd osd = new Osd();
        readonly Icon appIcon = LoadIcon(32);
        int shownProfile = -1;
        readonly CheckBox osdBox = new CheckBox(), keepBox = new CheckBox(), startBox = new CheckBox(), pauseBox = new CheckBox();
        readonly ToolStripMenuItem pauseItem = new ToolStripMenuItem("Otomatik geçişi duraklat");
        readonly System.Windows.Forms.Timer settle = new System.Windows.Forms.Timer(), slow = new System.Windows.Forms.Timer();
        readonly SettingsPanel panel;
        readonly TabControl tabs = new TabControl();
        readonly ToolTip tip = new ToolTip { ShowAlways = true, AutoPopDelay = 32000 };
        FormWindowState lastState = FormWindowState.Normal;
        IntPtr iconHandle;
        bool loading = true;

        public MainForm(Settings s, Func<List<IChannel>> open, string backupDir)
        {
            settings = s;
            mouse = new MouseWorker(open, 5000);
            engine = new Engine(s, ForegroundWatcher.IsRunning, mouse.EnterGame, mouse.LeaveGame);
            mouse.InGame = () => engine.ActiveGame != null;
            panel = new SettingsPanel(mouse, backupDir, s.Label) { Dock = DockStyle.Fill };
            BuildUi();
            BuildTray();
            ShowNames();
            mouse.StatusChanged += st => { try { BeginInvoke(new Action(() => ShowStatus(st))); } catch (InvalidOperationException) { } };

            // Alt+Tab sirasinda art arda gelen gecisleri tek islem yapar
            settle.Interval = 400;
            settle.Tick += delegate { settle.Stop(); Evaluate(); };
            // Yalnizca "oyun kapanana kadar koru" acikken ve oyundayken calisir
            slow.Interval = 5000;
            slow.Tick += delegate { Evaluate(); };
            watcher = new ForegroundWatcher(() => { settle.Stop(); settle.Start(); });
            loading = false;
            IntPtr h = Handle;
            mouse.Refresh();
            settle.Start();
        }

        void Evaluate()
        {
            if (pauseBox.Checked) engine.Stop();
            else engine.Update(ForegroundWatcher.CurrentExe());
            slow.Enabled = engine.ActiveGame != null && settings.KeepWhileRunning;
            gameLabel.Text = pauseBox.Checked ? "Otomatik geçiş duraklatıldı"
                : engine.ActiveGame != null ? "Algılanan oyun: " + engine.ActiveGame : "Listedeki bir oyun açık değil";
        }

        void BuildUi()
        {
            Text = "Scyrox Profil";
            Icon = appIcon;
            Font = new Font("Segoe UI", 9.75f);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(800, 780);
            MinimumSize = new Size(600, 500);
            StartPosition = FormStartPosition.CenterScreen;

            TableLayoutPanel root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12) };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            status.AutoSize = true;
            status.UseMnemonic = false;
            status.Font = new Font("Segoe UI Semibold", 11.5f);
            status.Text = "Mouse aranıyor…";
            gameLabel.AutoSize = true;
            gameLabel.ForeColor = SystemColors.GrayText;
            gameLabel.Margin = new Padding(3, 2, 3, 8);

            TableLayoutPanel buttons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                Button b = new Button { Dock = DockStyle.Fill, Height = 50, FlatStyle = FlatStyle.Flat, Enabled = false, UseMnemonic = false };
                b.MouseUp += (o, e) => { if (e.Button == MouseButtons.Right) RenameProfiles(n); };
                b.Click += delegate { mouse.Manual(n); };
                profileButtons[i] = b;
                buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
                buttons.Controls.Add(b, i, 0);
            }

            grid.Dock = DockStyle.Fill;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.BackgroundColor = SystemColors.Window;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.EditMode = DataGridViewEditMode.EditOnEnter;
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Oyun", ReadOnly = true, FillWeight = 65 });
            grid.Columns.Add(profileColumn);
            grid.CurrentCellDirtyStateChanged += delegate { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += delegate { SaveGames(); };
            grid.RowsRemoved += delegate { SaveGames(); };

            FlowLayoutPanel tools = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 4, 0, 8) };
            tools.Controls.Add(ToolButton("Açık programlardan ekle", AddFromRunning));
            tools.Controls.Add(ToolButton("Dosyadan ekle…", AddFromFile));
            tools.Controls.Add(ToolButton("Sil", RemoveSelected));

            FlowLayoutPanel def = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
            def.Controls.Add(new Label { Text = "Oyundan çıkınca:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
            defaultBox.DropDownStyle = ComboBoxStyle.DropDownList;
            defaultBox.Width = 290;
            defaultBox.SelectedIndexChanged += delegate { if (loading) return; settings.DefaultProfile = defaultBox.SelectedIndex - 1; Save(); };
            def.Controls.Add(defaultBox);

            FlowLayoutPanel desk = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
            desk.Controls.Add(new Label { Text = "Masaüstüne gelince:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
            desktopBox.DropDownStyle = ComboBoxStyle.DropDownList;
            desktopBox.Width = 290;
            desktopBox.SelectedIndexChanged += delegate { if (loading) return; settings.DesktopProfile = desktopBox.SelectedIndex - 1; Save(); };
            desk.Controls.Add(desktopBox);
            desk.Controls.Add(new HelpMark(tip, () => Help.DesktopHelp));

            SetupCheck(osdBox, "Profil değişince sağ üstte adını göster", settings.ShowOsd,
                delegate { settings.ShowOsd = osdBox.Checked; Save(); if (osdBox.Checked && shownProfile >= 0) osd.ShowProfile(shownProfile, settings.Names[shownProfile]); });
            SetupCheck(keepBox, "Alt+Tab yapınca değiştirme, oyun kapanana kadar profili koru", settings.KeepWhileRunning,
                delegate { settings.KeepWhileRunning = keepBox.Checked; Save(); Evaluate(); });
            SetupCheck(startBox, "Windows ile birlikte başlat", StartsWithWindows(), delegate { SetStartWithWindows(startBox.Checked); });
            SetupCheck(pauseBox, "Otomatik geçişi duraklat", false, delegate { pauseItem.Checked = pauseBox.Checked; Evaluate(); });

            TableLayoutPanel games = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(6) };
            games.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            def.Controls.Add(new HelpMark(tip, () => Help.AfterGame));
            AddRows(games, grid, tools, desk, def, WithHelp(osdBox, Help.Osd), WithHelp(keepBox, Help.Keep), WithHelp(startBox, Help.Start), WithHelp(pauseBox, Help.Pause));
            tabs.Dock = DockStyle.Fill;
            tabs.TabPages.Add("Oyunlar"); tabs.TabPages.Add("Mouse ayarları");
            tabs.TabPages[0].Controls.Add(games); tabs.TabPages[1].Controls.Add(panel);
            foreach (TabPage t in tabs.TabPages) t.BackColor = SystemColors.Control;
            TableLayoutPanel top = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0) };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.Controls.Add(status, 0, 0); top.Controls.Add(gameLabel, 0, 1);
            FlowLayoutPanel corner = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            corner.Controls.Add(ToolButton("Profillere isim ver", () => RenameProfiles(0)));
            corner.Controls.Add(ToolButton("Hakkında", () => AboutForm.Open(this)));
            top.Controls.Add(corner, 1, 0); top.SetRowSpan(corner, 2);
            AddRows(root, top, buttons, tabs);
            Controls.Add(root);
        }

        Control WithHelp(CheckBox c, string help) { return Help.Beside(c, new HelpMark(tip, () => help)); }

        public void ShowSettingsTab() { tabs.SelectedIndex = 1; }

        /// Tablo ve sekmeler kalan yeri doldurur, digerleri icerigi kadar yer kaplar
        void AddRows(TableLayoutPanel root, params Control[] rows)
        {
            root.RowCount = rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                root.RowStyles.Add(rows[i] == grid || rows[i] == tabs ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
                root.Controls.Add(rows[i], 0, i);
            }
        }

        /// Isimleri goruldugu her yere yazar
        void ShowNames()
        {
            bool before = loading;
            loading = true;
            try
            {
                grid.EndEdit();
                grid.Rows.Clear();
                profileColumn.Items.Clear();
                defaultBox.Items.Clear();
                desktopBox.Items.Clear();
                desktopBox.Items.Add("Değiştirme");
                defaultBox.Items.Add("Oyundan önceki profile dön");
                for (int i = 0; i < 4; i++)
                {
                    string label = settings.Label(i), name = settings.Names[i];
                    profileColumn.Items.Add(label);
                    defaultBox.Items.Add("Geç: " + label);
                    desktopBox.Items.Add("Geç: " + label);
                    profileButtons[i].Text = name == "" ? label : "Profil " + (i + 1) + "\n" + name;
                    profileItems[i].Text = label.Replace("&", "&&");
                }
                foreach (GameRule g in settings.Games) grid.Rows.Add(g.Exe, settings.Label(g.Profile));
                defaultBox.SelectedIndex = settings.DefaultProfile + 1;
                desktopBox.SelectedIndex = settings.DesktopProfile + 1;
            }
            finally { loading = before; }
        }

        /// Isimleri kaydeder ve ekrani yeniler
        public void SetNames(string[] names)
        {
            for (int i = 0; i < 4; i++) settings.Names[i] = Settings.CleanName(names[i]);
            Save();
            ShowNames();
            ShowStatusText(lastStatus);
            panel.RefreshText();
        }

        void RenameProfiles(int focus)
        {
            TableLayoutPanel t = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Location = new Point(12, 12) };
            TextBox[] boxes = new TextBox[4];
            for (int i = 0; i < 4; i++)
            {
                t.Controls.Add(new Label { Text = "Profil " + (i + 1), AutoSize = true, Margin = new Padding(3, 7, 8, 3) });
                t.Controls.Add(boxes[i] = new TextBox { Text = settings.Names[i], MaxLength = Settings.MaxName, Width = 230 });
            }
            Label hint = new Label { Text = "Boş bırakırsan yalnızca \"Profil 1\" gibi görünür.", AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 8) };
            t.Controls.Add(hint); t.SetColumnSpan(hint, 2);
            FlowLayoutPanel bar = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right };
            Button ok = new Button { Text = "Kaydet", AutoSize = true, DialogResult = DialogResult.OK }, cancel = new Button { Text = "Vazgeç", AutoSize = true, DialogResult = DialogResult.Cancel };
            bar.Controls.Add(ok); bar.Controls.Add(cancel);
            t.Controls.Add(bar); t.SetColumnSpan(bar, 2);
            using (Form f = new Form { Text = "Profil isimleri", Font = Font, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, ShowIcon = false, Padding = new Padding(12), AcceptButton = ok, CancelButton = cancel })
            {
                f.Controls.Add(t);
                f.Shown += delegate { boxes[focus].Focus(); boxes[focus].SelectAll(); };
                if (f.ShowDialog(this) == DialogResult.OK) SetNames(Array.ConvertAll(boxes, b => b.Text));
            }
        }

        static Button ToolButton(string text, Action click)
        {
            Button b = new Button { Text = text, AutoSize = true, Padding = new Padding(6, 2, 6, 2) };
            b.Click += delegate { click(); };
            return b;
        }

        static void SetupCheck(CheckBox c, string text, bool value, EventHandler changed)
        {
            c.Text = text; c.AutoSize = true; c.Checked = value;
            c.CheckedChanged += changed;
        }

        void BuildTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Pencereyi aç", null, delegate { ShowWindow(); });
            menu.Items.Add(new ToolStripSeparator());
            for (int i = 0; i < 4; i++) { int n = i; profileItems[i] = new ToolStripMenuItem("", null, delegate { mouse.Manual(n); }); menu.Items.Add(profileItems[i]); }
            menu.Items.Add(new ToolStripSeparator());
            pauseItem.Click += delegate { pauseBox.Checked = !pauseBox.Checked; };
            menu.Items.Add(pauseItem);
            menu.Items.Add("Hakkında", null, delegate { ShowWindow(); AboutForm.Open(this); });
            menu.Items.Add("Çıkış", null, delegate { Application.Exit(); });
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) ShowWindow(); };
            tray.Text = "Scyrox Profil";
            SetIcon("–");
            tray.Visible = true;
        }

        void ShowStatus(MouseStatus st)
        {
            panel.OnStatus(st);
            lastStatus = st;
            ShowStatusText(st);
            if (!st.Online || st.Profile < 0) return;
            // Program acilisindaki ilk okuma degisiklik sayilmaz
            if (shownProfile >= 0 && shownProfile != st.Profile && settings.ShowOsd) osd.ShowProfile(st.Profile, settings.Names[st.Profile]);
            shownProfile = st.Profile;
        }

        void ShowStatusText(MouseStatus st)
        {
            string t;
            if (!st.Found) t = "Scyrox mouse bulunamadı (alıcı veya kablo takılı mı?)";
            else if (!st.Online) t = "Mouse uykuda veya kapalı — hareket ettirin";
            else
            {
                t = "Bağlı  •  " + (st.Profile >= 0 ? settings.Label(st.Profile) : "profil okunamadı");
                if (st.Battery >= 0 && st.Battery <= 100) t += "  •  Pil ~%" + st.Battery + (st.Charging ? " (şarj oluyor)" : "");
            }
            status.Text = t;
            for (int i = 0; i < 4; i++)
            {
                bool on = st.Online && i == st.Profile;
                profileButtons[i].Enabled = st.Found;
                profileButtons[i].BackColor = on ? Color.FromArgb(0, 103, 192) : SystemColors.Window;
                profileButtons[i].ForeColor = on ? Color.White : SystemColors.ControlText;
            }
            tray.Text = t.Length > 63 ? t.Substring(0, 62) + "…" : t; // Windows siniri 63
            SetIcon(st.Online && st.Profile >= 0 ? (st.Profile + 1).ToString() : "–");
        }

        void SetIcon(string text)
        {
            using (Bitmap bmp = DrawIcon(32, text, text == "–" ? Color.Gray : Color.FromArgb(0, 103, 192)))
            {
                IntPtr old = iconHandle;
                iconHandle = bmp.GetHicon();
                Icon ic = Icon.FromHandle(iconHandle);
                tray.Icon = ic; // saatin yaninda etkin profilin numarasi; pencere ve exe simgesi ayri
                if (old != IntPtr.Zero) DestroyIcon(old);
            }
        }

        public static Icon LoadIcon(int size)
        {
            using (Stream s = typeof(MainForm).Assembly.GetManifestResourceStream("src/simge.ico")) return new Icon(s, size, size);
        }

        public static Bitmap DrawIcon(int size, string text, Color color)
        {
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            using (Font f = new Font("Segoe UI", size * 0.69f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Brush back = new SolidBrush(color))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                g.FillEllipse(back, 0, 0, size - 1, size - 1);
                g.DrawString(text, f, Brushes.White, new RectangleF(0, size / 32f, size, size), sf);
            }
            return bmp;
        }

        void SaveGames()
        {
            if (loading) return;
            settings.Games.Clear();
            foreach (DataGridViewRow r in grid.Rows)
                settings.Games.Add(new GameRule { Exe = (string)r.Cells[0].Value, Profile = profileColumn.Items.IndexOf(r.Cells[1].Value) });
            Save();
        }

        void Save()
        {
            if (loading) return;
            try { settings.Save(); }
            catch (Exception e) { MessageBox.Show(this, "Ayarlar kaydedilemedi:\n" + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void AddGame(string exe)
        {
            if (settings.Find(exe) != null) { MessageBox.Show(this, exe + " zaten listede.", Text); return; }
            grid.Rows.Add(exe, settings.Label(0));
            SaveGames();
            grid.CurrentCell = grid.Rows[grid.Rows.Count - 1].Cells[1];
        }

        void AddFromFile()
        {
            using (OpenFileDialog d = new OpenFileDialog { Filter = "Programlar (*.exe)|*.exe", Title = "Oyunun exe dosyasını seçin" })
                if (d.ShowDialog(this) == DialogResult.OK) AddGame(Path.GetFileName(d.FileName));
        }

        void AddFromRunning()
        {
            SortedDictionary<string, string> found = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int self = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcesses())
                using (p)
                {
                    try { if (p.Id != self && p.MainWindowHandle != IntPtr.Zero && p.MainWindowTitle != "") found[p.ProcessName + ".exe"] = p.MainWindowTitle; }
                    catch (InvalidOperationException) { } // bu sirada kapandi
                }
            using (Form f = new Form { Text = "Açık programlar", ClientSize = new Size(480, 360), StartPosition = FormStartPosition.CenterParent, Font = Font, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false })
            {
                ListBox list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
                List<string> names = new List<string>();
                foreach (KeyValuePair<string, string> kv in found) { names.Add(kv.Key); list.Items.Add(kv.Key + "   —   " + kv.Value); }
                Button ok = new Button { Text = "Ekle", Dock = DockStyle.Bottom, Height = 38, DialogResult = DialogResult.OK };
                list.DoubleClick += delegate { if (list.SelectedIndex >= 0) f.DialogResult = DialogResult.OK; };
                f.Controls.Add(list);
                f.Controls.Add(ok);
                f.AcceptButton = ok;
                if (f.ShowDialog(this) == DialogResult.OK && list.SelectedIndex >= 0) AddGame(names[list.SelectedIndex]);
            }
        }

        void RemoveSelected()
        {
            if (grid.CurrentRow != null) grid.Rows.Remove(grid.CurrentRow);
        }

        static bool StartsWithWindows()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue("ScyroxProfil") != null;
        }

        /// Yeni surum baska dosyadan calisiyorsa otomatik baslatma onu gostersin
        public static void RefreshStartPath() { if (StartsWithWindows()) SetStartWithWindows(true); }

        static void SetStartWithWindows(bool on)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                if (on) k.SetValue("ScyroxProfil", "\"" + Application.ExecutablePath + "\" /gizli");
                else k.DeleteValue("ScyroxProfil", false);
        }

        public void ShowWindow()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = lastState;
            Activate();
            mouse.Refresh();
        }

        /// Simge durumuna kucultunce gorev cubugundan kalkar, saatin yaninda calisir
        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (WindowState == FormWindowState.Minimized) Hide();
            else lastState = WindowState;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } // saatin yaninda calismaya devam eder
            base.OnFormClosing(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0219 && m.WParam.ToInt64() == 7 && mouse != null) mouse.DeviceChanged(); // USB degisti
            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                watcher.Dispose(); settle.Dispose(); slow.Dispose();
                osd.Dispose();
                tray.Visible = false; tray.Dispose(); tip.Dispose();
                mouse.Dispose();
            }
            base.Dispose(disposing);
            if (disposing) appIcon.Dispose();
            if (iconHandle != IntPtr.Zero) { DestroyIcon(iconHandle); iconHandle = IntPtr.Zero; }
        }

        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    }
}
