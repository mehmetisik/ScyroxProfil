using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ScyroxProfil
{
    /// Profil degisince sag ustte kisa sure gorunen kutu (Ses Merkezi'ndekiyle ayni tarz).
    /// Odagi almaz, tiklamalar arkadaki pencereye gecer.
    public class Osd : Form
    {
        readonly Timer timer = new Timer { Interval = 40 };
        readonly Font small = new Font("Segoe UI", 9.5f), big = new Font("Segoe UI", 14f, FontStyle.Bold);
        readonly float s;
        int number, hideAt;
        string label = "";

        public Osd()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(28, 28, 34);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            using (Graphics g = CreateGraphics()) s = g.DpiX / 96f;
            timer.Tick += delegate
            {
                if (Environment.TickCount - hideAt < 0) return;
                double o = Opacity - 0.12;
                if (o <= 0.05) { timer.Stop(); Hide(); } else Opacity = o; // yavasca kaybolur; gizliyken zamanlayici calismaz
            };
        }

        public string Label { get { return label; } }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80 | 0x8 | 0x08000000 | 0x20; // arac penceresi, en ustte, odak almaz, tiklama gecer
                return cp;
            }
        }

        public void ShowProfile(int profile, string name)
        {
            number = profile + 1;
            label = name == "" ? "Profil " + number : name;
            IntPtr fg = GetForegroundWindow();
            Rectangle b = (fg != IntPtr.Zero ? Screen.FromHandle(fg) : Screen.PrimaryScreen).Bounds; // oyunun oldugu ekran
            int w = Math.Max((int)(230 * s), (int)(66 * s) + TextRenderer.MeasureText(label, big).Width + (int)(16 * s)), h = (int)(64 * s);
            Size = new Size(w, h);
            using (GraphicsPath p = Round(w, h, 28 * s))
            {
                Region old = Region;
                Region = new Region(p);
                if (old != null) old.Dispose();
            }
            Opacity = 0.93;
            Location = new Point(b.Right - w - (int)(40 * s), b.Top + (int)(40 * s));
            if (!Visible) Show();
            SetWindowPos(Handle, new IntPtr(-1), Left, Top, 0, 0, 0x1 | 0x10 | 0x40); // en uste, odak almadan
            Invalidate();
            hideAt = Environment.TickCount + 1800;
            timer.Start();
        }

        static GraphicsPath Round(float w, float h, float d)
        {
            GraphicsPath p = new GraphicsPath();
            p.AddArc(0, 0, d, d, 180, 90); p.AddArc(w - d, 0, d, d, 270, 90);
            p.AddArc(w - d, h - d, d, d, 0, 90); p.AddArc(0, h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            using (Bitmap icon = MainForm.DrawIcon((int)(36 * s), number.ToString(), Color.FromArgb(0, 120, 215))) g.DrawImageUnscaled(icon, (int)(16 * s), (int)(14 * s));
            TextRenderer.DrawText(g, "Mouse profili " + number, small, new Point((int)(62 * s), (int)(9 * s)), Color.FromArgb(175, 175, 185), BackColor, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, label, big, new Point((int)(61 * s), (int)(26 * s)), Color.White, BackColor, TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); small.Dispose(); big.Dispose(); }
            base.Dispose(disposing);
        }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, int flags);
    }
}
