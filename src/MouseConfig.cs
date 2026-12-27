using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;

namespace ScyroxProfil
{
    /// Etkin profilin mouse hafizasindaki goruntusu (ayarlar 0-255, kisayollar 256-447).
    public class MouseConfig
    {
        public const int Size = 448, KeyCount = 6, MaxStages = 5, MaxDpi = 30000;
        public const int ReportRate = 0, Stages = 2, CurrentDpi = 4, Scan20K = 8, Lod = 10, DpiValue = 12, DpiColor = 44, Keys = 96,
            Debounce = 169, MotionSync = 171, Sleep = 173, Angle = 175, Ripple = 177, Competitive = 181, CompetitiveTime = 183,
            SensorMode = 185, Shortcuts = 256;
        static readonly int[] Pairs = { ReportRate, Scan20K, Lod, Debounce, MotionSync, Sleep, Angle, Ripple, Competitive, CompetitiveTime, SensorMode };

        public byte[] Data;
        public int Profile;
        public DeviceInfo Device;

        public MouseConfig Clone() { return new MouseConfig { Data = (byte[])Data.Clone(), Profile = Profile, Device = Device }; }

        public static byte Checksum(byte[] d, int start, int count)
        {
            int s = 0;
            for (int i = 0; i < count; i++) s += d[start + i];
            return (byte)(85 - s);
        }

        /// Deger + saglama cifti; mouse bu ayari desteklemiyorsa (bos hafiza) -1
        public int Get(int offset) { return (byte)(Data[offset] + Data[offset + 1]) == 85 ? Data[offset] : -1; }
        public void Set(int offset, int value) { Data[offset] = (byte)value; Data[offset + 1] = (byte)(85 - value); }

        // 3950 sensor: 50'lik adimlar. Ust bitler 3. bayttadir; X ve Y ayni yazilir.
        public int GetDpi(int stage)
        {
            int o = DpiValue + stage * 4;
            int v = (Data[o] + ((Data[o + 2] >> 2 & 3) << 8) + 1) * 50;
            return (Data[o + 2] & 1) == 1 ? v * 2 : v;
        }

        public void SetDpi(int stage, int dpi)
        {
            if (dpi < 50 || dpi > MaxDpi || dpi % 50 != 0) throw new ArgumentOutOfRangeException("dpi");
            int o = DpiValue + stage * 4, v = dpi / 50 - 1, hi = v >> 8;
            Data[o] = Data[o + 1] = (byte)v;
            Data[o + 2] = (byte)(hi << 2 | hi << 6);
            Data[o + 3] = Checksum(Data, o, 3);
        }

        public Color GetColor(int stage) { int o = DpiColor + stage * 4; return Color.FromArgb(Data[o], Data[o + 1], Data[o + 2]); }
        public void SetColor(int stage, Color c)
        {
            int o = DpiColor + stage * 4;
            Data[o] = c.R; Data[o + 1] = c.G; Data[o + 2] = c.B;
            Data[o + 3] = Checksum(Data, o, 3);
        }

        // Saniye basina rapor: 1000/deger, 1000 ustu deger*125
        public static int RateToHz(int v) { return v <= 0 ? 0 : v <= 8 ? 1000 / v : v * 125; }
        public static int HzToRate(int hz) { return hz <= 1000 ? 1000 / hz : hz / 125; }

        public KeyAction GetKey(int key)
        {
            int o = Keys + key * 4;
            KeyAction a = new KeyAction { Type = Data[o], P1 = Data[o + 1], P2 = Data[o + 2] };
            if (a.Type == KeyAction.Shortcut)
            {
                int s = Shortcuts + key * 32, n = Data[s];
                if (n >= 2 && n <= 10 && n % 2 == 0)
                {
                    a.Codes = new int[n / 2]; // ilk yarisi basma, ikinci yarisi birakma
                    for (int i = 0; i < a.Codes.Length; i++)
                        a.Codes[i] = (Data[s + 1 + i * 3] & 15) << 16 | Data[s + 3 + i * 3] << 8 | Data[s + 2 + i * 3];
                }
            }
            return a;
        }

        public void SetKey(int key, KeyAction a)
        {
            int o = Keys + key * 4;
            if (a.Codes != null)
            {
                int n = a.Codes.Length, s = Shortcuts + key * 32, p = s;
                if (n < 1 || n > 5) throw new ArgumentException("Kisayol 1-5 tus olmali");
                Data[p++] = (byte)(n * 2);
                for (int i = 0; i < n * 2; i++)
                {
                    int c = a.Codes[i < n ? i : 2 * n - 1 - i];
                    Data[p++] = (byte)(c >> 16 | (i < n ? 0x80 : 0x40));
                    Data[p++] = (byte)c;
                    Data[p++] = (byte)(c >> 8);
                }
                Data[p] = Checksum(Data, s, p - s);
            }
            Data[o] = a.Type; Data[o + 1] = a.P1; Data[o + 2] = a.P2;
            Data[o + 3] = Checksum(Data, o, 3);
        }

        public string Validate()
        {
            for (int i = 0; i < KeyCount; i++)
                if (Data[Keys + i * 4] == 1 && Data[Keys + i * 4 + 1] == 1) return null;
            return "En az bir tuş \"Sol tık\" olarak kalmalı.";
        }

        /// Yazma sirasi onemli: kisayol icerigi, onu kullanan tustan once; etkin kademe en son.
        List<int[]> Entries()
        {
            List<int[]> e = new List<int[]>();
            for (int k = 0; k < KeyCount; k++)
            {
                int s = Shortcuts + k * 32;
                if (Data[s] >= 2 && Data[s] <= 10) e.Add(new[] { s, Data[s] * 3 + 2 });
            }
            foreach (int p in Pairs) e.Add(new[] { p, 2 });
            for (int i = 0; i < 8; i++) { e.Add(new[] { DpiValue + i * 4, 4 }); e.Add(new[] { DpiColor + i * 4, 4 }); }
            for (int k = 0; k < KeyCount; k++) e.Add(new[] { Keys + k * 4, 4 });
            e.Add(new[] { Stages, 2 });
            e.Add(new[] { CurrentDpi, 2 });
            return e;
        }

        public List<int[]> ChangesFrom(MouseConfig original)
        {
            return Entries().FindAll(e =>
            {
                for (int i = 0; i < e[1]; i++) if (Data[e[0] + i] != original.Data[e[0] + i]) return true;
                return false;
            });
        }

        public static MouseConfig Read(MouseProtocol m)
        {
            MouseConfig c = new MouseConfig { Device = m.GetInfo(), Profile = m.GetProfile() };
            if (c.Device == null || c.Profile < 0) throw new IOException("Mouse bilgisi okunamadı.");
            c.Data = m.ReadFlash(0, Size);
            if (m.GetProfile() != c.Profile) throw new IOException("Okurken profil değişti, yeniden deneyin.");
            return c;
        }

        /// Yalnizca degisen ayarlari yazar ve her birini geri okuyarak dogrular.
        public void WriteChanges(MouseProtocol m, MouseConfig original)
        {
            if (!Device.SettingsSupported) throw new IOException("Bu modelin ayarları desteklenmiyor.");
            string error = Validate();
            if (error != null) throw new IOException(error);
            DeviceInfo now = m.GetInfo();
            if (now == null || now.Cid != Device.Cid || now.Mid != Device.Mid) throw new IOException("Bağlı mouse değişmiş, ayarları yenileyin.");
            if (m.GetProfile() != Profile) throw new IOException("Etkin profil değişmiş; hiçbir şey yazılmadı.");
            foreach (int[] e in ChangesFrom(original))
            {
                byte[] part = new byte[e[1]];
                Array.Copy(Data, e[0], part, 0, part.Length);
                m.WriteFlashVerified(e[0], part);
            }
        }
    }

    public class DeviceInfo
    {
        public int Cid, Mid, Type;
        public bool Wired { get { return Type == 2 || Type == 3; } }
        public int MaxHz { get { return Type == 1 ? 4000 : Type == 4 ? 2000 : Type == 3 || Type == 5 ? 8000 : 1000; } }
        /// Yalnizca 3950 sensorlu modeller (cfg.json). 3955'lerin DPI bicimi farkli, denenmedi.
        public bool SettingsSupported { get { return Cid == 62 && Array.IndexOf(new[] { 1, 10, 11, 2, 12, 13 }, Mid) >= 0; } }
    }

    /// Dort profilin tam yedegi (makrolar dahil).
    public class Backup
    {
        public const int Length = 3072;
        public int Cid, Mid;
        public byte[][] Profiles = new byte[4][];

        public static Backup Take(MouseProtocol m)
        {
            DeviceInfo d = m.GetInfo();
            if (d == null) throw new IOException("Mouse bilgisi okunamadı.");
            Backup b = new Backup { Cid = d.Cid, Mid = d.Mid };
            ForEachProfile(m, p => b.Profiles[p] = m.ReadFlash(0, Length));
            return b;
        }

        public void Restore(MouseProtocol m)
        {
            DeviceInfo d = m.GetInfo();
            if (d == null || d.Cid != Cid || d.Mid != Mid) throw new IOException("Bu yedek başka bir mouse modeline ait.");
            ForEachProfile(m, p =>
            {
                byte[] now = m.ReadFlash(0, Length);
                for (int o = 0; o < Length; o += 10)
                {
                    byte[] part = new byte[Math.Min(10, Length - o)];
                    Array.Copy(Profiles[p], o, part, 0, part.Length);
                    for (int i = 0; i < part.Length; i++)
                        if (now[o + i] != part[i]) { m.WriteFlashVerified(o, part); break; }
                }
            });
        }

        static void ForEachProfile(MouseProtocol m, Action<int> work)
        {
            int first = m.GetProfile();
            if (first < 0) throw new IOException("Profil okunamadı.");
            try
            {
                for (int p = 0; p < 4; p++)
                {
                    if (!m.SetProfile(p)) throw new IOException("Profil " + (p + 1) + " açılamadı.");
                    work(p);
                    if (m.GetProfile() != p) throw new IOException("İşlem sırasında profil değişti, yeniden deneyin.");
                }
            }
            finally { m.SetProfile(first); }
        }

        public void Save(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            List<string> l = new List<string> { "ScyroxProfil yedek 1", Cid + " " + Mid };
            foreach (byte[] p in Profiles) l.Add(Convert.ToBase64String(p));
            File.WriteAllLines(file + ".tmp", l.ToArray(), Encoding.ASCII);
            File.Move(file + ".tmp", file);
        }

        public static Backup Load(string file)
        {
            string[] l = File.ReadAllLines(file);
            try
            {
                if (l[0] != "ScyroxProfil yedek 1") throw new FormatException();
                string[] id = l[1].Split(' ');
                Backup b = new Backup { Cid = int.Parse(id[0]), Mid = int.Parse(id[1]) };
                for (int p = 0; p < 4; p++)
                {
                    b.Profiles[p] = Convert.FromBase64String(l[2 + p]);
                    if (b.Profiles[p].Length != Length) throw new FormatException();
                }
                return b;
            }
            catch (FormatException) { throw new IOException("Bu dosya geçerli bir yedek değil."); }
            catch (IndexOutOfRangeException) { throw new IOException("Yedek dosyası eksik."); }
        }
    }

    /// Bir mouse tusunun gorevi
    public class KeyAction
    {
        public const byte Fire = 4, Shortcut = 5, Macro = 6;
        public string Text;
        public byte Type, P1, P2;
        /// Kisayol tuslari: tur<<16 | kod (tur 0 = Ctrl/Shift/Alt/Win, 1 = tus, 2 = medya)
        public int[] Codes;

        public override string ToString() { return Text ?? Describe(); }

        public bool Same(KeyAction o)
        {
            if (Type != o.Type) return false;
            if (Type != Shortcut) return P1 == o.P1 && P2 == o.P2;
            if (Codes == null || o.Codes == null || Codes.Length != o.Codes.Length) return false;
            for (int i = 0; i < Codes.Length; i++) if (Codes[i] != o.Codes[i]) return false;
            return true;
        }

        string Describe()
        {
            if (Type == Fire) return "Ateş tuşu (" + (P2 == 0 ? "basılı tuttukça" : P2 + " kez") + ", aralık " + P1 + ")";
            if (Type == Macro) return "Makro (siteden ayarlanmış)";
            if (Type == Shortcut && Codes != null)
            {
                List<string> n = new List<string>();
                foreach (int c in Codes) n.Add(HidKeys.Name(c));
                return "Kısayol: " + string.Join(" + ", n.ToArray());
            }
            return string.Format("Bilinmeyen görev ({0:X2} {1:X2} {2:X2})", Type, P1, P2);
        }

        static KeyAction Simple(string text, byte type, byte p1) { return new KeyAction { Text = text, Type = type, P1 = p1 }; }
        static KeyAction Keys(string text, params int[] codes) { return new KeyAction { Text = text, Type = Shortcut, Codes = codes }; }
        static KeyAction Media(string text, int code) { return Keys(text, 2 << 16 | code); }
        const int Ctrl = 1, Shift = 2, Alt = 4, Win = 8, K = 1 << 16;

        public static List<KeyAction> Presets()
        {
            return new List<KeyAction> {
                Simple("Sol tık", 1, 1), Simple("Sağ tık", 1, 2), Simple("Tekerlek tıkı", 1, 4), Simple("Geri", 1, 8), Simple("İleri", 1, 16),
                Simple("DPI döngüsü", 2, 1), Simple("DPI +", 2, 2), Simple("DPI −", 2, 3),
                Simple("Polling rate değiştir", 7, 0), Simple("Devre dışı", 0, 0),
                Simple("Yukarı kaydır", 11, 1), Simple("Aşağı kaydır", 11, 2), Simple("Sola kaydır", 3, 1), Simple("Sağa kaydır", 3, 2),
                Media("Medya: Oynat / Duraklat", 0xCD), Media("Medya: Sonraki parça", 0xB5), Media("Medya: Önceki parça", 0xB6),
                Media("Medya: Durdur", 0xB7), Media("Medya: Sessiz", 0xE2), Media("Medya: Ses +", 0xE9), Media("Medya: Ses −", 0xEA),
                Media("Medya: Oynatıcıyı aç", 0x183), Media("Aç: E-posta", 0x18A), Media("Aç: Hesap makinesi", 0x192),
                Media("Aç: Bilgisayarım", 0x194), Media("Web: Ana sayfa", 0x223), Media("Web: Ara", 0x221), Media("Web: İleri", 0x225),
                Media("Web: Geri", 0x224), Media("Web: Durdur", 0x226), Media("Web: Yenile", 0x227), Media("Web: Sık kullanılanlar", 0x22A),
                Keys("Kes (Ctrl+X)", Ctrl, K | 27), Keys("Kopyala (Ctrl+C)", Ctrl, K | 6), Keys("Yapıştır (Ctrl+V)", Ctrl, K | 25),
                Keys("Geri al (Ctrl+Z)", Ctrl, K | 29), Keys("Yeni sekme (Ctrl+T)", Ctrl, K | 23),
                Keys("Yakınlaştır", Ctrl, K | 87), Keys("Uzaklaştır", Ctrl, K | 86),
                Keys("Ekran görüntüsü (Win+Shift+S)", Win, Shift, K | 22), Keys("Masaüstünü göster (Win+D)", Win, K | 7),
                Keys("Görev görünümü (Win+Tab)", Win, K | 43), Keys("Pencereyi kapat (Alt+F4)", Alt, K | 61),
                Keys("Pencereyi büyüt (Win+↑)", Win, K | 82), Keys("Pencereyi küçült (Win+↓)", Win, K | 81),
                Keys("Bilgisayarı kilitle (Win+L)", Win, K | 15), Keys("Sesle yazma (Win+H)", Win, K | 11)
            };
        }
    }

    /// Klavyedeki fiziksel tus (tarama kodu) <-> HID kodu; boylece Turkce klavyede de dogru tus yazilir.
    public static class HidKeys
    {
        static readonly Dictionary<int, int> scanToHid = new Dictionary<int, int>();

        static HidKeys()
        {
            int[] a = {
                1,41, 2,30, 3,31, 4,32, 5,33, 6,34, 7,35, 8,36, 9,37, 10,38, 11,39, 12,45, 13,46, 14,42, 15,43,
                16,20, 17,26, 18,8, 19,21, 20,23, 21,28, 22,24, 23,12, 24,18, 25,19, 26,47, 27,48, 28,40,
                30,4, 31,22, 32,7, 33,9, 34,10, 35,11, 36,13, 37,14, 38,15, 39,51, 40,52, 41,53, 43,49,
                44,29, 45,27, 46,6, 47,25, 48,5, 49,17, 50,16, 51,54, 52,55, 53,56, 55,85, 57,44, 58,57,
                59,58, 60,59, 61,60, 62,61, 63,62, 64,63, 65,64, 66,65, 67,66, 68,67, 70,71,
                71,95, 72,96, 73,97, 74,86, 75,92, 76,93, 77,94, 78,87, 79,89, 80,90, 81,91, 82,98, 83,99, 86,100, 87,68, 88,69,
                // 256+ = genisletilmis tuslar
                256+28,88, 256+53,84, 256+71,74, 256+72,82, 256+73,75, 256+75,80, 256+77,79, 256+79,77, 256+80,81, 256+81,78,
                256+82,73, 256+83,76, 256+93,101, 256+69,83 };
            for (int i = 0; i < a.Length; i += 2) scanToHid[a[i]] = a[i + 1];
        }

        /// Windows tus mesajindaki lParam'dan; taninmiyorsa 0
        public static int FromLParam(long l)
        {
            int hid;
            return scanToHid.TryGetValue((int)(l >> 16 & 0x1FF), out hid) ? hid : 0;
        }

        public static string Name(int code)
        {
            int type = code >> 16, v = code & 0xFFFF;
            if (type == 0)
            {
                string[] mods = { "Ctrl", "Shift", "Alt", "Win", "Sağ Ctrl", "Sağ Shift", "AltGr", "Sağ Win" };
                for (int i = 0; i < 8; i++) if (v == 1 << i) return mods[i];
            }
            if (type == 1)
                foreach (KeyValuePair<int, int> kv in scanToHid)
                    if (kv.Value == v)
                    {
                        StringBuilder sb = new StringBuilder(64);
                        if (GetKeyNameText(kv.Key << 16, sb, sb.Capacity) > 0) return sb.ToString();
                    }
            return "0x" + v.ToString("X");
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "GetKeyNameTextW")]
        static extern int GetKeyNameText(int lParam, StringBuilder s, int n);
    }
}
