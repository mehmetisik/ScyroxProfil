using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ScyroxProfil
{
    public class GameRule
    {
        public string Exe;   // ornek: cs2.exe
        public int Profile;  // 0-3
    }

    public class Settings
    {
        public List<GameRule> Games = new List<GameRule>();
        public int DefaultProfile = -1;      // -1 = oyundan onceki profil
        public int DesktopProfile = -1;      // masaustune gelince; -1 = degistirme
        public bool ShowOsd = true;          // profil degisince sag ustte goster
        public bool KeepWhileRunning;        // Alt+Tab'da profili koru
        /// Kullanicinin verdigi isimler; bos olabilir
        public string[] Names = { "", "", "", "" };
        public const int MaxName = 20;
        readonly string path;

        public static string CleanName(string s)
        {
            s = (s ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
            return s.Length > MaxName ? s.Substring(0, MaxName).Trim() : s;
        }

        /// "Profil 2" ya da "Profil 2 – Valorant"
        public string Label(int profile) { return "Profil " + (profile + 1) + (Names[profile] == "" ? "" : " – " + Names[profile]); }

        public Settings(string file) { path = file; }

        public static Settings Load(string file)
        {
            Settings s = new Settings(file);
            if (!File.Exists(file)) return s;
            foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
            {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string key = line.Substring(0, eq).Trim(), val = line.Substring(eq + 1).Trim();
                int n;
                if (key == "varsayilan" && int.TryParse(val, out n) && n >= -1 && n <= 3) s.DefaultProfile = n;
                else if (key == "masaustu" && int.TryParse(val, out n) && n >= -1 && n <= 3) s.DesktopProfile = n;
                else if (key == "bildirim") s.ShowOsd = val != "0";
                else if (key == "koru") s.KeepWhileRunning = val == "1";
                else if (key == "isim")
                {
                    int bar = val.IndexOf('|');
                    if (bar > 0 && int.TryParse(val.Substring(0, bar), out n) && n >= 0 && n <= 3) s.Names[n] = CleanName(val.Substring(bar + 1));
                }
                else if (key == "oyun")
                {
                    int bar = val.IndexOf('|');
                    if (bar > 0 && int.TryParse(val.Substring(0, bar), out n) && n >= 0 && n <= 3)
                        s.Games.Add(new GameRule { Profile = n, Exe = val.Substring(bar + 1) });
                }
            }
            return s;
        }

        public void Save()
        {
            List<string> l = new List<string>();
            l.Add("varsayilan=" + DefaultProfile);
            l.Add("masaustu=" + DesktopProfile);
            l.Add("bildirim=" + (ShowOsd ? "1" : "0"));
            l.Add("koru=" + (KeepWhileRunning ? "1" : "0"));
            for (int i = 0; i < 4; i++) if (Names[i] != "") l.Add("isim=" + i + "|" + Names[i]);
            foreach (GameRule g in Games) l.Add("oyun=" + g.Profile + "|" + g.Exe);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            File.WriteAllLines(tmp, l.ToArray(), Encoding.UTF8);
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        }

        public GameRule Find(string exe)
        {
            foreach (GameRule g in Games)
                if (string.Equals(g.Exe, exe, StringComparison.OrdinalIgnoreCase)) return g;
            return null;
        }
    }

    /// On plandaki programa gore ne yapilacagina karar verir.
    public class Engine
    {
        readonly Settings settings;
        readonly Func<string, bool> isRunning;
        readonly Action<int> enter, leave;
        /// CurrentExe masaustu icin bunu dondurur (dosya adi olamaz, oyunla karismaz)
        public const string Desktop = "<masaustu>";
        string activeExe;
        bool onDesktop;
        int activeProfile;

        public Engine(Settings s, Func<string, bool> running, Action<int> enterGame, Action<int> leaveGame)
        {
            settings = s; isRunning = running; enter = enterGame; leave = leaveGame;
        }

        public string ActiveGame { get { return activeExe; } }

        public void Update(string foregroundExe)
        {
            if (string.IsNullOrEmpty(foregroundExe)) return; // pencere gecisi ani
            bool arrived = foregroundExe == Desktop && !onDesktop;
            onDesktop = foregroundExe == Desktop;
            GameRule rule = settings.Find(foregroundExe);
            if (rule == null && activeExe != null && settings.KeepWhileRunning && isRunning(activeExe))
                rule = settings.Find(activeExe);
            if (rule != null)
            {
                if (activeExe != null && activeProfile == rule.Profile) { activeExe = rule.Exe; return; }
                activeExe = rule.Exe;
                activeProfile = rule.Profile;
                enter(rule.Profile);
            }
            else if (onDesktop && settings.DesktopProfile >= 0)
            {
                // Yalnizca masaustune ilk gelindiginde; orada elle secilen profille cekismez
                if (!arrived && activeExe == null) return;
                activeExe = null;
                leave(settings.DesktopProfile);
            }
            else Leave();
        }

        public void Stop() { onDesktop = false; Leave(); }

        void Leave()
        {
            if (activeExe == null) return;
            activeExe = null;
            leave(settings.DefaultProfile);
        }
    }

    /// Windows'un pencere degisti bildirimini dinler; oyuna dokunmaz, surekli tarama yapmaz.
    public sealed class ForegroundWatcher : IDisposable
    {
        readonly WinEventProc proc;
        readonly IntPtr hook;

        public ForegroundWatcher(Action changed)
        {
            proc = delegate { changed(); };
            hook = SetWinEventHook(3, 3, IntPtr.Zero, proc, 0, 0, 0);
        }

        public void Dispose() { UnhookWinEvent(hook); }

        public static string CurrentExe()
        {
            int pid;
            IntPtr w = GetForegroundWindow();
            if (w == IntPtr.Zero || GetWindowThreadProcessId(w, out pid) == 0) return null;
            StringBuilder cls = new StringBuilder(64);
            GetClassName(w, cls, cls.Capacity);
            string c = cls.ToString();
            if (c == "Progman" || c == "WorkerW" || (c == "Shell_TrayWnd" && NoOpenWindow())) return Engine.Desktop;
            IntPtr h = OpenProcess(0x1000, false, pid);
            if (h != IntPtr.Zero)
            {
                try
                {
                    StringBuilder sb = new StringBuilder(1024);
                    int n = sb.Capacity;
                    if (QueryFullProcessImageName(h, 0, sb, ref n)) return Path.GetFileName(sb.ToString());
                }
                finally { CloseHandle(h); }
            }
            // Bazi hile korumali oyunlar yolu gizler; ad yine okunabilir
            try { using (Process p = Process.GetProcessById(pid)) return p.ProcessName + ".exe"; }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        /// Son pencere kuculunce Windows odagi gorev cubuguna verebilir; acik pencere yoksa masaustundeyiz
        static bool NoOpenWindow()
        {
            bool found = false;
            EnumWindows((w, l) =>
            {
                if (!IsWindowVisible(w) || IsIconic(w) || GetWindowTextLength(w) == 0) return true;
                if ((GetWindowLong(w, -20) & (0x80 | 0x08000000)) != 0) return true; // arac pencereleri, ekran ustu kutular
                int cloaked;
                if (DwmGetWindowAttribute(w, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                StringBuilder sb = new StringBuilder(64);
                GetClassName(w, sb, sb.Capacity);
                if (sb.ToString() == "Progman" || sb.ToString() == "WorkerW") return true;
                found = true;
                return false;
            }, IntPtr.Zero);
            return !found;
        }

        public static bool IsRunning(string exe)
        {
            Process[] all = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe));
            foreach (Process p in all) p.Dispose();
            return all.Length > 0;
        }

        delegate bool EnumProc(IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
        [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr w);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr w, int i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr w, StringBuilder s, int n);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w, int a, out int v, int size);
        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")]
        static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc p, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr w, out int pid);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
        static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int n);
    }
}
