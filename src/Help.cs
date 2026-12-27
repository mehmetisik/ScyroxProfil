using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace ScyroxProfil
{
    /// Uzerine gelince (ya da tiklayinca) aciklama balonu acan soru isareti
    public class HelpMark : Control
    {
        readonly ToolTip tip;
        readonly Func<string> text;

        public HelpMark(ToolTip t, Func<string> content)
        {
            tip = t; text = content;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Color.Transparent;
            Size = new Size(18, 18);
            Margin = new Padding(3, 6, 3, 3);
            Cursor = Cursors.Help;
            TabStop = false;
        }

        public string Content { get { return text(); } }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Open(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); tip.Hide(this); }
        protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); Open(); }
        void Open() { tip.Show(Help.Wrap(Content, 62), this, Width + 4, Height + 2, 60000); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Brush b = new SolidBrush(Color.FromArgb(0, 103, 192)))
            using (Font f = new Font("Segoe UI", Height * 0.62f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                e.Graphics.FillEllipse(b, 0, 0, Width - 1, Height - 1);
                e.Graphics.DrawString("?", f, Brushes.White, new RectangleF(0, 0, Width, Height), sf);
            }
        }
    }

    public static class Help
    {
        public static FlowLayoutPanel Beside(Control c, HelpMark h)
        {
            FlowLayoutPanel p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            h.Margin = new Padding(0, 4, 3, 0);
            p.Controls.Add(c); p.Controls.Add(h);
            return p;
        }

        /// Windows balonu satir kirmaz; uzun satirlari kelime arasindan boler
        public static string Wrap(string text, int width)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string line in text.Split('\n'))
            {
                int n = 0;
                foreach (string w in line.Split(' '))
                {
                    if (n > 0 && n + 1 + w.Length > width) { sb.Append('\n'); n = 0; }
                    else if (n > 0) { sb.Append(' '); n++; }
                    sb.Append(w); n += w.Length;
                }
                sb.Append('\n');
            }
            return sb.ToString().TrimEnd('\n');
        }

        static string OnOff(string title, string what, string on, string off, string advice)
        {
            return title + "\n" + what + "\n\n✔ Açarsan: " + on + "\n✖ Kapalıysa: " + off + "\n\nÖneri: " + advice;
        }

        static string Scale(string title, string what, string high, string low, string advice)
        {
            return title + "\n" + what + "\n\n▲ " + high + "\n▼ " + low + "\n\nÖneri: " + advice;
        }

        public static readonly string
            Stages = "Kademe sayısı\nDPI tuşuna her basışta mouse sıradaki DPI değerine geçer. Burada kaç değer arasında dolaşacağını seçersin.\n\n" +
                "Örnek: 2 seçersen DPI tuşu yalnızca Kademe 1 ile Kademe 2 arasında gidip gelir.\n\nÖneri: Kullandığın kadar seç; fazlası yanlışlıkla başka hıza geçmene yol açar.",
            Active = "Etkin kademe\nMouse'un şu an kullandığı DPI kademesi. Başka bir kademeyi işaretleyip yazarsan mouse hemen o hıza geçer.\n\nDPI tuşuyla da değiştirebilirsin.",
            Dpi = Scale("DPI (hassasiyet)", "Elini aynı miktarda oynattığında imlecin ne kadar yol alacağını belirler.",
                "Yüksek DPI: imleç hızlı gider, elini az oynatırsın.", "Düşük DPI: imleç yavaş gider, hassas nişan almak kolaylaşır.",
                "Nişan oyunlarında çoğu oyuncu 400-1600 kullanır. Günlük işte ekranına ve alışkanlığına göre seç."),
            Color = "Kademe rengi\nDPI kademesini değiştirince mouse'un küçük ışığında görünen renk. Hangi kademede olduğunu ışığa bakarak anlarsın.\n\nHıza ve performansa etkisi yoktur.",
            Rate = Scale("Polling rate (bildirim hızı)", "Mouse'un konumunu bilgisayara saniyede kaç kez bildirdiği. 1000 Hz = saniyede 1000 kez.",
                "Yüksek değer: hareket daha akıcı ve gecikmesiz olur; pil daha çabuk biter, işlemci biraz daha çok çalışır.",
                "Düşük değer: pil daha uzun gider ama hareket biraz gecikmeli gelir.",
                "Oyun için 1000 Hz. 2000 Hz ve üstü zayıf bilgisayarlarda oyunu yavaşlatabilir."),
            Lod = Scale("LOD (kalkma mesafesi)", "Mouse'u masadan kaldırdığında imlecin hangi yükseklikte takip etmeyi bırakacağı.",
                "Yüksek (2 mm): pürüzlü ya da kalın mousepad'de takip kopmaz, ama kaldırırken imleç biraz kayabilir.",
                "Düşük (0.7 mm): mouse'u kaldırıp taşırken imleç yerinde kalır.",
                "Mouse'u sık kaldırıyorsan 1 mm veya 0.7 mm. İmleç takılırsa yükselt."),
            Mode = "Sensör modu\nSensörün kablosuz kullanımda ne kadar güç harcayacağını seçer.\n\nLP (normal): pil daha uzun gider.\n" +
                "HP (yüksek): sensör daha hızlı çalışır, pil daha çabuk biter.\n\nKabloyla ya da 1000 Hz üstünde mouse zaten en yüksek moda kendisi geçer; o zaman bu seçim fark etmez.\n\nÖneri: Günlük işte LP, kablosuz oyunda HP.",
            Motion = OnOff("Motion Sync (hareket eşitleme)", "Sensörün okumasını, mouse'un bilgisayara bilgi gönderdiği ana denk getirir.",
                "imleç hareketi daha düzenli ve pürüzsüz olur; karşılığında milisaniyenin altında, çok küçük bir gecikme eklenir.",
                "gecikme en düşük olur; hareket aralıkları çok az düzensiz olabilir.",
                "Farkı çoğu kişi hissetmez. Akıcılık istersen aç, en düşük gecikmeyi istersen kapalı bırak."),
            Ripple = OnOff("Ripple Control (titreme önleme)", "Yüksek DPI'da imlecin yaptığı küçük titremeleri yumuşatır.",
                "imleç daha düz ve sakin gider; ama sensör hareketi süzdüğü için çok küçük bir gecikme olur.",
                "hareket süzülmeden, olduğu gibi gelir; çok yüksek DPI'da hafif titreme görülebilir.",
                "Oyunda kapalı. Yüksek DPI'da imleç titriyorsa aç."),
            Angle = OnOff("Angle Snapping (düz çizgiye çekme)", "Elin hafif yamuk gitse de hareketi yatay veya dikey düz çizgiye çevirir.",
                "düz çizgi çizmek kolaylaşır; ama imleç tam elinin gittiği yere gitmez.",
                "imleç elini birebir takip eder.",
                "Oyunda kapalı tut, nişanı bozar. Yalnızca düz çizgi çizmen gereken işlerde aç."),
            Competitive = OnOff("Yarış modu", "Sensörü en yüksek performansta çalıştırır.",
                "mouse en hızlı tepkiyi verir; pil belirgin şekilde daha çabuk biter.",
                "mouse güç tasarrufu yapar; günlük kullanım ve çoğu oyun için yeterlidir.",
                "Rekabetçi oyunların profilinde aç, günlük profilde kapat."),
            Scan20K = OnOff("20K tarama", "Sensörün masayı saniyede 20.000 kez taramasını sağlar. Yarış modu açık değilse çalışmaz.",
                "çok hızlı el hareketlerinde takip daha sağlam olur; pil en hızlı bu ayarda biter.",
                "sensör normal hızında tarar; çoğu kullanımda fark edilmez.",
                "Hızlı nişan oyunlarında ve kabloyla kullanırken denenebilir, yoksa kapalı kalsın."),
            Debounce = Scale("Tuş gecikmesi (debounce)", "Tuşun içindeki metal parça basınca çok kısa süre titrer. Mouse bu süre boyunca titremeyi ikinci tıklama saymaz.",
                "Yüksek (8 ms ve üstü): istenmeyen çift tıklama olmaz, tıklama çok az geç algılanabilir.",
                "Düşük (0-4 ms): tıklama en hızlı algılanır, ama tek basış çift tıklama sayılabilir.",
                "8 ms güvenlidir. Düşük kullanıyorsan ve çift tıklama başlarsa yükselt."),
            Sleep = Scale("Uyku süresi", "Kablosuz kullanırken mouse'a hiç dokunmazsan ne kadar sonra uykuya geçeceği. Hareket ettirince uyanır.",
                "Uzun süre: mouse hep hazır durur, pil daha çabuk biter.", "Kısa süre: pil uzun gider, ama uyanırken ilk hareket biraz gecikebilir.",
                "1-5 dakika çoğu kişi için uygundur."),
            AfterGame = "Oyundan çıkınca\nListedeki oyun kapanınca ya da başka pencereye geçince mouse'un hangi profile döneceği.\n\n" +
                "Oyundan önceki profile dön: oyuna girmeden önce hangi profildeysen ona döner.\nGeç: Profil 1-4: her zaman seçtiğin profile geçer.",
            DesktopHelp = "Masaüstüne gelince\nBütün pencereleri küçülttüğünde ya da masaüstüne tıkladığında mouse'un geçeceği profil.\n\n" +
                "Seçtiğin profil, sonra Chrome gibi normal programlara geçsen de kalır; listedeki bir oyuna girince oyunun profili açılır.\n\n" +
                "Değiştirme: masaüstü profili etkilemez.\n\nNot: \"Alt+Tab yapınca değiştirme\" açıksa oyun kapanana kadar oyunun profili korunur.",
            Osd = OnOff("Ekranda göster", "Profil değişince sağ üstte profilin adını gösteren küçük kutu.",
                "her değişimde yaklaşık iki saniye görünür ve kaybolur; tıklamayı ve oyunu engellemez.", "profil sessizce değişir.",
                "Açık kalsın. Kutu görünmeyen oyunlarda görüntü ayarını \"kenarlıksız pencere\" yap."),
            Keep = OnOff("Profili koru", "Oyun açıkken başka pencereye geçtiğinde ne olacağını belirler.",
                "Alt+Tab yapsan da oyunun profili kalır; oyun kapanınca değişir.",
                "oyundan başka pencereye geçtiğin anda profil değişir, oyuna dönünce geri gelir.",
                "Oyun sırasında sık sık başka pencereye bakıyorsan aç."),
            Start = OnOff("Windows ile birlikte başlat", "Programın bilgisayar açılınca kendiliğinden çalışmasını sağlar.",
                "pencere açılmadan saatin yanında başlar, oyunları hemen algılar.", "her seferinde programı senin açman gerekir.",
                "Program dosyasını kalıcı bir yere koyduktan sonra aç."),
            Pause = OnOff("Otomatik geçişi duraklat", "Oyunlara göre profil değiştirmeyi geçici olarak durdurur.",
                "oyun açsan da profil değişmez; profili yukarıdaki düğmelerle kendin seçersin.", "listedeki oyunlar açılınca profil kendiliğinden değişir.",
                "Normalde kapalı kalsın. Program yeniden açılınca kendiliğinden kapanır.");

        public static string Task(KeyAction a)
        {
            string s = "Tuş görevi\nBu tuşa basınca mouse'un ne yapacağını seçersin. Şu an seçili: " + a + "\n\n";
            if (a.Type == 0) return s + "Devre dışı: tuşa basınca hiçbir şey olmaz. Yanlışlıkla bastığın tuşlar için kullanışlıdır.";
            if (a.Type == 1) return s + "Normal mouse tuşu gibi çalışır. En az bir tuş \"Sol tık\" olarak kalmalıdır.";
            if (a.Type == 2) return s + "DPI döngüsü: sıradaki kademeye geçer, sondan sonra başa döner.\nDPI + / DPI −: bir üst / bir alt kademeye geçer.";
            if (a.Type == 7) return s + "Her basışta bildirim hızını (125, 250, 500, 1000 Hz…) değiştirir.";
            if (a.Type == 3 || a.Type == 11) return s + "Tuş, tekerleği çevirmişsin gibi sayfayı kaydırır.";
            if (a.Type == KeyAction.Fire) return s + "Ateş tuşu: bir basışta arka arkaya sol tık yapar.\nSayı 0 ise basılı tuttuğun sürece tıklar. Aralık küçüldükçe tıklamalar hızlanır.\n\n" +
                "Dikkat: Bazı çevrim içi oyunlar otomatik tıklamayı hile sayabilir.";
            if (a.Type == KeyAction.Macro) return s + "Makro: siteden kaydettiğin tuş dizisini oynatır. Bu program makroyu değiştirmez; başka görev seçip yazarsan tuş artık makroyu çalıştırmaz.";
            if (a.Type == KeyAction.Shortcut) return s + "Kısayol: klavyede o tuşlara basmışsın gibi davranır. Listede yoksa \"Özel kısayol seç…\" ile en fazla 3 tuşu birleştirebilirsin.";
            return s + "Bu görev programda tanımlı değil; değiştirmediğin sürece olduğu gibi kalır.";
        }
    }
}
