// Saff - prayer times, in line on your taskbar.
// Umm al-Qura method, calculated offline. One file, no dependencies beyond .NET Framework 4 (built into Windows).
//
// Build:   build.bat
// Extra compile switches (for development only):
//   /define:SHIFT  -> the clock is shifted by SAFF_SHIFT minutes (env var), to test countdown / count-up
//   /define:SHOTS  -> "--shot out.png rows prev scale" renders the widget to a transparent PNG
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Saff")] // also the name shown in Task Manager and Startup apps
[assembly: AssemblyProduct("Saff")]
[assembly: AssemblyDescription("Prayer times, in line on your taskbar.")]
[assembly: AssemblyCopyright("0xZHRA, MIT License. Tajawal font: Boutros International, SIL Open Font License 1.1.")]
[assembly: AssemblyVersion("2.0.1.0")]
[assembly: AssemblyFileVersion("2.0.1.0")]

namespace Saff
{
    static class N
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; public SIZE(int w, int h) { W = w; H = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }

        [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int Size; public RECT Mon, Work; public uint Flags; }
        [StructLayout(LayoutKind.Sequential)] public struct APPBAR { public int Size; public IntPtr Hwnd; public uint Msg, Edge; public RECT Rc; public IntPtr LParam; }
        [StructLayout(LayoutKind.Sequential)] public struct BITMAPINFO { public int Size, W, H; public short Planes, Bits; public int Comp, SizeImg, Xppm, Yppm, Used, Important, Color0; }

        [DllImport("user32.dll")] public static extern IntPtr FindWindow(string c, string n);
        [DllImport("user32.dll")] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string c, string n);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pd, ref SIZE sz, IntPtr src, ref POINT ps, int key, ref BLEND b, int flags);
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
        [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(uint msg, ref APPBAR d);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern int RegisterWindowMessage(string s);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr LoadImage(IntPtr mod, IntPtr id, uint type, int w, int h, uint f);
        [DllImport("kernel32.dll")] public static extern IntPtr GetModuleHandle(string n);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO bi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] public static extern IntPtr AddFontMemResourceEx(IntPtr pb, uint cb, IntPtr pdv, out uint n);

        public static readonly IntPtr TOPMOST = new IntPtr(-1);
        public const uint NOSIZE = 1, NOMOVE = 2, NOACTIVATE = 0x10;
    }

    // ---------------------------------------------------------------- prayer times
    // Astronomical formulas from PrayTimes.org, with the Umm al-Qura parameters:
    // Fajr at 18.5 degrees, Asr Shafi'i (shadow = 1), Isha 90 min after Maghrib (120 in Ramadan).
    static class Pray
    {
        static double R(double d) { return d * Math.PI / 180; }
        static double D(double r) { return r * 180 / Math.PI; }
        static double Sin(double d) { return Math.Sin(R(d)); }
        static double Cos(double d) { return Math.Cos(R(d)); }
        static double Tan(double d) { return Math.Tan(R(d)); }
        static double Fix(double a, double b) { a = a - b * Math.Floor(a / b); return a < 0 ? a + b : a; }

        static double jDate, lat;

        static void Sun(double jd, out double decl, out double eqt)
        {
            double d = jd - 2451545.0;
            double g = Fix(357.529 + 0.98560028 * d, 360);
            double q = Fix(280.459 + 0.98564736 * d, 360);
            double L = Fix(q + 1.915 * Sin(g) + 0.020 * Sin(2 * g), 360);
            double e = 23.439 - 0.00000036 * d;
            double ra = D(Math.Atan2(Cos(e) * Sin(L), Cos(L))) / 15;
            eqt = q / 15 - Fix(ra, 24);
            decl = D(Math.Asin(Sin(e) * Sin(L)));
        }

        static double MidDay(double t) { double de, eq; Sun(jDate + t, out de, out eq); return Fix(12 - eq, 24); }

        static double AngleTime(double angle, double t, bool ccw)
        {
            double de, eq;
            Sun(jDate + t, out de, out eq);
            double noon = MidDay(t);
            double x = (-Sin(angle) - Sin(de) * Sin(lat)) / (Cos(de) * Cos(lat));
            x = Math.Max(-1, Math.Min(1, x));
            double tt = D(Math.Acos(x)) / 15;
            return noon + (ccw ? -tt : tt);
        }

        // The official tables take the Sun's position for Fajr from the end of the day, and noon from the middle of it.
        // Working it out for the moment of dawn itself gives a time up to a minute away from theirs.
        static double FajrTime()
        {
            double de, eq, skip;
            Sun(jDate + 1, out de, out skip);
            Sun(jDate + 0.5, out skip, out eq);
            double x = (-Sin(18.5) - Sin(de) * Sin(lat)) / (Cos(de) * Cos(lat));
            return Fix(12 - eq, 24) - D(Math.Acos(Math.Max(-1, Math.Min(1, x)))) / 15;
        }

        static double AsrTime(double factor, double t)
        {
            double de, eq;
            Sun(jDate + t, out de, out eq);
            double angle = -D(Math.Atan(1 / (factor + Tan(Math.Abs(lat - de)))));
            return AngleTime(angle, t, false);
        }

        static double Julian(int y, int m, int d)
        {
            if (m <= 2) { y--; m += 12; }
            double a = Math.Floor(y / 100.0), b = 2 - a + Math.Floor(a / 4);
            return Math.Floor(365.25 * (y + 4716)) + Math.Floor(30.6001 * (m + 1)) + d + b - 1524.5;
        }

        // local DateTimes: Fajr, Sunrise, Dhuhr, Asr, Maghrib, Isha
        public static DateTime[] Times(DateTime day, double latitude, double lng, double tz, bool ramadan)
        {
            lat = latitude;
            jDate = Julian(day.Year, day.Month, day.Day) - lng / (15 * 24.0);
            double[] t = { 5, 6, 12, 13, 18 };
            for (int it = 0; it < 2; it++)
            {
                double[] p = new double[5];
                for (int i = 0; i < 5; i++) p[i] = t[i] / 24;
                t = new double[] {
                    FajrTime(),
                    AngleTime(0.833, p[1], true),
                    MidDay(p[2]),
                    AsrTime(1, p[3]),
                    AngleTime(0.833, p[4], false) };
            }
            DateTime[] r = new DateTime[6];
            // Like the official tables: round prayers up and sunrise down.
            for (int i = 0; i < 5; i++)
            {
                double min = (t[i] + tz - lng / 15) * 60;
                r[i] = day.Date.AddMinutes(i == 1 ? Math.Floor(min) : Math.Ceiling(min));
            }
            r[5] = r[4].AddMinutes(ramadan ? 120 : 90);
            return r;
        }
    }

    // Names used before version 2, when the app was called Prayer Times Taskbar. Needed to move people over.
    static class Old
    {
        public const string Title = "Prayer Times Taskbar", Mutex = "PrayerTimesTaskbar_SingleInstance", RunName = "PrayerTimesTaskbar";
        public static readonly string[] Keys = { @"Software\PrayerTimesTaskbar", @"Software\PrayerBar" };
    }

    class City
    {
        public string Name; public double Lat, Lng;
        public City(string n, double la, double lo) { Name = n; Lat = la; Lng = lo; }
    }

    // ---------------------------------------------------------------- dark, neutral tray menu
    class DarkTable : ProfessionalColorTable
    {
        static readonly Color bg = Color.FromArgb(32, 32, 32), hi = Color.FromArgb(58, 58, 58), br = Color.FromArgb(62, 62, 62);
        public override Color ToolStripDropDownBackground { get { return bg; } }
        public override Color ImageMarginGradientBegin { get { return bg; } }
        public override Color ImageMarginGradientMiddle { get { return bg; } }
        public override Color ImageMarginGradientEnd { get { return bg; } }
        public override Color MenuBorder { get { return br; } }
        public override Color MenuItemBorder { get { return hi; } }
        public override Color MenuItemSelected { get { return hi; } }
        public override Color MenuItemSelectedGradientBegin { get { return hi; } }
        public override Color MenuItemSelectedGradientEnd { get { return hi; } }
        public override Color MenuItemPressedGradientBegin { get { return hi; } }
        public override Color MenuItemPressedGradientEnd { get { return hi; } }
        public override Color SeparatorDark { get { return br; } }
        public override Color SeparatorLight { get { return bg; } }
        public override Color CheckBackground { get { return bg; } }
        public override Color CheckSelectedBackground { get { return hi; } }
        public override Color CheckPressedBackground { get { return hi; } }
    }

    class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkTable()) { RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Color.FromArgb(238, 238, 238) : Color.FromArgb(140, 140, 140);
            base.OnRenderItemText(e);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Color.FromArgb(200, 200, 200); base.OnRenderArrow(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(Color.FromArgb(0xEB, 0xC2, 0x7A), Math.Max(2f, r.Height / 9f)))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                e.Graphics.DrawLines(p, new PointF[] {
                    new PointF(r.X + r.Width * 0.22f, r.Y + r.Height * 0.52f),
                    new PointF(r.X + r.Width * 0.42f, r.Y + r.Height * 0.72f),
                    new PointF(r.X + r.Width * 0.78f, r.Y + r.Height * 0.30f) });
            }
        }
    }

    // ---------------------------------------------------------------- the taskbar widget
    class Bar : Form
    {
        static readonly string[] Names = { "\u0627\u0644\u0641\u062C\u0631", "\u0627\u0644\u0634\u0631\u0648\u0642", "\u0627\u0644\u0638\u0647\u0631", "\u0627\u0644\u0639\u0635\u0631", "\u0627\u0644\u0645\u063A\u0631\u0628", "\u0627\u0644\u0639\u0634\u0627\u0621" };
        const string Jumuah = "\u0627\u0644\u062C\u0645\u0639\u0629";
        const int CountUpMinutes = 30;   // after a prayer starts, count up for this long, then move on

        // The setting is the position in this list, so add new cities at the end.
        static readonly City[] Cities = {
            new City("\u0627\u0644\u0638\u0647\u0631\u0627\u0646", 26.2886, 50.1140),
            new City("\u0627\u0644\u062E\u0628\u0631", 26.2172, 50.1971),
            new City("\u0627\u0644\u062F\u0645\u0627\u0645", 26.4207, 50.0888),
            new City("\u0627\u0644\u062C\u0628\u064A\u0644", 27.0174, 49.6225),
            new City("\u0627\u0644\u0623\u062D\u0633\u0627\u0621", 25.3833, 49.5865),
            new City("\u0627\u0644\u0631\u064A\u0627\u0636", 24.7136, 46.6753),
            new City("\u0645\u0643\u0629 \u0627\u0644\u0645\u0643\u0631\u0645\u0629", 21.4225, 39.8262),
            new City("\u0627\u0644\u0645\u062F\u064A\u0646\u0629 \u0627\u0644\u0645\u0646\u0648\u0631\u0629", 24.4672, 39.6111),
            new City("\u062C\u062F\u0629", 21.4858, 39.1925),
            new City("\u0627\u0644\u0637\u0627\u0626\u0641", 21.2703, 40.4158),
            new City("\u0628\u0631\u064A\u062F\u0629", 26.3592, 43.9818),
            new City("\u062D\u0627\u0626\u0644", 27.5114, 41.7208),
            new City("\u062A\u0628\u0648\u0643", 28.3835, 36.5662),
            new City("\u0623\u0628\u0647\u0627", 18.2164, 42.5053),
            new City("\u062C\u0627\u0632\u0627\u0646", 16.8892, 42.5511),
            new City("\u0646\u062C\u0631\u0627\u0646", 17.5656, 44.2289),
        };

        const string RegKey = @"Software\Saff";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "Saff";
        const int PosLeft = -1, PosTray = -2;

        // settings
        int city, pos = PosLeft, rows = 3;
        bool locked, showPrev = true, userHidden;

        bool fsHidden, clockMode;
        bool headless = false;   // true only for the screenshot renderer
        float sc = 1f;
        int W, H;

        FontFamily famM, famB;
        readonly PrivateFontCollection pfcM = new PrivateFontCollection(), pfcB = new PrivateFontCollection();
        Font fList, fListB, fTimer;
        float timeW, nameW, rightW, listW;

        readonly UmAlQuraCalendar hijri = new UmAlQuraCalendar();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        NotifyIcon tray;
        ContextMenuStrip menu;
        ToolStripMenuItem miHeader, miPrev, miLock, miHide, miStartup, miLeft, miTray;
        ToolStripMenuItem[] miCities, miRows;

        DateTime[] ev = new DateTime[24];
        int[] evIdx = new int[24];
        DateTime evDay = DateTime.MinValue;
        int evCity = -1;
        int lastSecond = -1;
        int tipMinute = -1;
        N.RECT lastTr;

        bool dragging; int dragX0, left0;

        public Bar()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = Title;
            sc = TaskbarScale();
            famM = LoadFamily(pfcM, "Tajawal-Medium.ttf");
            famB = LoadFamily(pfcB, "Tajawal-Bold.ttf");
            LoadSettings();
            MoveStartup();
            RepairStartup();
            ReadTheme();
            H = S(48);
            Relayout();
            BuildMenu();
            tray = new NotifyIcon();
            tray.Icon = TrayIcon();
            tray.Text = Title;
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { userHidden = !userHidden; SaveSettings(); Sync(); }
            };
            tray.Visible = true;
            timer.Interval = 250;
            timer.Tick += delegate { Tick(); };
        }

        // Prayer times are in Saudi time, so "now" has to be too, whatever time zone the PC is set to.
        const int UtcOffset = 3;
        int S(float v) { return (int)Math.Round(v * sc); }

#if SHIFT
        static DateTime Clock() { return DateTime.UtcNow.AddHours(UtcOffset).AddMinutes(double.Parse(Environment.GetEnvironmentVariable("SAFF_SHIFT"), CultureInfo.InvariantCulture)); }
#else
        static DateTime Clock() { return DateTime.UtcNow.AddHours(UtcOffset); }
#endif

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x80 | 0x8000000 | 0x8; // LAYERED | TOOLWINDOW | NOACTIVATE | TOPMOST
                return cp;
            }
        }

        // Start hidden if it was hidden last time, but still create the window so the timer runs.
        protected override void SetVisibleCore(bool value)
        {
            if (!IsHandleCreated) CreateHandle();
            base.SetVisibleCore(value && !userHidden && !fsHidden);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Program.ShowMessage && userHidden) { userHidden = false; SaveSettings(); Sync(); } // the app was opened again
            if (m.Msg == 0x1A && tray != null) { bool was = light; ReadTheme(); if (light != was && Visible) Render(); } // Windows settings changed
            base.WndProc(ref m);
        }

        const string Title = "Saff";

        // Ask the copy that is already running to show itself. A broadcast would not reach it while it is hidden.
        public static void WakeOther()
        {
            IntPtr h = IntPtr.Zero;
            while ((h = N.FindWindowEx(IntPtr.Zero, h, null, Title)) != IntPtr.Zero) N.PostMessage(h, Program.ShowMessage, IntPtr.Zero, IntPtr.Zero);
        }

        // Close a running old version, so the two are never on the taskbar together.
        public static void CloseOld()
        {
            IntPtr h = IntPtr.Zero;
            var c = new System.Text.StringBuilder(64);
            while ((h = N.FindWindowEx(IntPtr.Zero, h, null, Old.Title)) != IntPtr.Zero)
            {
                N.GetClassName(h, c, 64);
                if (!c.ToString().StartsWith("WindowsForms10.")) continue; // some other window with that title
                N.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE
                for (int i = 0; i < 60 && N.IsWindow(h); i++) Thread.Sleep(50);
                h = IntPtr.Zero;
                if (++closed > 3) return;
            }
        }
        static int closed;

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (headless) return;
            Sync();
            Place();
            timer.Start();
        }

        // ------------------------------------------------ fonts & layout
        FontFamily LoadFamily(PrivateFontCollection pfc, string res)
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(res))
                {
                    byte[] data = new byte[s.Length];
                    s.Read(data, 0, data.Length);
                    IntPtr mem = Marshal.AllocCoTaskMem(data.Length); // kept for the life of the process
                    Marshal.Copy(data, 0, mem, data.Length);
                    pfc.AddMemoryFont(mem, data.Length);
                    uint cnt;
                    N.AddFontMemResourceEx(mem, (uint)data.Length, IntPtr.Zero, out cnt); // lets GDI+ shape Arabic with this font
                }
                return pfc.Families[0];
            }
            catch { return new FontFamily("Segoe UI"); }
        }

        Font MakeFont(FontFamily fam, float px)
        {
            FontStyle st = fam.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
            return new Font(fam, px * sc, st, GraphicsUnit.Pixel);
        }

        // the few text layouts in use, made once
        static readonly StringFormat FTime = Fmt(false, StringAlignment.Far), FName = Fmt(true, StringAlignment.Near),
                                     FTimer = Fmt(false, StringAlignment.Center), FLtr = Fmt(false, StringAlignment.Near);

        static StringFormat Fmt(bool rtl, StringAlignment al)
        {
            StringFormat sf = new StringFormat(StringFormat.GenericTypographic);
            sf.Alignment = al;
            sf.LineAlignment = StringAlignment.Center;
            sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
            if (rtl) sf.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
            return sf;
        }

        float Measure(Graphics g, string s, Font f, bool rtl)
        {
            return g.MeasureString(s, f, 1000, rtl ? FName : FLtr).Width;
        }

        void Relayout()
        {
            float lp = rows == 3 ? 13f : rows == 2 ? 16.5f : 21f;   // fewer prayers -> bigger text
            Font[] old = { fList, fListB, fTimer };
            fList = MakeFont(famM, lp); fListB = MakeFont(famB, lp);
            fTimer = MakeFont(famB, rows == 1 ? 21f : 19f);
            foreach (Font f in old) if (f != null) f.Dispose();

            using (Bitmap b = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(b))
            {
                timeW = Measure(g, "12:59", fListB, false);
                nameW = 0;
                foreach (string n in Names) nameW = Math.Max(nameW, Measure(g, n, fListB, true));
                nameW = Math.Max(nameW, Measure(g, Jumuah, fListB, true));
                rightW = Measure(g, "10:59:59", fTimer, false);
            }
            listW = timeW + S(8) + nameW + S(8) + S(7);
            W = (int)Math.Ceiling(S(6) + listW + S(16) + rightW + S(6));
            Size = new Size(W, H);
            listFocus = -1;
        }

        // ------------------------------------------------ settings (HKCU\Software\Saff)
        static int Int(RegistryKey k, string name, int def)
        {
            object o = k.GetValue(name);
            return o is int ? (int)o : def;
        }

        void LoadSettings()
        {
            try
            {
                RegistryKey k = Registry.CurrentUser.OpenSubKey(RegKey);
                bool fromOld = k == null;
                foreach (string o in Old.Keys) k = k ?? Registry.CurrentUser.OpenSubKey(o);
                if (k == null) { pos = DefaultPos(); return; }
                using (k)
                {
                    city = Math.Max(0, Math.Min(Cities.Length - 1, Int(k, "City", 0)));
                    pos = Int(k, "Pos", DefaultPos());
                    rows = Math.Max(1, Math.Min(3, Int(k, "Rows", 3)));
                    locked = Int(k, "Locked", 0) != 0;
                    showPrev = Int(k, "Prev", 1) != 0;
                    userHidden = Int(k, "Hidden", 0) != 0;
                }
                if (fromOld) SaveSettings();
            }
            catch { }
        }

        void SaveSettings()
        {
            if (headless) return;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey))
                {
                    k.SetValue("City", city); k.SetValue("Pos", pos); k.SetValue("Rows", rows);
                    k.SetValue("Locked", locked ? 1 : 0); k.SetValue("Prev", showPrev ? 1 : 0); k.SetValue("Hidden", userHidden ? 1 : 0);
                }
            }
            catch { }
        }

        // Task Manager can switch a startup app off. It keeps that in a separate key; an odd first byte means off.
        const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        bool StartupOn()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                using (RegistryKey a = Registry.CurrentUser.OpenSubKey(ApprovedKey))
                {
                    if (k == null || k.GetValue(RunName) == null) return false;
                    byte[] state = a == null ? null : a.GetValue(RunName) as byte[];
                    return state == null || state.Length == 0 || (state[0] & 1) == 0;
                }
            }
            catch { return false; }
        }

        void SetStartup(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                using (RegistryKey a = Registry.CurrentUser.OpenSubKey(ApprovedKey, true))
                {
                    if (on) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
                    else k.DeleteValue(RunName, false);
                    if (a != null) a.DeleteValue(RunName, false);
                }
            }
            catch { }
        }

        // Replace the old version's startup entry with ours, unless it was switched off in Task Manager.
        void MoveStartup()
        {
            try
            {
                bool on;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                using (RegistryKey a = Registry.CurrentUser.OpenSubKey(ApprovedKey, true))
                {
                    if (k == null || k.GetValue(Old.RunName) == null) return;
                    byte[] state = a == null ? null : a.GetValue(Old.RunName) as byte[];
                    on = state == null || state.Length == 0 || (state[0] & 1) == 0;
                    k.DeleteValue(Old.RunName, false);
                    if (a != null) a.DeleteValue(Old.RunName, false);
                    if (k.GetValue(RunName) != null) return;
                }
                if (on) SetStartup(true);
            }
            catch { }
        }

        // If the exe was moved, point the startup entry at its new place.
        void RepairStartup()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    string old = k == null ? null : k.GetValue(RunName) as string;
                    if (old != null && !File.Exists(old.Trim('"'))) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
                }
            }
            catch { }
        }

        // ------------------------------------------------ menu
        ToolStripMenuItem Item(string text, EventHandler click)
        {
            ToolStripMenuItem m = new ToolStripMenuItem(text);
            if (click != null) m.Click += click;
            return m;
        }

        void Changed(bool layout)
        {
            SaveSettings();
            if (layout) Relayout();
            listFocus = -1;
            Place();
        }

        void BuildMenu()
        {
            menu = new ContextMenuStrip();
            menu.Renderer = new DarkRenderer();
            menu.RightToLeft = RightToLeft.Yes;
            menu.Font = new Font("Segoe UI", 10f);

            miHeader = Item("", null);
            miHeader.Enabled = false;
            menu.Items.Add(miHeader);
            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem mCity = Item("\u0627\u0644\u0645\u062F\u064A\u0646\u0629", null);
            miCities = new ToolStripMenuItem[Cities.Length];
            for (int i = 0; i < Cities.Length; i++)
            {
                int ci = i;
                miCities[i] = Item(Cities[i].Name, delegate { city = ci; Changed(false); });
                mCity.DropDownItems.Add(miCities[i]);
            }
            menu.Items.Add(mCity);

            ToolStripMenuItem mRows = Item("\u0639\u062F\u062F \u0627\u0644\u0635\u0644\u0648\u0627\u062A", null);
            string[] rn = { "\u0635\u0644\u0627\u0629 \u0648\u0627\u062D\u062F\u0629 (\u0623\u0643\u0628\u0631)", "\u0635\u0644\u0627\u062A\u0627\u0646", "\u062B\u0644\u0627\u062B \u0635\u0644\u0648\u0627\u062A" };
            miRows = new ToolStripMenuItem[3];
            for (int i = 0; i < 3; i++)
            {
                int n = i + 1;
                miRows[i] = Item(rn[i], delegate { rows = n; Changed(true); });
                mRows.DropDownItems.Add(miRows[i]);
            }
            menu.Items.Add(mRows);

            miPrev = Item("\u0625\u0638\u0647\u0627\u0631 \u0627\u0644\u0635\u0644\u0627\u0629 \u0627\u0644\u0633\u0627\u0628\u0642\u0629", delegate { showPrev = !showPrev; Changed(false); });
            menu.Items.Add(miPrev);
            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem mPos = Item("\u0627\u0644\u0645\u0643\u0627\u0646", null);
            miLeft = Item("\u064A\u0633\u0627\u0631 \u0634\u0631\u064A\u0637 \u0627\u0644\u0645\u0647\u0627\u0645", delegate { pos = PosLeft; Changed(false); });
            miTray = Item("\u0628\u062C\u0627\u0646\u0628 \u0623\u064A\u0642\u0648\u0646\u0627\u062A \u0627\u0644\u0646\u0638\u0627\u0645", delegate { pos = PosTray; Changed(false); });
            miLock = Item("\u062A\u062B\u0628\u064A\u062A (\u0623\u0632\u0644\u0647 \u0644\u0633\u062D\u0628\u0647 \u0628\u0627\u0644\u0645\u0627\u0648\u0633)", delegate { locked = !locked; Changed(false); });
            mPos.DropDownItems.Add(miLeft);
            mPos.DropDownItems.Add(miTray);
            mPos.DropDownItems.Add(new ToolStripSeparator());
            mPos.DropDownItems.Add(miLock);
            menu.Items.Add(mPos);

            miHide = Item("\u0625\u062E\u0641\u0627\u0621 \u0627\u0644\u0648\u064A\u062F\u062C\u062A", delegate { userHidden = !userHidden; SaveSettings(); Sync(); });
            menu.Items.Add(miHide);
            miStartup = Item("\u0627\u0644\u062A\u0634\u063A\u064A\u0644 \u0645\u0639 \u0648\u064A\u0646\u062F\u0648\u0632", delegate { SetStartup(!StartupOn()); });
            menu.Items.Add(miStartup);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Item("\u062E\u0631\u0648\u062C", delegate { Close(); }));

            menu.Opening += delegate { RefreshMenu(); };
        }

        void RefreshMenu()
        {
            miHeader.Text = "\u0635\u0641\u0651 \u00B7 " + Cities[city].Name;
            for (int i = 0; i < miCities.Length; i++) miCities[i].Checked = i == city;
            for (int i = 0; i < 3; i++) miRows[i].Checked = rows == i + 1;
            miPrev.Checked = showPrev;
            miPrev.Enabled = rows > 1;
            miLeft.Checked = pos == PosLeft; miTray.Checked = pos == PosTray;
            miLock.Checked = locked;
            miHide.Checked = userHidden;
            miStartup.Checked = StartupOn();
        }

        // The exe's own icon (32512 is the number the compiler gives it), at the size the tray wants.
        static Icon TrayIcon()
        {
            Size z = SystemInformation.SmallIconSize;
            IntPtr h = N.LoadImage(N.GetModuleHandle(null), new IntPtr(32512), 1, z.Width, z.Height, 0);
            return h == IntPtr.Zero ? SystemIcons.Application : Icon.FromHandle(h);
        }

        // ------------------------------------------------ placement / visibility
        N.RECT TaskbarRect()
        {
            N.RECT r;
            IntPtr t = N.FindWindow("Shell_TrayWnd", null);
            if (t == IntPtr.Zero || !N.GetWindowRect(t, out r))
            {
                Rectangle s = Screen.PrimaryScreen.Bounds;
                r.L = s.Left; r.R = s.Right; r.B = s.Bottom; r.T = s.Bottom - S(48);
            }
            return r;
        }

        static float TaskbarScale()
        {
            try
            {
                uint d = N.GetDpiForWindow(N.FindWindow("Shell_TrayWnd", null));
                if (d > 0) return d / 96f;
            }
            catch (EntryPointNotFoundException) { } // before Windows 10 1607
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
        }

        // Where the widget goes. Kept free of Windows calls so it can be tested.
        // tray is empty (R = L) when it was not found.
        internal static Rectangle Spot(N.RECT tr, N.RECT tray, Rectangle screen, int pos, int w, float sc)
        {
            int s8 = (int)Math.Round(8 * sc), s12 = (int)Math.Round(12 * sc), s48 = (int)Math.Round(48 * sc);
            if (tr.B - tr.T > tr.R - tr.L) // taskbar on the left or right edge: sit beside it, at the bottom
                return new Rectangle(tr.L <= screen.Left ? tr.R : tr.L - w, screen.Bottom - s48, w, s48);

            bool found = tray.R > tray.L;
            bool mirrored = found && tray.L - tr.L < tr.R - tray.R; // Arabic Windows: the tray is on the left
            int x;
            if (pos == PosLeft) x = mirrored ? tr.R - s12 - w : tr.L + s12;
            else if (pos == PosTray) x = !found ? tr.R - (int)Math.Round(320 * sc) - s8 - w : mirrored ? tray.R + s8 : tray.L - s8 - w;
            else x = tr.L + pos;
            return new Rectangle(Math.Max(tr.L, Math.Min(tr.R - w, x)), tr.T, w, Math.Max((int)Math.Round(32 * sc), tr.B - tr.T));
        }

        Rectangle Target(N.RECT tr)
        {
            N.RECT tray = new N.RECT();
            if (pos == PosTray || pos == PosLeft)
                N.GetWindowRect(N.FindWindowEx(N.FindWindow("Shell_TrayWnd", null), IntPtr.Zero, "TrayNotifyWnd", null), out tray);
            return Spot(tr, tray, Screen.PrimaryScreen.Bounds, pos, W, sc);
        }

        // With Start on the left (Windows 10, or Windows 11 set that way) the left end is taken, so begin beside the tray.
        static int DefaultPos()
        {
            try
            {
                using (RegistryKey v = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                using (RegistryKey a = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"))
                {
                    if (int.Parse((string)v.GetValue("CurrentBuildNumber")) < 22000) return PosTray;
                    object al = a.GetValue("TaskbarAl");
                    return al is int && (int)al == 0 ? PosTray : PosLeft;
                }
            }
            catch { return PosLeft; }
        }

        void Place()
        {
            if (!IsHandleCreated || headless) return;
            N.RECT tr = TaskbarRect();
            lastTr = tr;
            float now = TaskbarScale();
            if (now != sc) // display scale changed: redraw sharp at the new size
            {
                if (pos >= 0) pos = (int)Math.Round(pos * now / sc);
                sc = now;
                Relayout();
            }
            Rectangle p = Target(tr);
            H = p.Height;
            N.SetWindowPos(Handle, N.TOPMOST, p.X, p.Y, W, H, N.NOACTIVATE);
            Render();
        }

        // Something fullscreen on the taskbar's own monitor. It still counts while you work on another monitor.
        IntPtr fsWnd;
        bool FullscreenApp()
        {
            IntPtr fg = N.GetForegroundWindow();
            if (fg == IntPtr.Zero) return fsWnd != IntPtr.Zero;
            IntPtr mon = N.MonitorFromWindow(N.FindWindow("Shell_TrayWnd", null), 1);
            if (N.MonitorFromWindow(fg, 2) == mon) fsWnd = Covers(fg, mon) ? fg : IntPtr.Zero;
            else if (fsWnd != IntPtr.Zero && !(N.IsWindowVisible(fsWnd) && !N.IsIconic(fsWnd) && Covers(fsWnd, mon))) fsWnd = IntPtr.Zero;
            return fsWnd != IntPtr.Zero;
        }

        bool Covers(IntPtr h, IntPtr mon)
        {
            N.RECT r;
            N.MONITORINFO mi = new N.MONITORINFO(); mi.Size = 40;
            if (h == Handle || !N.GetWindowRect(h, out r) || !N.GetMonitorInfo(mon, ref mi)) return false;
            if (r.L > mi.Mon.L || r.T > mi.Mon.T || r.R < mi.Mon.R || r.B < mi.Mon.B) return false;
            System.Text.StringBuilder c = new System.Text.StringBuilder(64);
            N.GetClassName(h, c, 64);
            string cls = c.ToString();
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return false;
            // with an auto-hide taskbar, an ordinary maximised window covers the whole monitor too
            if (N.IsZoomed(h) && (N.GetWindowLong(h, -16) & 0xC00000) == 0xC00000)
            {
                N.APPBAR ab = new N.APPBAR(); ab.Size = Marshal.SizeOf(typeof(N.APPBAR));
                if (((long)N.SHAppBarMessage(4, ref ab) & 1) != 0) return false;
            }
            return true;
        }

        void Sync()
        {
            timer.Interval = userHidden ? 5000 : 250; // hidden by hand: only the tooltip needs updating
            if (!timer.Enabled) return; // still starting
            bool show = !userHidden && !fsHidden;
            if (show && !Visible) { Show(); Place(); }
            else if (!show && Visible) Hide();
        }

        // Is the taskbar above us? It comes forward when clicked.
        bool Covered()
        {
            IntPtr bar = N.FindWindow("Shell_TrayWnd", null), h = Handle;
            for (int i = 0; i < 200 && (h = N.GetWindow(h, 3)) != IntPtr.Zero; i++) if (h == bar) return true; // 3 = the window above
            return false;
        }

        void Tick()
        {
            bool fs = FullscreenApp();
            if (fs != fsHidden) { fsHidden = fs; Sync(); }
            if (!Visible) { UpdateTip(); return; }

            if (dragging && (MouseButtons & MouseButtons.Left) == 0) dragging = false;
            if (!dragging)
            {
                N.RECT tr = TaskbarRect();
                if (tr.L != lastTr.L || tr.T != lastTr.T || tr.R != lastTr.R || tr.B != lastTr.B || Target(tr).X != Left) Place();
                if (!menu.Visible && Covered()) N.SetWindowPos(Handle, N.TOPMOST, 0, 0, 0, 0, N.NOMOVE | N.NOSIZE | N.NOACTIVATE);
            }

            int sec = Clock().Second;
            if (sec != lastSecond) { lastSecond = sec; Render(); }
        }

        // ------------------------------------------------ mouse
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { dragging = !locked; dragX0 = Cursor.Position.X; left0 = Left; }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging && e.Button != MouseButtons.Left) { dragging = false; return; } // the button was released elsewhere
            if (!dragging) return;
            N.RECT tr = TaskbarRect();
            if (tr.B - tr.T > tr.R - tr.L) return;
            int x = Math.Max(tr.L, Math.Min(tr.R - W, left0 + Cursor.Position.X - dragX0));
            Left = x;
            N.SetWindowPos(Handle, N.TOPMOST, x, tr.T, W, H, N.NOACTIVATE);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right) { N.SetForegroundWindow(Handle); menu.Show(Cursor.Position); return; }
            if (e.Button != MouseButtons.Left) return;
            bool moved = Math.Abs(Cursor.Position.X - dragX0) >= S(4);
            bool wasDragging = dragging;
            dragging = false;
            if (!moved) { clockMode = !clockMode; Render(); return; } // a click switches timer / clock
            if (!wasDragging) return;
            N.RECT tr = TaskbarRect();
            if (tr.B - tr.T > tr.R - tr.L) return; // it does not move on a side taskbar
            pos = Left - tr.L;
            SaveSettings();
        }

        // ------------------------------------------------ data
        void EnsureTimes(DateTime now)
        {
            if (now.Date == evDay && city == evCity) return;
            evDay = now.Date; evCity = city;
            listFocus = -1; tipMinute = -1;
            City c = Cities[city];
            for (int d = -1; d <= 2; d++)
            {
                DateTime day = now.Date.AddDays(d);
                bool ramadan = false;
                try { ramadan = hijri.GetMonth(day) == 9; } catch { }
                DateTime[] t = Pray.Times(day, c.Lat, c.Lng, UtcOffset, ramadan);
                for (int i = 0; i < 6; i++) { ev[(d + 1) * 6 + i] = t[i]; evIdx[(d + 1) * 6 + i] = i; }
            }
        }

        static string PName(DateTime t, int i)
        {
            if (i == 2 && t.DayOfWeek == DayOfWeek.Friday) return Jumuah;
            return Names[i];
        }

        static string H12(DateTime t)
        {
            int h = t.Hour % 12; if (h == 0) h = 12;
            return h + ":" + t.Minute.ToString("00");
        }

        // countdown: h:mm:ss  |  count-up: mm:ss (it never passes 30 minutes)
        static string Span(TimeSpan s, bool up)
        {
            if (s < TimeSpan.Zero) s = TimeSpan.Zero;
            if (up) return ((int)s.TotalMinutes).ToString("00") + ":" + s.Seconds.ToString("00");
            return ((int)s.TotalHours) + ":" + s.Minutes.ToString("00") + ":" + s.Seconds.ToString("00");
        }

        // The prayer in focus: the one that started less than 30 min ago (counting up),
        // otherwise the next one (counting down). Sunrise is not a prayer, so it never counts up.
        int Focus(DateTime now, out bool countingUp)
        {
            int nx = ev.Length - 1;
            for (int i = 0; i < ev.Length; i++) if (ev[i] > now) { nx = i; break; }
            int pv = nx - 1;
            countingUp = pv >= 0 && evIdx[pv] != 1 && now - ev[pv] < TimeSpan.FromMinutes(CountUpMinutes);
            return countingUp ? pv : nx;
        }

        void UpdateTip()
        {
            if (tray == null) return;
            DateTime now = Clock();
            EnsureTimes(now);
            if (now.Minute == tipMinute) return; // the tooltip shows minutes only
            tipMinute = now.Minute;
            bool up;
            int f = Focus(now, out up);
            TimeSpan t = up ? now - ev[f] : ev[f] - now;
            string tip = PName(ev[f], evIdx[f]) + " " + H12(ev[f]) + "  \u00B7  " +
                (up ? "\u0645\u0636\u0649 " + (int)t.TotalMinutes + " \u062F" : "\u0628\u0639\u062F " + (int)t.TotalHours + ":" + t.Minutes.ToString("00"));
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            tray.Text = tip;
        }

        // ------------------------------------------------ drawing
        static readonly SolidBrush Ink = new SolidBrush(Color.White), InkDim = new SolidBrush(Color.FromArgb(170, 255, 255, 255)),
                                   Shade = new SolidBrush(Color.FromArgb(100, 0, 0, 0)), ShadeDim = new SolidBrush(Color.FromArgb(66, 0, 0, 0));
        static readonly SolidBrush Accent = new SolidBrush(Gold); // the dot of the current prayer
        static Color Gold { get { return Color.FromArgb(0xEB, 0xC2, 0x7A); } }
        static Color Carpet { get { return Color.FromArgb(0x6B, 0x1F, 0x2A); } }
        bool light; // the taskbar is light, so write in dark

        void ReadTheme()
        {
            bool was = light;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    light = k != null && Int(k, "SystemUsesLightTheme", 0) != 0;
            }
            catch { light = false; }
            if (light == was) return;
            ApplyTheme();
        }

        void ApplyTheme()
        {
            Color c = light ? Color.FromArgb(26, 26, 26) : Color.White;
            Ink.Color = c; InkDim.Color = Color.FromArgb(light ? 190 : 170, c);
            Accent.Color = light ? Carpet : Gold;
            listFocus = -1;
        }

        void Txt(Graphics g, string s, Font f, bool dim, RectangleF r, StringFormat sf)
        {
            // GDI+ drops a line that is taller than its box, so give it room around the same center
            float cy = r.Y + r.Height / 2f;
            r = new RectangleF(r.X, cy - S(30), r.Width, S(60));
            RectangleF sh = r; sh.Offset(0, Math.Max(1, sc));
            if (!light) g.DrawString(s, f, dim ? ShadeDim : Shade, sh, sf);
            g.DrawString(s, f, dim ? InkDim : Ink, r, sf);
        }

        void Draw(Graphics g)
        {
            DateTime now = Clock();
            EnsureTimes(now);
            bool up;
            int focus = Focus(now, out up);
            DrawList(g, focus);
            DrawTimer(g, now, focus, up);
        }

        // left block: time | name | dot
        void DrawList(Graphics g, int focus)
        {
            int start = (showPrev && rows > 1) ? focus - 1 : focus;
            float pad = S(3), lx = S(6);
            float rowH = (H - pad * 2) / rows;
            for (int k = 0; k < rows; k++)
            {
                int i = Math.Max(0, Math.Min(ev.Length - 1, start + k));
                bool cur = i == focus;
                float y = pad + k * rowH;
                Font f = cur ? fListB : fList;
                Txt(g, H12(ev[i]), f, !cur, new RectangleF(lx, y, timeW, rowH), FTime);
                Txt(g, PName(ev[i], evIdx[i]), f, !cur, new RectangleF(lx + timeW + S(8), y, nameW, rowH), FName);
                float d = S(7), dx = lx + timeW + S(8) + nameW + S(8) + d / 2, cy = y + rowH / 2f;
                if (cur) g.FillEllipse(Accent, dx - d / 2, cy - d / 2, d, d);
                else
                    using (Pen p = new Pen(InkDim, Math.Max(1f, sc))) g.DrawEllipse(p, dx - d / 2 + 0.5f, cy - d / 2 + 0.5f, d - 1, d - 1);
            }
        }

        // right: just the timer
        void DrawTimer(Graphics g, DateTime now, int focus, bool up)
        {
            DateTime pc = DateTime.Now;
            string t = clockMode ? H12(pc) + ":" + pc.Second.ToString("00")
                                 : Span(up ? now - ev[focus] : ev[focus] - now, up);
            Txt(g, t, fTimer, false, new RectangleF(S(6) + listW + S(16), 0, rightW, H), FTimer);
        }

        // One picture is kept for the life of the widget. Windows reads the same memory we draw into, so nothing is copied.
        // The prayer list is redrawn only when it changes; each second only the timer part is.
        Bitmap frame;
        Graphics frameG;
        IntPtr frameDC, frameBmp, frameOld;
        int listFocus = -1;      // what the list in the picture shows; -1 = draw it again

        void NewFrame()
        {
            FreeFrame();
            N.BITMAPINFO bi = new N.BITMAPINFO();
            bi.Size = 40; bi.W = W; bi.H = -H; bi.Planes = 1; bi.Bits = 32;
            IntPtr bits;
            frameDC = N.CreateCompatibleDC(IntPtr.Zero);
            frameBmp = N.CreateDIBSection(frameDC, ref bi, 0, out bits, IntPtr.Zero, 0);
            if (frameBmp == IntPtr.Zero) { FreeFrame(); return; }
            frameOld = N.SelectObject(frameDC, frameBmp);
            frame = new Bitmap(W, H, W * 4, PixelFormat.Format32bppPArgb, bits);
            frameG = Graphics.FromImage(frame);
            frameG.SmoothingMode = SmoothingMode.AntiAlias;
            frameG.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            listFocus = -1;
        }

        void FreeFrame()
        {
            if (frameG != null) { frameG.Dispose(); frameG = null; }
            if (frame != null) { frame.Dispose(); frame = null; }
            if (frameBmp != IntPtr.Zero) { N.SelectObject(frameDC, frameOld); N.DeleteObject(frameBmp); frameBmp = IntPtr.Zero; }
            if (frameDC != IntPtr.Zero) { N.DeleteDC(frameDC); frameDC = IntPtr.Zero; }
        }

        void Render()
        {
            if (!IsHandleCreated || W <= 0 || H <= 0) return;
            if (frame == null || frame.Width != W || frame.Height != H) NewFrame();
            if (frame == null) return;

            DateTime now = Clock();
            EnsureTimes(now);
            bool up;
            int focus = Focus(now, out up);
            Color back = Color.FromArgb(1, 0, 0, 0); // nearly invisible, but catches the mouse
            if (focus != listFocus)
            {
                frameG.ResetClip();
                frameG.Clear(back);
                DrawList(frameG, focus);
                listFocus = focus;
                int tx = (int)(S(6) + listW + S(8));
                frameG.SetClip(new Rectangle(tx, 0, W - tx, H));
            }
            else frameG.Clear(back); // only the timer part, because of the clip
            DrawTimer(frameG, now, focus, up);
            frameG.Flush(FlushIntention.Sync);

            N.SIZE sz = new N.SIZE(W, H);
            N.POINT from = new N.POINT(0, 0), dst = new N.POINT(Left, Top);
            N.BLEND bl = new N.BLEND(); bl.Op = 0; bl.Alpha = 255; bl.Format = 1;
            N.UpdateLayeredWindow(Handle, IntPtr.Zero, ref dst, ref sz, frameDC, ref from, 0, ref bl, 2);
            UpdateTip();
        }

#if SHOTS
        // Renders the widget to a transparent PNG (used for the README images).
        Bar(float scale, int rowsWanted, bool prev)
        {
            headless = true;
            sc = scale;
            famM = LoadFamily(pfcM, "Tajawal-Medium.ttf");
            famB = LoadFamily(pfcB, "Tajawal-Bold.ttf");
            rows = rowsWanted; showPrev = prev;
            H = S(48);
            Relayout();
        }

        public static void Shot(string path, int rowsWanted, bool prev, float scale)
        {
            Bar b = new Bar(scale, rowsWanted, prev);
            using (Bitmap bmp = new Bitmap(b.W, b.H, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    b.Draw(g);
                }
                bmp.Save(path, ImageFormat.Png);
            }
        }
#endif

        // Not OnFormClosing: that also runs when a shutdown is asked for and then cancelled.
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            FreeFrame();
            base.OnFormClosed(e);
        }
    }

    static class Program
    {
        public static readonly int ShowMessage = N.RegisterWindowMessage("Saff_Show");

        [STAThread]
        static void Main(string[] args)
        {
#if SHOTS
            if (args.Length >= 5 && args[0] == "--shot")
            {
                Bar.Shot(args[1], int.Parse(args[2]), args[3] == "1", float.Parse(args[4], CultureInfo.InvariantCulture));
                return;
            }
#endif
            bool created;
            using (Mutex m = new Mutex(true, "Saff_SingleInstance", out created))
            {
                if (!created) { Bar.WakeOther(); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                // Holding the old version's lock too stops it from starting next to us.
                bool alone;
                using (Mutex old = new Mutex(false, Old.Mutex, out alone))
                {
                    if (!alone) Bar.CloseOld();
                    Application.Run(new Bar());
                }
            }
        }
    }
}
