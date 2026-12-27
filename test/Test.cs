using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using ScyroxProfil;
using Help = ScyroxProfil.Help;

/// Gercek mouse'a dokunmadan calisir: sahte mouse kullanir.
class FakeMouse
{
    public int Profile = 1, Writes, FlashWrites;
    public byte[][] Flash = new byte[4][];
    public FakeMouse()
    {
        // Gercek V8'den 2026-12-20'de okunan ilk 192 bayt
        string hex = "015404510055005500550253595900A34F4F00B7454500CB1D1D001B7F7F00577F7F00577F7F00577F7F0057FF00005600FFFF5700FF0056FFFFFF58FFFF0057FFFF0057FFFF0057FFFF0057025380D503520055FF00FF57005580D5035200550101005301020052010400500108004C011000440201005202020051020300500700004E08040049040A0344000000550000005500000055000000550000005501FF00FF070946005500550055064F0055005500550055064F00550A4B";
        for (int p = 0; p < 4; p++)
        {
            Flash[p] = new byte[3072];
            for (int i = 0; i < 3072; i++) Flash[p][i] = 255;
            for (int i = 0; i < hex.Length / 2; i++) Flash[p][i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
        }
    }
    public bool Online = true, Present = true;
    public List<IChannel> Open() { var l = new List<IChannel>(); if (Present) l.Add(new Ch { M = this }); return l; }

    class Ch : IChannel
    {
        public FakeMouse M;
        readonly Queue<byte[]> q = new Queue<byte[]>();
        public void Write(byte[] r)
        {
            int sum = 0;
            foreach (byte b in r) sum += b;
            if (r.Length != 17 || r[0] != 8 || (sum & 255) != 85) throw new Exception("hatali paket");
            q.Enqueue(new byte[] { 8, 10, 0, 0, 0, 1, 64, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }); // araya giren bildirim
            byte[] a = (byte[])r.Clone();
            int ad = r[3] << 8 | r[4];
            if (r[1] == 1) { a[10] = 62; a[11] = 1; a[12] = 2; }
            if (r[1] == 8) Array.Copy(M.Flash[M.Profile], ad, a, 6, r[5]);
            if (r[1] == 7) { Array.Copy(r, 6, M.Flash[M.Profile], ad, r[5]); M.FlashWrites++; }
            if (r[1] == 3) a[6] = (byte)(M.Online ? 1 : 0);
            if (r[1] == 4) { a[6] = 80; a[7] = 0; }
            if (r[1] == 14) a[6] = (byte)M.Profile;
            if (r[1] == 15) { M.Profile = r[6]; M.Writes++; }
            q.Enqueue(a);
        }
        public byte[] Read(int ms) { return q.Count > 0 ? q.Dequeue() : null; }
        public void Dispose() { }
    }
}

static class Test
{
    static int fail;
    static void Check(bool ok, string name) { Console.WriteLine((ok ? "OK    " : "HATA  ") + name); if (!ok) fail++; }
    static bool Until(Func<bool> f) { for (int i = 0; i < 200; i++) { if (f()) return true; Thread.Sleep(10); } return false; }

    static void Pump(Func<bool> until)
    {
        DateTime end = DateTime.Now.AddSeconds(5);
        while (!until() && DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(10); }
    }

    static List<HelpMark> Marks(Control c)
    {
        List<HelpMark> l = new List<HelpMark>();
        if (c is HelpMark) l.Add((HelpMark)c);
        foreach (Control k in c.Controls) l.AddRange(Marks(k));
        return l;
    }

    static List<T> All<T>(Control c) where T : Control
    {
        List<T> l = new List<T>();
        if (c is T) l.Add((T)c);
        foreach (Control k in c.Controls) l.AddRange(All<T>(k));
        return l;
    }

    static void Shot(Form f, string file)
    {
        Application.DoEvents();
        using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(Point.Empty, f.Size)); b.Save(file); }
    }

    delegate bool EnumProc(IntPtr w, IntPtr l);
    struct RECT { public int L, T, R, B; }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumThreadWindows(int thread, EnumProc p, IntPtr l);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern int GetCurrentThreadId();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetClassName(IntPtr w, System.Text.StringBuilder s, int n);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PrintWindow(IntPtr w, IntPtr dc, int flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, out RECT r);

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SetActiveWindow(IntPtr w);

    static IntPtr VisibleBalloon()
    {
        IntPtr found = IntPtr.Zero;
        EnumThreadWindows(GetCurrentThreadId(), (w, l) =>
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(100);
            GetClassName(w, sb, 100);
            if (sb.ToString().Contains("tooltips_class32") && IsWindowVisible(w)) found = w;
            return true;
        }, IntPtr.Zero);
        return found;
    }

    /// Yalniz verilen pencerenin goruntusu
    static void Print(IntPtr w, string file)
    {
        RECT r; GetWindowRect(w, out r);
        using (Bitmap b = new Bitmap(r.R - r.L, r.B - r.T))
        {
            using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(w, dc, 2); g.ReleaseHdc(dc); }
            b.Save(file);
        }
    }

    static void TestDesktop()
    {
        List<string> log = new List<string>();
        bool running = true;
        Settings s = new Settings("yok") { DesktopProfile = 0 };
        s.Games.Add(new GameRule { Exe = "oyun.exe", Profile = 2 });
        Engine e = new Engine(s, x => running, p => log.Add("G" + p), p => log.Add("C" + p));
        Func<string> take = () => { string r = string.Join(" ", log.ToArray()); log.Clear(); return r; };
        e.Update("chrome.exe"); e.Update(Engine.Desktop); e.Update(Engine.Desktop);
        Check(take() == "C0", "masaustune gelince bir kez secilen profil");
        e.Update("chrome.exe");
        Check(take() == "", "normal programa gecince profil kalir");
        e.Update("oyun.exe"); e.Update(Engine.Desktop);
        Check(take() == "G2 C0" && e.ActiveGame == null, "oyundan masaustune donunce masaustu profili");
        e.Update("oyun.exe"); e.Update("chrome.exe");
        Check(take() == "G2 C-1", "oyundan baska programa gecince eski kural");
        s.KeepWhileRunning = true;
        e.Update("oyun.exe"); e.Update(Engine.Desktop);
        Check(take() == "G2", "koru acikken oyun profili masaustunde kalir");
        running = false; e.Update(Engine.Desktop);
        Check(take() == "C0", "oyun kapaninca masaustu profili");
        s.DesktopProfile = -1; e.Update("chrome.exe"); e.Update(Engine.Desktop);
        Check(take() == "", "kapaliyken masaustu bir sey yapmaz");
    }

    static void TestOsd(MainForm f, FakeMouse um, string shot)
    {
        Func<Osd> box = () => { foreach (Form x in Application.OpenForms) if (x is Osd && x.Visible) return (Osd)x; return null; };
        CheckBox on = All<CheckBox>(f).Find(c => c.Text.StartsWith("Profil değişince"));
        on.Checked = true; // kayit testi kapali birakmisti
        Check(box() != null, "kutu acilinca ornek gosterilir");
        Pump(() => box() == null);
        f.SetNames(new[] { "", "Valorant", "", "" });
        f.ShowWindow();
        DateTime end = DateTime.Now.AddMilliseconds(400);
        Pump(() => DateTime.Now > end);
        Check(box() == null, "profil ayniyken kutu cikmaz");
        um.Profile = 1; f.ShowWindow();
        Pump(() => box() != null);
        Osd o = box();
        Check(o != null && o.Label == "Valorant", "profil degisince sag ustte adi gorunur");
        if (o != null)
        {
            Rectangle sc = Screen.FromControl(o).Bounds;
            Check(o.Left > sc.Left + sc.Width / 2 && o.Right <= sc.Right && o.Top < sc.Top + 100, "kutu sag ustte");
            Application.DoEvents();
            Print(o.Handle, shot + "6.png");
        }
        Pump(() => box() == null);
        Check(box() == null, "kutu kendiliginden kaybolur");
        All<CheckBox>(f).Find(c => c.Text.StartsWith("Profil değişince")).Checked = false;
        um.Profile = 2; f.ShowWindow();
        end = DateTime.Now.AddMilliseconds(500);
        Pump(() => DateTime.Now > end);
        Check(box() == null, "kapatilinca kutu cikmaz");
        f.WindowState = FormWindowState.Normal;
        Shot(f, shot + "5.png");
    }

    static void TestNames(MainForm f, FakeMouse um, string file, string shot)
    {
        um.Present = true;
        f.ShowWindow();
        Func<string> status = () => string.Join("|", All<Label>(f).ConvertAll(l => l.Text).ToArray());
        Pump(() => status().Contains("Bağlı"));
        f.SetNames(new[] { "", "Valorant", "Çok uzun bir profil ismi denemesi", "A&B" });
        Pump(() => status().Contains("Çok uzun bir profil"));
        Settings s = Settings.Load(file);
        Check(s.Names[1] == "Valorant" && s.Names[2].Length <= 20 && s.Names[3] == "A&B" && s.Names[0] == "", "isimler kaydedilir");
        Check(s.Games.Count == 2 && s.Games[0].Profile == 2 && s.Games[1].Profile == 0 && s.DefaultProfile == 3, "isim vermek oyun listesini bozmaz");
        DataGridView g = All<DataGridView>(f)[0];
        Check((string)g.Rows[0].Cells[1].Value == s.Label(2) && All<Button>(f).Exists(b => b.Text == "Profil 2\nValorant") && status().Contains("Profil 3 – "), "isim her yerde gorunur");
        g.Rows[1].Cells[1].Value = s.Label(1);
        Check(Settings.Load(file).Games[1].Profile == 1, "isimli listeden profil secilir");
        All<TabControl>(f)[0].SelectedIndex = 0;
        f.SetNames(new[] { "", "", "", "" });
        s = Settings.Load(file);
        Check(s.Names[1] == "" && s.Games[1].Profile == 1 && (string)g.Rows[1].Cells[1].Value == "Profil 2", "isim silinince eski haline doner");

        string dir = AboutForm.ExportSource(Path.GetDirectoryName(file));
        Check(File.Exists(Path.Combine(dir, "AGENTS.md")) && File.Exists(Path.Combine(dir, "DERLE.bat")) && File.Exists(Path.Combine(dir, "test", "Test.cs")) && Directory.GetFiles(Path.Combine(dir, "src")).Length == 9, "kaynak kodu disari verilir");
    }

    static void TestUi(MainForm f, FakeMouse um, string shot)
    {
        List<HelpMark> marks = Marks(f);
        bool good = marks.Count == 26;
        foreach (HelpMark h in marks)
        {
            good &= h.Content.Length > 60;
            foreach (string line in Help.Wrap(h.Content, 62).Split((char)10)) good &= line.Length <= 62;
        }
        Check(good, "soru isaretleri dolu (" + marks.Count + ")");
        bool tasks = true;
        foreach (KeyAction a in KeyAction.Presets()) tasks &= !Help.Task(a).Contains("tanımlı değil");
        Check(tasks, "her tus gorevinin aciklamasi var");

        // Ekrandan degistir + Mouse'a yaz dugmesi
        CheckBox ripple = All<CheckBox>(f).Find(c => c.Text.StartsWith("Ripple"));
        Button write = All<Button>(f).Find(b => b.Text == "Mouse'a yaz");
        Check(!write.Enabled && ripple.Enabled, "degisiklik yokken yazma kapali");
        ripple.Checked = true;
        Check(write.Enabled && um.FlashWrites == 0, "isaretlemek tek basina yazmaz");
        write.PerformClick();
        Pump(() => um.Flash[2][177] == 1 && ripple.Enabled && !write.Enabled);
        Check(um.Flash[2][177] == 1 && um.Flash[2][178] == 84 && um.FlashWrites == 1 && um.Profile == 2 && um.Flash[0][177] == 0, "dugme yalniz o ayari o profile yazar");

        AboutForm.Open(f);
        Check(AboutForm.Current != null && AboutForm.Current.Visible, "hakkinda acilir");
        List<RichTextBox> pages = All<RichTextBox>(AboutForm.Current);
        Check(pages.Count == 6 && pages.TrueForAll(p => p.TextLength > 200), "hakkinda sayfalari dolu");
        Check(pages[5].Text.Contains("Hafıza haritası"), "kilavuz programin icinde");
        All<TabControl>(AboutForm.Current)[0].SelectedIndex = 5;
        Application.DoEvents();
        Print(AboutForm.Current.Handle, shot + "3.png");

        SetActiveWindow(f.Handle); // Windows Forms balonu yalniz etkin pencerede acar
        HelpMark mark = Marks(f).Find(m => m.Content.StartsWith("Ripple"));
        typeof(HelpMark).GetMethod("OnMouseEnter", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(mark, new object[] { EventArgs.Empty });
        IntPtr balloon = IntPtr.Zero;
        Pump(() => { balloon = VisibleBalloon(); return balloon != IntPtr.Zero; });
        Check(balloon != IntPtr.Zero, "soru isaretine gelince balon acilir");
        if (balloon != IntPtr.Zero) Print(balloon, shot + "4.png");
        typeof(HelpMark).GetMethod("OnMouseLeave", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(mark, new object[] { EventArgs.Empty });
        Pump(() => VisibleBalloon() == IntPtr.Zero);
        Check(VisibleBalloon() == IntPtr.Zero, "ayrilinca balon kapanir");
        f.WindowState = FormWindowState.Minimized;
        Application.DoEvents();
        Check(!f.Visible && AboutForm.Current == null, "kucultunce gorev cubugundan kalkar");
        f.ShowWindow(); Application.DoEvents();
        Check(f.Visible && f.WindowState == FormWindowState.Normal, "simgeden normal acilir");
        f.WindowState = FormWindowState.Maximized; Application.DoEvents();
        f.WindowState = FormWindowState.Minimized; Application.DoEvents();
        f.ShowWindow(); Application.DoEvents();
        Check(f.Visible && f.WindowState == FormWindowState.Maximized, "tam ekransa tam ekran doner");
        f.Close(); Application.DoEvents();
        Check(!f.Visible && !f.IsDisposed, "carpi programi kapatmaz");
        f.WindowState = FormWindowState.Normal;

        um.Present = false;
        f.ShowWindow();
        Pump(() => !ripple.Enabled);
        bool usable = true;
        foreach (HelpMark h in Marks(f)) usable &= h.Enabled;
        Check(!ripple.Enabled && usable, "mouse yokken ayarlar kilitli, aciklamalar acik");
    }

    static void TestConfig(string dir)
    {
        FakeMouse f = new FakeMouse { Profile = 2 };
        MouseProtocol m = new MouseProtocol(f.Open()[0]);
        MouseConfig o = MouseConfig.Read(m), e = o.Clone();
        Check(o.GetDpi(0) == 4500 && o.GetDpi(3) == 1500 && o.Get(MouseConfig.Stages) == 4 && o.Get(MouseConfig.Sleep) == 6, "gercek mouse degerleri cozulur");
        Check(MouseConfig.RateToHz(o.Get(MouseConfig.ReportRate)) == 1000 && MouseConfig.HzToRate(125) == 8 && MouseConfig.HzToRate(2000) == 16 && MouseConfig.RateToHz(64) == 8000, "polling rate cevirisi");
        for (int i = 0; i < 5; i++) { e.SetDpi(i, o.GetDpi(i)); e.SetColor(i, o.GetColor(i)); }
        for (int k = 0; k < 6; k++) e.SetKey(k, o.GetKey(k));
        Check(e.ChangesFrom(o).Count == 0, "ayni degerleri kurmak baytlari degistirmez");
        bool all = true;
        for (int d = 50; d <= 30000; d += 50) { e.SetDpi(4, d); all &= e.GetDpi(4) == d; }
        Check(all, "tum DPI degerleri");
        foreach (KeyAction a in KeyAction.Presets()) { e.SetKey(5, a); all &= e.GetKey(5).Same(a); }
        Check(all, "tum tus gorevleri");
        e = o.Clone();
        e.SetKey(5, new KeyAction { Type = 5, Codes = new[] { 1, 1 << 16 | 6 } });
        // Site: [4, 80 01 00, 81 06 00, 41 06 00, 40 01 00, saglama]
        Check(BitConverter.ToString(e.Data, 256 + 160, 14) == "04-80-01-00-81-06-00-41-06-00-40-01-00-C1", "Ctrl+C siteyle ayni yazilir");

        Backup b = Backup.Take(m);
        string file = Path.Combine(dir, "yedek", "t.txt");
        b.Save(file);
        Check(f.Profile == 2 && f.FlashWrites == 0, "yedek ayar yazmaz, profile geri doner");
        e.SetDpi(0, 12800); e.Set(MouseConfig.Lod, 1);
        e.WriteChanges(m, o);
        MouseConfig r = MouseConfig.Read(m);
        Check(r.ChangesFrom(e).Count == 0 && f.FlashWrites == 5, "yalniz degisenler yazilir");
        Check(f.Flash[1][10] == 2, "diger profiller etkilenmez");
        f.Profile = 0;
        bool refused = false;
        try { e.WriteChanges(m, o); } catch (IOException) { refused = true; }
        Check(refused && f.Flash[0][10] == 2, "profil degistiyse yazmaz");
        f.Profile = 2;
        MouseConfig noLeft = r.Clone(); noLeft.SetKey(0, new KeyAction { Type = 0 });
        refused = false;
        try { noLeft.WriteChanges(m, r); } catch (IOException) { refused = true; }
        Check(refused, "sol tiksiz ayar yazilmaz");
        Backup.Load(file).Restore(m);
        Check(f.Profile == 2 && MouseConfig.Read(m).ChangesFrom(o).Count == 0 && f.Flash[2][256 + 160] == 255, "yedek birebir geri yuklenir");
    }

    [STAThread]
    static int Main(string[] args)
    {
        // Sitedeki JS ile ayni hesap: yuk = [15,0,0,0,1,2,...], son bayt = 85 - 18 - 8 = 59
        byte[] p = MouseProtocol.BuildReport(15, 2);
        Check(BitConverter.ToString(p) == "08-0F-00-00-00-01-02-00-00-00-00-00-00-00-00-00-3B", "profil 3 paketi siteyle ayni");
        Check(HidChannel.IsScyrox(@"\\?\hid#vid_3554&pid_f5f7&mi_01#x") && !HidChannel.IsScyrox(@"\\?\hid#vid_046d&pid_c534#x"), "yalniz Scyrox secilir");
        Check(HidChannel.EnumeratePaths().Count > 0, "HID cihazlari listelenir");
        Console.WriteLine("      bagli Scyrox arayuzu: " + HidChannel.EnumeratePaths().FindAll(HidChannel.IsScyrox).Count);

        string dir = Path.Combine(Path.GetTempPath(), "ScyroxProfilTest_" + Guid.NewGuid().ToString("N"));
        try
        {
            string file = Path.Combine(dir, "ayarlar.txt");
            Settings s = new Settings(file);
            s.Games.Add(new GameRule { Exe = "cs2.exe", Profile = 2 });
            s.Games.Add(new GameRule { Exe = "Türkçe Oyun.exe", Profile = 0 });
            s.Names[1] = "Nişan & Test=1|a"; s.Save(); s.DesktopProfile = 2; s.ShowOsd = false; s.DefaultProfile = 3; s.KeepWhileRunning = true; s.Save();
            Settings l = Settings.Load(file);
            Check(l.Games.Count == 2 && l.Games[1].Exe == "Türkçe Oyun.exe" && l.DefaultProfile == 3 && l.KeepWhileRunning && l.Label(1) == "Profil 2 – Nişan & Test=1|a" && l.Label(0) == "Profil 1" && l.DesktopProfile == 2 && !l.ShowOsd, "ayarlar kaydedilir ve okunur");

            FakeMouse m = new FakeMouse();
            bool running = true;
            s.DefaultProfile = -1; s.KeepWhileRunning = false; s.DesktopProfile = -1; s.ShowOsd = true;
            Engine e = null;
            using (MouseWorker w = new MouseWorker(m.Open, 50))
            {
                w.InGame = () => e.ActiveGame != null;
                e = new Engine(s, x => running, w.EnterGame, w.LeaveGame);
                e.Update("explorer.exe");
                e.Update("CS2.EXE");
                Check(Until(() => m.Profile == 2), "oyuna girince profil 3");
                int writes = m.Writes;
                e.Update("cs2.exe"); e.Update(null); Thread.Sleep(100);
                Check(m.Writes == writes && e.ActiveGame == "cs2.exe", "gereksiz yazma yok");
                e.Update("explorer.exe");
                Check(Until(() => m.Profile == 1), "cikinca onceki profile doner");

                e.Update("cs2.exe"); Until(() => m.Profile == 2);
                e.Update("Türkçe Oyun.exe");
                Check(Until(() => m.Profile == 0), "oyundan oyuna gecis");
                w.Manual(3);
                Check(Until(() => m.Profile == 3), "elle degistirme");
                Thread.Sleep(100);
                e.Update("explorer.exe");
                Check(Until(() => m.Profile == 1), "elle degisimden sonra da ilk profile doner");

                m.Online = false;
                e.Update("cs2.exe"); Thread.Sleep(150);
                Check(m.Profile == 1, "mouse uykuda: bekler");
                m.Online = true;
                Check(Until(() => m.Profile == 2), "mouse uyaninca uygulanir");
                m.Present = false; w.DeviceChanged(); Thread.Sleep(100);
                m.Profile = 0; m.Present = true; w.DeviceChanged();
                Check(Until(() => m.Profile == 2), "yeniden takilinca uygulanir");

                s.KeepWhileRunning = true;
                e.Update("explorer.exe"); Thread.Sleep(100);
                Check(m.Profile == 2, "Alt+Tab'da korunur");
                running = false; e.Update("explorer.exe");
                Check(Until(() => m.Profile == 1), "oyun kapaninca doner");
            }

            TestDesktop();
            TestConfig(dir);

            if (args.Length > 0)
            {
                Application.EnableVisualStyles();
                FakeMouse um = new FakeMouse { Profile = 2 };
                using (MainForm f = new MainForm(Settings.Load(file), um.Open, Path.Combine(dir, "yedek")))
                {
                    f.Show();
                    DateTime end = DateTime.Now.AddSeconds(5);
                    Func<Control, bool> connected = null;
                    connected = c => { if (c is Label && c.Text.StartsWith("Bağlı")) return true; foreach (Control k in c.Controls) if (connected(k)) return true; return false; };
                    while (!connected(f) && DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(10); }
                    Check(connected(f), "pencere mouse durumunu gosterir");
                    using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(Point.Empty, f.Size)); b.Save(args[0]); }
                    f.ShowSettingsTab();
                    Func<Control, bool> loaded = null;
                    loaded = c => { if (c is Label && c.Text.StartsWith("Profil 3 ayarları")) return true; foreach (Control k in c.Controls) if (loaded(k)) return true; return false; };
                    end = DateTime.Now.AddSeconds(5);
                    while (!loaded(f) && DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(10); }
                    Check(loaded(f), "ayar sekmesi profili okur");
                    Application.DoEvents();
                    Check(um.FlashWrites == 0, "sadece bakmak mouse'a hicbir sey yazmaz");
                    using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(Point.Empty, f.Size)); b.Save(args[0] + "2.png"); }
                    TestUi(f, um, args[0]);
                    TestNames(f, um, file, args[0]);
                    TestOsd(f, um, args[0]);
                }
            }
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        Console.WriteLine(fail == 0 ? "TUM TESTLER GECTI" : fail + " TEST BASARISIZ");
        return fail;
    }
}
