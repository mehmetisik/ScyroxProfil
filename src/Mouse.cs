using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace ScyroxProfil
{
    /// 17 baytlik HID raporu gonderip alan kanal (testte sahtesi kullanilir).
    public interface IChannel : IDisposable
    {
        void Write(byte[] report);
        /// Sure dolarsa null doner.
        byte[] Read(int timeoutMs);
    }

    /// scyrox.net sitesinin kullandigi protokol. Ayrinti: AGENTS.md
    public class MouseProtocol
    {
        public const int ReportId = 8;
        public const int ReportLength = 17;
        const byte CmdHello = 1, CmdOnline = 3, CmdBattery = 4, CmdWrite = 7, CmdRead = 8, CmdGetProfile = 14, CmdSetProfile = 15;
        readonly IChannel ch;

        public MouseProtocol(IChannel channel) { ch = channel; }

        public static byte[] BuildReport(byte cmd, params byte[] data) { return BuildReport(cmd, 0, data.Length, data); }

        public static byte[] BuildReport(byte cmd, int address, int length, byte[] data)
        {
            byte[] r = new byte[ReportLength];
            r[0] = ReportId;
            r[1] = cmd;
            r[3] = (byte)(address >> 8);
            r[4] = (byte)address;
            r[5] = (byte)length;
            Array.Copy(data, 0, r, 6, data.Length);
            int sum = 0;
            for (int i = 0; i < ReportLength - 1; i++) sum += r[i];
            r[ReportLength - 1] = (byte)(85 - sum);
            return r;
        }

        /// Cevabin yuk kismini (rapor numarasi haric) dondurur; cevap yoksa ya da cihaz reddettiyse null.
        byte[] Send(byte cmd, params byte[] data) { return Exchange(BuildReport(cmd, data)); }

        byte[] Exchange(byte[] req)
        {
            byte cmd = req[1];
            for (int attempt = 0; attempt < 3; attempt++)
            {
                ch.Write(req);
                int end = Environment.TickCount + 250;
                int left;
                while ((left = end - Environment.TickCount) > 0)
                {
                    byte[] resp = ch.Read(left);
                    if (resp == null) break;
                    if (resp.Length < ReportLength || resp[0] != ReportId || resp[1] != cmd || resp[3] != req[3] || resp[4] != req[4]) continue;
                    if (resp[2] == 1) return null;
                    byte[] payload = new byte[ReportLength - 1];
                    Array.Copy(resp, 1, payload, 0, payload.Length);
                    return payload;
                }
            }
            return null;
        }

        public byte[] ReadFlash(int address, int length)
        {
            byte[] all = new byte[length];
            for (int o = 0; o < length; o += 10)
            {
                int n = Math.Min(10, length - o);
                byte[] r = Exchange(BuildReport(CmdRead, address + o, n, new byte[0]));
                if (r == null || (r[4] & 15) != n) throw new IOException("Mouse hafızası okunamadı.");
                Array.Copy(r, 5, all, o, n);
            }
            return all;
        }

        /// Yazar, geri okur; tutmuyorsa hata verir
        public void WriteFlashVerified(int address, byte[] data)
        {
            if (address < 0 || address + data.Length > Backup.Length) throw new ArgumentOutOfRangeException("address");
            for (int o = 0; o < data.Length; o += 10)
            {
                byte[] part = new byte[Math.Min(10, data.Length - o)];
                Array.Copy(data, o, part, 0, part.Length);
                if (Exchange(BuildReport(CmdWrite, address + o, part.Length, part)) == null) throw new IOException("Mouse yazma komutuna cevap vermedi.");
            }
            byte[] back = ReadFlash(address, data.Length);
            for (int i = 0; i < data.Length; i++)
                if (back[i] != data[i]) throw new IOException("Yazılan ayar doğrulanamadı (adres " + address + ").");
        }

        public void Hello() { GetInfo(); }

        public DeviceInfo GetInfo()
        {
            byte[] d = new byte[8];
            byte[] rnd = Guid.NewGuid().ToByteArray();
            Array.Copy(rnd, d, 4);
            byte[] r = Send(CmdHello, d);
            return r == null ? null : new DeviceInfo { Cid = r[9], Mid = r[10], Type = r[11] };
        }

        public bool IsOnline()
        {
            byte[] r = Send(CmdOnline);
            return r != null && r[5] == 1;
        }

        /// 0-3, okunamazsa -1
        public int GetProfile()
        {
            byte[] r = Send(CmdGetProfile);
            return r == null || r[5] > 3 ? -1 : r[5];
        }

        /// Degistirir ve geri okuyarak dogrular. Zaten o profildeyse yazmaz.
        public bool SetProfile(int profile)
        {
            if (profile < 0 || profile > 3) throw new ArgumentOutOfRangeException("profile");
            if (GetProfile() == profile) return true;
            Send(CmdSetProfile, (byte)profile);
            for (int i = 0; i < 5; i++)
            {
                if (GetProfile() == profile) return true;
                Thread.Sleep(50);
            }
            return false;
        }

        public bool GetBattery(out int level, out bool charging)
        {
            byte[] r = Send(CmdBattery);
            level = r == null ? -1 : r[5];
            charging = r != null && r[6] == 1;
            return r != null && level <= 100;
        }
    }

    public sealed class HidChannel : IChannel
    {
        readonly FileStream fs;
        Task<int> pending;
        byte[] buffer;

        HidChannel(SafeFileHandle h) { fs = new FileStream(h, FileAccess.ReadWrite, MouseProtocol.ReportLength, true); }

        public void Write(byte[] report)
        {
            Task t = fs.WriteAsync(report, 0, report.Length);
            if (!t.Wait(500)) throw new IOException("Mouse yazma zaman asimi");
        }

        public byte[] Read(int timeoutMs)
        {
            if (pending == null)
            {
                buffer = new byte[MouseProtocol.ReportLength];
                pending = fs.ReadAsync(buffer, 0, buffer.Length);
            }
            if (!pending.Wait(timeoutMs)) return null;
            int n = pending.Result;
            pending = null;
            if (n <= 0) throw new IOException("Mouse baglantisi koptu");
            return buffer;
        }

        public void Dispose()
        {
            if (pending != null) pending.ContinueWith(t => { var ignored = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            try { fs.Dispose(); } catch (IOException) { }
        }

        // Siteye ait cfg.json'daki Scyrox kimlikleri
        const ushort Vid = 0x3554;
        static readonly ushort[] Pids = { 0xF5F4, 0xF5F7, 0xF517, 0xF5F6, 0xF515 };

        public static List<IChannel> OpenAll()
        {
            List<IChannel> result = new List<IChannel>();
            foreach (string path in EnumeratePaths())
            {
                if (!IsScyrox(path)) continue;
                SafeFileHandle h = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
                if (h.IsInvalid) { h.Dispose(); continue; }
                if (IsConfigInterface(h)) result.Add(new HidChannel(h));
                else h.Dispose();
            }
            return result;
        }

        public static bool IsScyrox(string path)
        {
            string p = path.ToLowerInvariant();
            foreach (ushort pid in Pids)
                if (p.Contains(string.Format("vid_{0:x4}&pid_{1:x4}", Vid, pid))) return true;
            return false;
        }

        static bool IsConfigInterface(SafeFileHandle h)
        {
            IntPtr pre;
            if (!HidD_GetPreparsedData(h, out pre)) return false;
            try
            {
                HIDP_CAPS caps;
                if (HidP_GetCaps(pre, out caps) != HIDP_SUCCESS) return false;
                if (caps.OutputReportByteLength != MouseProtocol.ReportLength || caps.InputReportByteLength != MouseProtocol.ReportLength) return false;
                return HasOutputReport(pre, caps);
            }
            finally { HidD_FreePreparsedData(pre); }
        }

        // HIDP_VALUE_CAPS ve HIDP_BUTTON_CAPS 72 bayttir; ReportID ikisinde de 2. bayttadir.
        static bool HasOutputReport(IntPtr pre, HIDP_CAPS caps)
        {
            ushort n = caps.NumberOutputValueCaps;
            if (n > 0)
            {
                byte[] b = new byte[72 * n];
                if (HidP_GetValueCaps(1, b, ref n, pre) == HIDP_SUCCESS)
                    for (int i = 0; i < n; i++) if (b[i * 72 + 2] == MouseProtocol.ReportId) return true;
            }
            n = caps.NumberOutputButtonCaps;
            if (n > 0)
            {
                byte[] b = new byte[72 * n];
                if (HidP_GetButtonCaps(1, b, ref n, pre) == HIDP_SUCCESS)
                    for (int i = 0; i < n; i++) if (b[i * 72 + 2] == MouseProtocol.ReportId) return true;
            }
            return false;
        }

        public static List<string> EnumeratePaths()
        {
            List<string> paths = new List<string>();
            Guid g;
            HidD_GetHidGuid(out g);
            IntPtr set = SetupDiGetClassDevs(ref g, null, IntPtr.Zero, 0x12);
            if (set == new IntPtr(-1)) return paths;
            try
            {
                SP_DEVICE_INTERFACE_DATA d = new SP_DEVICE_INTERFACE_DATA();
                d.cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
                for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d); i++)
                {
                    int size;
                    SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out size, IntPtr.Zero);
                    if (size <= 0) continue;
                    IntPtr mem = Marshal.AllocHGlobal(size);
                    try
                    {
                        Marshal.WriteInt32(mem, IntPtr.Size == 8 ? 8 : 6);
                        if (SetupDiGetDeviceInterfaceDetail(set, ref d, mem, size, out size, IntPtr.Zero))
                            paths.Add(Marshal.PtrToStringUni(new IntPtr(mem.ToInt64() + 4)));
                    }
                    finally { Marshal.FreeHGlobal(mem); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return paths;
        }

        const int HIDP_SUCCESS = 0x00110000;

        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid guid; public int flags; public IntPtr reserved; }

        [StructLayout(LayoutKind.Sequential)]
        struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices,
                NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices,
                NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
        }

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out HIDP_CAPS c);
        [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, byte[] caps, ref ushort n, IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetButtonCaps(int type, byte[] caps, ref ushort n, IntPtr p);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetClassDevsW")]
        static extern IntPtr SetupDiGetClassDevs(ref Guid g, string e, IntPtr hwnd, int flags);
        [DllImport("setupapi.dll")]
        static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid g, int i, ref SP_DEVICE_INTERFACE_DATA d);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetDeviceInterfaceDetailW")]
        static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, int size, out int need, IntPtr info);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateFileW", SetLastError = true)]
        static extern SafeFileHandle CreateFile(string n, uint access, int share, IntPtr sec, int disp, int flags, IntPtr t);
    }

    public class MouseStatus
    {
        public bool Found, Online, Charging;
        public int Profile = -1, Battery = -1;
    }

    /// Mouse ile tek bir arka plan is parcaciginda konusur; uygulama donmaz.
    public sealed class MouseWorker : IDisposable
    {
        class Request { public int Profile; public bool Game; }
        class Job { public Action<MouseProtocol> Work; public Action<Exception> Done; public bool Finished; }

        public event Action<MouseStatus> StatusChanged;
        readonly Func<List<IChannel>> open;
        readonly object gate = new object();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly Thread thread;
        readonly int retryMs;
        readonly Queue<Job> jobs = new Queue<Job>();
        Request pending, lastGame;
        bool refresh, stop;
        int saved = -1;

        public MouseWorker(Func<List<IChannel>> openChannels, int retryMs)
        {
            open = openChannels;
            this.retryMs = retryMs;
            thread = new Thread(Loop);
            thread.IsBackground = true;
            thread.Start();
        }

        /// Oyun kurali: profile 0-3
        public void EnterGame(int profile) { Submit(new Request { Profile = profile, Game = true }, true); }
        /// Oyundan cikis: profile 0-3, ya da -1 = oyundan onceki profil
        public void LeaveGame(int profile) { Submit(new Request { Profile = profile }, true); }
        public void Manual(int profile) { Submit(new Request { Profile = profile }, true); }

        void Submit(Request r, bool setLast)
        {
            lock (gate) { pending = r; if (setLast) lastGame = r.Game ? r : null; }
            wake.Set();
        }

        /// Isi mouse is parcaciginda bir kez calistirir; hata varsa done(hata)
        public void Run(Action<MouseProtocol> work, Action<Exception> done)
        {
            lock (gate) jobs.Enqueue(new Job { Work = work, Done = done });
            wake.Set();
        }

        public void Refresh() { lock (gate) refresh = true; wake.Set(); }

        /// USB takildi/cikarildi: oyundaysak profili yeniden uygula
        public void DeviceChanged()
        {
            lock (gate) { if (pending == null) pending = lastGame; refresh = true; }
            wake.Set();
        }

        void Loop()
        {
            int wait = Timeout.Infinite;
            while (true)
            {
                wake.WaitOne(wait);
                Request r; bool doRefresh; Job job;
                lock (gate)
                {
                    if (stop) return;
                    r = pending; doRefresh = refresh; refresh = false;
                    job = jobs.Count > 0 ? jobs.Dequeue() : null;
                }
                if (r == null && !doRefresh && job == null) { wait = Timeout.Infinite; continue; }

                MouseStatus st = new MouseStatus();
                bool done = false;
                try { done = Process(r, st, job); }
                catch (Exception) { st = new MouseStatus(); } // mouse islem sirasinda cikarildi/uyudu: tekrar denenir
                if (job != null && !job.Finished) job.Done(new IOException("Mouse bulunamadı veya uykuda."));
                bool more, moreJobs;
                lock (gate)
                {
                    moreJobs = jobs.Count > 0;
                    if (done && pending == r) pending = null;
                    more = pending != null;
                }
                wait = moreJobs ? 0 : more ? retryMs : Timeout.Infinite;
                Action<MouseStatus> ev = StatusChanged;
                if (ev != null) ev(st);
            }
        }

        bool Process(Request r, MouseStatus st, Job job)
        {
            List<IChannel> all = open();
            try
            {
                st.Found = all.Count > 0;
                // Hem kablo hem alici takiliysa acik (online) olan mouse secilir
                foreach (IChannel c in all)
                {
                    MouseProtocol m = new MouseProtocol(c);
                    try { m.Hello(); if (!m.IsOnline()) continue; }
                    catch (Exception) { continue; }
                    st.Online = true;
                    int current = m.GetProfile();
                    bool ok = true;
                    if (r != null && current < 0) ok = false;
                    else if (r != null)
                    {
                        int target = r.Profile;
                        if (r.Game) { if (saved < 0) saved = current; }
                        else if (target < 0) target = saved;
                        if (target >= 0)
                        {
                            ok = m.SetProfile(target);
                            current = m.GetProfile();
                        }
                        if (ok && !r.Game && (r.Profile < 0 || !InGame())) saved = -1;
                    }
                    if (job != null)
                    {
                        Exception error = null;
                        try { job.Work(m); } catch (Exception e) { error = e; }
                        job.Finished = true;
                        job.Done(error);
                        current = m.GetProfile();
                    }
                    st.Profile = current;
                    m.GetBattery(out st.Battery, out st.Charging);
                    return ok;
                }
                // Geri donulecek kayitli profil yoksa beklemeye gerek yok
                return r == null || (r.Profile < 0 && saved < 0);
            }
            finally { foreach (IChannel c in all) c.Dispose(); }
        }

        /// Elle degisiklik oyun sirasinda yapildiysa geri donulecek profil unutulmaz
        public Func<bool> InGame = () => false;

        public void Dispose()
        {
            lock (gate) stop = true;
            wake.Set();
            thread.Join(2000);
        }
    }
}
