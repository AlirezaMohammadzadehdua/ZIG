using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ZigApp
{
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string exePath = Assembly.GetExecutingAssembly().Location;
            string localDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZIG");
            string installedExe = Path.Combine(localDir, "ZIG.exe");

            // نصب یا به‌روزرسانی خودکار در LocalAppData و ثبت در Startup
            if (!string.Equals(exePath, installedExe, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    Directory.CreateDirectory(localDir);

                    // بستن نسخه در حال اجرا تا فایل نصب‌شده قفل نباشد
                    try
                    {
                        foreach (Process p in Process.GetProcessesByName("ZIG"))
                        {
                            if (p.Id == Process.GetCurrentProcess().Id) continue;
                            try
                            {
                                p.Kill();
                                p.WaitForExit(3000);
                            }
                            catch { }
                        }
                    }
                    catch { }

                    bool copied = false;
                    long srcLen = new FileInfo(exePath).Length;
                    for (int attempt = 0; attempt < 12; attempt++)
                    {
                        try
                        {
                            File.Copy(exePath, installedExe, true);
                            if (new FileInfo(installedExe).Length == srcLen) { copied = true; break; }
                        }
                        catch { }
                        Thread.Sleep(250);
                    }
                    if (!copied) throw new IOException("copy failed");

                    string srcDir = Path.GetDirectoryName(exePath);
                    string srcEvents = Path.Combine(srcDir, "events.txt");
                    if (File.Exists(srcEvents))
                    {
                        string dstEvents = Path.Combine(localDir, "events.txt");
                        if (!File.Exists(dstEvents)) File.Copy(srcEvents, dstEvents, true);
                    }
                    string srcFonts = Path.Combine(srcDir, "fonts");
                    if (Directory.Exists(srcFonts))
                    {
                        string dstFonts = Path.Combine(localDir, "fonts");
                        if (!Directory.Exists(dstFonts))
                        {
                            Directory.CreateDirectory(dstFonts);
                            foreach (string f in Directory.GetFiles(srcFonts))
                                File.Copy(f, Path.Combine(dstFonts, Path.GetFileName(f)), true);
                        }
                    }

                    using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                    {
                        if (rk != null)
                        {
                            rk.SetValue("ZIG", "\"" + installedExe + "\" --startup");
                        }
                    }

                    ProcessStartInfo psi = new ProcessStartInfo(installedExe, "--startup");
                    psi.UseShellExecute = false;
                    psi.WorkingDirectory = localDir;
                    Process.Start(psi);
                    return;
                }
                catch { }
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "ZigApp_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew) return;
                Application.Run(new TrayAppContext(localDir));
            }
        }
    }

    public static class Native
    {
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        public struct RECT { public int Left, Top, Right, Bottom; }

        public static void KeepTopMost(IntPtr hwnd)
        {
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        public static void KillTaskbarTooltips(Rectangle screenBounds)
        {
            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (!IsWindowVisible(hWnd)) return true;
                StringBuilder sb = new StringBuilder(128);
                GetClassName(hWnd, sb, 128);
                string cls = sb.ToString().ToLowerInvariant();
                if (cls == "tooltips_class32" || cls == "#32768" || cls.Contains("tooltip"))
                {
                    RECT r;
                    if (GetWindowRect(hWnd, out r))
                    {
                        int w = r.Right - r.Left;
                        int h = r.Bottom - r.Top;
                        if (w > 0 && h > 0 && w < 380 && h < 130 &&
                            r.Right >= screenBounds.Right - 480 &&
                            r.Bottom >= screenBounds.Bottom - 180)
                        {
                            ShowWindow(hWnd, 0);
                        }
                    }
                }
                return true;
            }, IntPtr.Zero);
        }
    }

    // Cyberpunk palette + small drawing helpers shared by popup and dialog
    public static class Cyber
    {
        public static readonly Color BgTop = Color.FromArgb(13, 16, 36);
        public static readonly Color BgBot = Color.FromArgb(4, 7, 16);
        public static readonly Color Cyan = Color.FromArgb(0, 240, 255);
        public static readonly Color Magenta = Color.FromArgb(255, 46, 151);
        public static readonly Color Purple = Color.FromArgb(123, 47, 255);
        public static readonly Color Lime = Color.FromArgb(61, 255, 162);
        public static readonly Color Amber = Color.FromArgb(255, 176, 0);
        public static readonly Color Text = Color.FromArgb(236, 245, 255);
        public static readonly Color Dim = Color.FromArgb(126, 150, 184);
        public static readonly Color Dark = Color.FromArgb(6, 10, 22);

        public static Color A(Color c, int a)
        {
            if (a < 0) a = 0;
            if (a > 255) a = 255;
            return Color.FromArgb(a, c.R, c.G, c.B);
        }

        // Octagon-like slab: top-left and bottom-right corners are cut at 45 degrees
        public static GraphicsPath Chamfer(RectangleF r, float cut)
        {
            float c = cut;
            if (c * 2f > r.Width) c = r.Width / 2f;
            if (c * 2f > r.Height) c = r.Height / 2f;
            PointF[] pts = new PointF[]
            {
                new PointF(r.Left + c, r.Top),
                new PointF(r.Right, r.Top),
                new PointF(r.Right, r.Bottom - c),
                new PointF(r.Right - c, r.Bottom),
                new PointF(r.Left, r.Bottom),
                new PointF(r.Left, r.Top + c)
            };
            GraphicsPath p = new GraphicsPath();
            p.AddPolygon(pts);
            p.CloseFigure();
            return p;
        }

        // Crisp GDI text (opaque color), right aligned in RTL
        public static void TextRtl(Graphics g, string text, Font font, Color color, Rectangle rect, bool center, bool ellipsis)
        {
            TextFormatFlags flags = TextFormatFlags.RightToLeft | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            flags |= center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Right;
            if (ellipsis) flags |= TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g, text, font, rect, color, flags);
        }

        // GDI+ text with real alpha, right aligned in RTL (used for glow layers and RGB split)
        public static void StrRtl(Graphics g, string text, Font font, Color color, RectangleF rect, bool center, bool ellipsis)
        {
            using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.DirectionRightToLeft))
            {
                sf.Alignment = center ? StringAlignment.Center : StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = ellipsis ? StringTrimming.EllipsisCharacter : StringTrimming.None;
                using (SolidBrush b = new SolidBrush(color)) g.DrawString(text, font, b, rect, sf);
            }
        }

        // GDI+ text with real alpha, left aligned (for small latin labels)
        public static void StrLtr(Graphics g, string text, Font font, Color color, RectangleF rect, bool center)
        {
            using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap))
            {
                sf.Alignment = center ? StringAlignment.Center : StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                using (SolidBrush b = new SolidBrush(color)) g.DrawString(text, font, b, rect, sf);
            }
        }

        public static void GlowRtl(Graphics g, string text, Font font, Color glow, RectangleF rect, bool center, float spread, int alpha)
        {
            if (spread < 0.5f) spread = 0.5f;
            StrRtl(g, text, font, A(glow, alpha), new RectangleF(rect.X - spread, rect.Y, rect.Width, rect.Height), center, true);
            StrRtl(g, text, font, A(glow, alpha), new RectangleF(rect.X + spread, rect.Y, rect.Width, rect.Height), center, true);
            StrRtl(g, text, font, A(glow, (int)(alpha * 1.15)), new RectangleF(rect.X, rect.Y - spread, rect.Width, rect.Height), center, true);
            StrRtl(g, text, font, A(glow, (int)(alpha * 1.15)), new RectangleF(rect.X, rect.Y + spread, rect.Width, rect.Height), center, true);
        }
    }

    public class NoActivateForm : Form
    {
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0021) { m.Result = (IntPtr)3; return; } // WM_MOUSEACTIVATE
            base.WndProc(ref m);
        }
    }

    public class ShieldForm : NoActivateForm
    {
        public event EventHandler ClickForward;
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            this.Hide();
            Application.DoEvents();
            Thread.Sleep(35);
            if (ClickForward != null) ClickForward(this, EventArgs.Empty);
            uint flagDown = (e.Button == MouseButtons.Right) ? 0x0008u : 0x0002u;
            uint flagUp = (e.Button == MouseButtons.Right) ? 0x0010u : 0x0004u;
            Native.mouse_event(flagDown, 0, 0, 0, UIntPtr.Zero);
            Thread.Sleep(20);
            Native.mouse_event(flagUp, 0, 0, 0, UIntPtr.Zero);
        }
        protected override void OnPaint(PaintEventArgs e) { }
    }

    public class EventInfo
    {
        public string Tag;
        public string Text;
        public string Time = "";
        public string Key = "";
        public bool Builtin = false;
        public bool Holiday = false;
        public string SourceLine = "";
    }

    public class EventEventArgs : EventArgs
    {
        public EventInfo Event;
    }

    // Official lunar (Hijri) calendar of Iran.
    // Each entry is the Gregorian date of the 1st of a lunar month, 12 entries per lunar year,
    // starting at FirstYear month 1. Source: Calendar Center of the Institute of Geophysics,
    // University of Tehran (official Iranian calendar). Outside this range the tabular .NET
    // Hijri calendar is used as a fallback, one day back.
    public static class IranHijri
    {
        public const int FirstYear = 1444;
        private static readonly string[] Starts = {
            "2022-07-30", "2022-08-29", "2022-09-28", "2022-10-27", "2022-11-26", "2022-12-25",
            "2023-01-23", "2023-02-22", "2023-03-23", "2023-04-22", "2023-05-21", "2023-06-20",
            "2023-07-19", "2023-08-18", "2023-09-17", "2023-10-17", "2023-11-15", "2023-12-15",
            "2024-01-13", "2024-02-11", "2024-03-12", "2024-04-10", "2024-05-10", "2024-06-08",
            "2024-07-07", "2024-08-06", "2024-09-05", "2024-10-05", "2024-11-03", "2024-12-03",
            "2025-01-02", "2025-01-31", "2025-03-02", "2025-03-31", "2025-04-29", "2025-05-28",
            "2025-06-27", "2025-07-26", "2025-08-25", "2025-09-24", "2025-10-23", "2025-11-22",
            "2025-12-22", "2026-01-21", "2026-02-19", "2026-03-21", "2026-04-19", "2026-05-18",
            "2026-06-16", "2026-07-16", "2026-08-14", "2026-09-13", "2026-10-12", "2026-11-11",
            "2026-12-11", "2027-01-10", "2027-02-08", "2027-03-10", "2027-04-09", "2027-05-08",
            "2027-06-07", "2027-07-06", "2027-08-04", "2027-09-03", "2027-10-02", "2027-11-01",
            "2027-11-30", "2027-12-30", "2028-01-29", "2028-02-27", "2028-03-28", "2028-04-26",
            "2028-05-26", "2028-06-24", "2028-07-24", "2028-08-22", "2028-09-21", "2028-10-20",
            "2028-11-19", "2028-12-18", "2029-01-16", "2029-02-15", "2029-03-17", "2029-04-15"
        };
        private static readonly DateTime[] Dates;

        static IranHijri()
        {
            Dates = new DateTime[Starts.Length];
            for (int i = 0; i < Starts.Length; i++)
                Dates[i] = DateTime.ParseExact(Starts[i], "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static void GetDate(DateTime d, out int year, out int month, out int day)
        {
            d = d.Date;
            int lo = 0, hi = Dates.Length - 1, idx = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (Dates[mid] <= d) { idx = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            // The last table entry has no following month start, so it is left to the fallback.
            if (idx >= 0 && idx < Dates.Length - 1)
            {
                year = FirstYear + idx / 12;
                month = idx % 12 + 1;
                day = (d - Dates[idx]).Days + 1;
                return;
            }
            try
            {
                HijriCalendar h = new HijriCalendar();
                h.HijriAdjustment = -1;
                year = h.GetYear(d);
                month = h.GetMonth(d);
                day = h.GetDayOfMonth(d);
            }
            catch
            {
                HijriCalendar h2 = new HijriCalendar();
                year = h2.GetYear(d);
                month = h2.GetMonth(d);
                day = h2.GetDayOfMonth(d);
            }
        }

        public static bool IsLastDayOfMonth(DateTime d)
        {
            int y1, m1, d1, y2, m2, d2;
            GetDate(d.Date, out y1, out m1, out d1);
            GetDate(d.Date.AddDays(1), out y2, out m2, out d2);
            return y1 != y2 || m1 != m2;
        }

        public static int GetMonthLength(int year, int month)
        {
            int idx = (year - FirstYear) * 12 + (month - 1);
            if (idx >= 0 && idx + 1 < Dates.Length)
                return (Dates[idx + 1] - Dates[idx]).Days;
            return (month % 2 == 1) ? 30 : 29;
        }
    }

    // ===================== Hover popup (cyberpunk HUD) =====================
    public class PopupForm : NoActivateForm
    {
        private float scale;
        private FontFamily family;
        private FontFamily techFamily;
        private Font fMicro, fMicroTech, fClock, fTitle, fHijri, fMetaTech, fSec, fEvent, fBadge, fMore, fBtn, fChip, fLink;
        private const string RepoUrl = "https://github.com/AlirezaMohammadzadehdua/ZIG";
        private const string RepoLabel = "ZIG";

        private string jDateStr = "";
        private string hDateStr = "";
        private string gDateStr = "";
        private string clockStr = "";
        private List<EventInfo> events = new List<EventInfo>();

        private Rectangle addBtnRect = Rectangle.Empty;
        private Rectangle linkRect = Rectangle.Empty;
        private Rectangle upcomingRect = Rectangle.Empty;
        private bool linkHover = false;
        private bool upcomingHover = false;

        public event EventHandler UpcomingClicked;
        private List<Rectangle> delRects = new List<Rectangle>();
        private List<int> delIdx = new List<int>();
        private List<Rectangle> editRects = new List<Rectangle>();
        private List<int> editIdx = new List<int>();
        private int hoverDel = -1;
        private int hoverEdit = -1;
        private bool addHover = false;
        private int frame = 0;

        public event EventHandler AddEventClicked;
        public event EventHandler<EventEventArgs> DeleteEventClicked;
        public event EventHandler<EventEventArgs> EditEventClicked;

        private int S(float v) { return (int)Math.Round(v * scale); }

        public PopupForm(float dpiScale, FontFamily fontFamily, FontFamily techFontFamily)
        {
            this.scale = dpiScale;
            this.family = fontFamily;
            this.techFamily = techFontFamily;
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.BackColor = Cyber.BgBot;

            fMicro = new Font(family, 8.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fMicroTech = new Font(techFamily, 9.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fClock = new Font(techFamily, 26f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fTitle = new Font(family, 21f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fHijri = new Font(family, 13f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fMetaTech = new Font(techFamily, 10.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fLink = new Font(techFamily, 9.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fSec = new Font(family, 13.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fEvent = new Font(family, 13.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            fBadge = new Font(family, 11f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fMore = new Font(family, 11.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            fBtn = new Font(family, 13.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fChip = new Font(techFamily, 11.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        public void ResetAnimation()
        {
            frame = 0;
            Invalidate();
        }

        public void Step()
        {
            frame++;
            Invalidate();
        }

        public void UpdateContent(DateTime now, Dictionary<string, List<EventInfo>> dict)
        {
            PersianCalendar faCal = new PersianCalendar();

            int jy = faCal.GetYear(now), jm = faCal.GetMonth(now), jd = faCal.GetDayOfMonth(now);
            int hy, hm, hd;
            IranHijri.GetDate(now, out hy, out hm, out hd);
            int gy = now.Year, gm = now.Month, gd = now.Day;

            string[] faMonths = { "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند" };
            string[] hMonths = { "محرم", "صفر", "ربیع\u200cالاول", "ربیع\u200cالثانی", "جمادی\u200cالاول", "جمادی\u200cالثانی", "رجب", "شعبان", "رمضان", "شوال", "ذی\u200cالقعده", "ذی\u200cالحجه" };

            string wd = "";
            switch (now.DayOfWeek)
            {
                case DayOfWeek.Sunday: wd = "یکشنبه"; break;
                case DayOfWeek.Monday: wd = "دوشنبه"; break;
                case DayOfWeek.Tuesday: wd = "سه\u200cشنبه"; break;
                case DayOfWeek.Wednesday: wd = "چهارشنبه"; break;
                case DayOfWeek.Thursday: wd = "پنجشنبه"; break;
                case DayOfWeek.Friday: wd = "جمعه"; break;
                case DayOfWeek.Saturday: wd = "شنبه"; break;
            }

            jDateStr = wd + "، " + FaNum(jd.ToString()) + " " + faMonths[jm - 1] + " " + FaNum(jy.ToString());
            hDateStr = "قمری: " + FaNum(hd.ToString()) + " " + hMonths[hm - 1] + " " + FaNum(hy.ToString());
            gDateStr = "GREG " + gy.ToString("0000") + "/" + gm.ToString("00") + "/" + gd.ToString("00");
            clockStr = now.ToString("HH:mm");

            events.Clear();
            List<EventInfo> timed = new List<EventInfo>();
            List<EventInfo> untimed = new List<EventInfo>();
            List<string> keys = new List<string>();
            keys.Add("H:" + hm + "/" + hd);
            // شهادت امام رضا (ع) = آخر ماه صفر (۲۹ یا ۳۰)
            if (hm == 2 && hd >= 29 && IranHijri.IsLastDayOfMonth(now.Date)) keys.Add("H:2/30");
            keys.Add(jm + "/" + jd);
            keys.Add("G:" + gm + "/" + gd);
            foreach (string k in keys)
            {
                List<EventInfo> list;
                if (dict.TryGetValue(k, out list))
                {
                    foreach (EventInfo ev in list)
                    {
                        EventInfo copy = new EventInfo { Tag = ev.Tag, Text = ev.Text, Time = ev.Time, Key = ev.Key, Builtin = ev.Builtin, Holiday = ev.Holiday, SourceLine = ev.SourceLine };
                        if (copy.Time.Length > 0) timed.Add(copy);
                        else untimed.Add(copy);
                    }
                }
            }
            timed.Sort(delegate(EventInfo a, EventInfo b) { return string.CompareOrdinal(a.Time, b.Time); });
            events.AddRange(timed);
            events.AddRange(untimed);

            int rows = events.Count == 0 ? 1 : Math.Min(events.Count, 3) + (events.Count > 3 ? 1 : 0);
            int newW = S(392);
            int newH = S(266 + rows * 40);

            if (ClientSize.Width != newW || ClientSize.Height != newH)
            {
                ClientSize = new Size(newW, newH);
                using (GraphicsPath p = Cyber.Chamfer(new RectangleF(0, 0, newW, newH), 16 * scale))
                {
                    Region = new Region(p);
                }
            }
            addBtnRect = new Rectangle(S(18), newH - S(76), newW - S(36), S(40));
            // footer link covers the whole "made with <heart> ZIG" phrase
            Size preSize = TextRenderer.MeasureText("made with", fLink, new Size(int.MaxValue, 1000), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            Size brandSize = TextRenderer.MeasureText(RepoLabel, fLink, new Size(int.MaxValue, 1000), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int fGap = S(6);
            int fHeart = S(11);
            int fTotal = preSize.Width + fGap + fHeart + fGap + brandSize.Width;
            int fStart = S(18) + (newW - S(36) - fTotal) / 2;
            linkRect = new Rectangle(fStart, newH - S(32), fTotal, S(20));
            // size the "روزهای آینده" link to its text so its left edge sits on the content margin
            Size upSize = TextRenderer.MeasureText("روزهای آینده ›", fMore, new Size(int.MaxValue, 1000), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            upcomingRect = new Rectangle(S(18), S(119), Math.Max(S(90), upSize.Width + S(4)), S(26));
            Invalidate();
        }

        public static string FaNum(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c >= '0' && c <= '9') sb.Append((char)(c - '0' + 0x06F0));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private void DrawPencil(Graphics g, Rectangle r, Color c)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            float u = r.Width * 0.19f;
            using (Pen p = new Pen(c, Math.Max(1.6f, 2f * scale)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, cx - u * 0.75f, cy + u * 0.75f, cx + u * 1.05f, cy - u * 1.05f);
                g.DrawLine(p, cx - u * 1.35f, cy + u * 1.35f, cx - u * 0.55f, cy + u * 0.95f);
            }
        }

        private void DrawHeart(Graphics g, RectangleF r, Color c)
        {
            // clean symmetric heart: two round lobes on top, one tip at the bottom
            float w = r.Width, h = r.Height;
            float cx = r.X + w * 0.5f, top = r.Y, bot = r.Y + h;
            float ly = r.Y + h * 0.30f, ny = r.Y + h * 0.26f;
            using (GraphicsPath p = new GraphicsPath())
            {
                p.StartFigure();
                p.AddBezier(cx, bot, cx - w * 0.40f, bot - h * 0.16f, r.X, r.Y + h * 0.56f, r.X, ly);
                p.AddBezier(r.X, ly, r.X, r.Y + h * 0.04f, cx - w * 0.26f, r.Y - h * 0.02f, cx, ny);
                p.AddBezier(cx, ny, cx + w * 0.26f, r.Y - h * 0.02f, r.X + w, r.Y + h * 0.04f, r.X + w, ly);
                p.AddBezier(r.X + w, ly, r.X + w, r.Y + h * 0.56f, cx + w * 0.40f, bot - h * 0.16f, cx, bot);
                p.CloseFigure();
                using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
            }
        }

        private void DrawTech(Graphics g, string text, Font font, Color glow, Color main, Rectangle rect, int glowAlpha, float spread)
        {
            if (glowAlpha > 0)
            {
                Cyber.StrLtr(g, text, font, Cyber.A(glow, glowAlpha), new RectangleF(rect.X - spread, rect.Y, rect.Width, rect.Height), true);
                Cyber.StrLtr(g, text, font, Cyber.A(glow, glowAlpha), new RectangleF(rect.X + spread, rect.Y, rect.Width, rect.Height), true);
                Cyber.StrLtr(g, text, font, Cyber.A(glow, glowAlpha), new RectangleF(rect.X, rect.Y - spread, rect.Width, rect.Height), true);
                Cyber.StrLtr(g, text, font, Cyber.A(glow, glowAlpha), new RectangleF(rect.X, rect.Y + spread, rect.Width, rect.Height), true);
            }
            TextRenderer.DrawText(g, text, font, rect, main, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = addBtnRect.Contains(e.Location);
            bool lh = linkRect.Contains(e.Location);
            bool uh = upcomingRect.Contains(e.Location);
            int hd = -1;
            for (int i = 0; i < delRects.Count; i++)
            {
                if (delRects[i].Contains(e.Location)) { hd = delIdx[i]; break; }
            }
            int he = -1;
            for (int i = 0; i < editRects.Count; i++)
            {
                if (editRects[i].Contains(e.Location)) { he = editIdx[i]; break; }
            }
            if (h != addHover || hd != hoverDel || he != hoverEdit || lh != linkHover || uh != upcomingHover)
            {
                addHover = h;
                hoverDel = hd;
                hoverEdit = he;
                linkHover = lh;
                upcomingHover = uh;
                this.Cursor = (h || lh || uh || hd >= 0 || he >= 0) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (addHover || hoverDel >= 0 || hoverEdit >= 0 || linkHover || upcomingHover)
            {
                addHover = false;
                hoverDel = -1;
                hoverEdit = -1;
                linkHover = false;
                upcomingHover = false;
                this.Cursor = Cursors.Default;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (addBtnRect.Contains(e.Location))
                {
                    if (AddEventClicked != null) AddEventClicked(this, EventArgs.Empty);
                    return;
                }
                if (linkRect.Contains(e.Location))
                {
                    try { Process.Start(RepoUrl); } catch { }
                    return;
                }
                if (upcomingRect.Contains(e.Location))
                {
                    if (UpcomingClicked != null) UpcomingClicked(this, EventArgs.Empty);
                    return;
                }
                for (int k = 0; k < delRects.Count; k++)
                {
                    if (delRects[k].Contains(e.Location))
                    {
                        int ei = delIdx[k];
                        if (ei >= 0 && ei < events.Count && DeleteEventClicked != null)
                            DeleteEventClicked(this, new EventEventArgs { Event = events[ei] });
                        return;
                    }
                }
                for (int k = 0; k < editRects.Count; k++)
                {
                    if (editRects[k].Contains(e.Location))
                    {
                        int ei = editIdx[k];
                        if (ei >= 0 && ei < events.Count && EditEventClicked != null)
                            EditEventClicked(this, new EventEventArgs { Event = events[ei] });
                        return;
                    }
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            int w = ClientSize.Width;
            int h = ClientSize.Height;
            float pulse = (float)((Math.Sin(frame * 0.11) + 1.0) / 2.0);
            float gphase = Math.Max(0f, 1f - frame / 16f);

            using (GraphicsPath shape = Cyber.Chamfer(new RectangleF(0, 0, w, h), 16 * scale))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, w, h), Cyber.BgTop, Cyber.BgBot, LinearGradientMode.Vertical))
                {
                    g.FillPath(bg, shape);
                }

                Region oldClip = g.Clip;
                g.SetClip(shape, CombineMode.Intersect);

                // neon grid
                int step = Math.Max(4, S(24));
                using (Pen grid = new Pen(Cyber.A(Cyber.Cyan, 10), 1f))
                {
                    for (int x = step; x < w; x += step) g.DrawLine(grid, x, 0, x, h);
                    for (int y = step; y < h; y += step) g.DrawLine(grid, 0, y, w, y);
                }
                // static scanlines
                using (Pen sl = new Pen(Cyber.A(Color.FromArgb(170, 220, 255), 6), 1f))
                {
                    int st = Math.Max(2, S(3));
                    for (int y = 0; y < h; y += st) g.DrawLine(sl, 0, y, w, y);
                }
                // moving scan band
                float bandH = 60 * scale;
                float total = h + bandH;
                float bandY = ((frame * 2.0f * scale) % total) - bandH;
                RectangleF bandRect = new RectangleF(0, bandY, w, bandH);
                using (LinearGradientBrush band = new LinearGradientBrush(new RectangleF(0, 0, w, bandH), Color.FromArgb(0, 0, 240, 255), Color.FromArgb(0, 0, 240, 255), LinearGradientMode.Vertical))
                {
                    ColorBlend cb = new ColorBlend(3);
                    cb.Colors = new Color[] { Color.FromArgb(0, 0, 240, 255), Color.FromArgb(26, 0, 240, 255), Color.FromArgb(0, 0, 240, 255) };
                    cb.Positions = new float[] { 0f, 0.5f, 1f };
                    band.InterpolationColors = cb;
                    g.FillRectangle(band, bandRect);
                }

                g.Clip = oldClip;

                using (Pen glow = new Pen(Cyber.A(Cyber.Cyan, 26), 7 * scale)) g.DrawPath(glow, shape);
                using (Pen glow2 = new Pen(Cyber.A(Cyber.Cyan, 55), 3.5f * scale)) g.DrawPath(glow2, shape);
                using (Pen edge = new Pen(Cyber.A(Cyber.Cyan, 160 + (int)(85 * pulse)), 1.5f * scale)) g.DrawPath(edge, shape);
            }

            // top neon bar
            RectangleF bar = new RectangleF(24 * scale, 4 * scale, w - 48 * scale, 2.2f * scale);
            using (LinearGradientBrush lb = new LinearGradientBrush(bar, Cyber.Cyan, Cyber.Magenta, 0f))
            {
                ColorBlend cb2 = new ColorBlend(3);
                cb2.Colors = new Color[] { Cyber.Cyan, Cyber.Magenta, Cyber.Cyan };
                cb2.Positions = new float[] { 0f, 0.55f, 1f };
                lb.InterpolationColors = cb2;
                g.FillRectangle(lb, bar);
            }

            // micro header (tech font)
            Cyber.StrLtr(g, "ZIG//OS  v3.0", fMicroTech, Cyber.A(Cyber.Cyan, 170), new RectangleF(20 * scale, 12 * scale, 200 * scale, 16 * scale), false);
            Cyber.StrLtr(g, "● LIVE", fMicroTech, Cyber.A(Cyber.Magenta, 100 + (int)(130 * pulse)), new RectangleF(w - 100 * scale, 12 * scale, 80 * scale, 16 * scale), true);

            // clock pill - tech font, latin digits
            int pillW = S(116);
            int pillH = S(46);
            int pillX = w - S(18) - pillW;
            int pillY = S(30);
            using (GraphicsPath pill = Cyber.Chamfer(new RectangleF(pillX, pillY, pillW, pillH), 10 * scale))
            {
                using (SolidBrush pb = new SolidBrush(Color.FromArgb(242, 6, 11, 24))) g.FillPath(pb, pill);
                using (Pen pg = new Pen(Cyber.A(Cyber.Cyan, 40), 4 * scale)) g.DrawPath(pg, pill);
                using (Pen pb2 = new Pen(Cyber.A(Cyber.Cyan, 185 + (int)(65 * pulse)), 1.5f * scale)) g.DrawPath(pb2, pill);
            }
            DrawTech(g, clockStr, fClock, Cyber.Cyan, Color.FromArgb(196, 253, 255), new Rectangle(pillX, pillY, pillW, pillH), 85, 2.4f * scale);

            // date title with glitch-in RGB split
            int dateX = S(18);
            int dateW = pillX - S(12) - dateX;
            Rectangle titleRect = new Rectangle(dateX, S(28), dateW, S(50));
            if (gphase > 0.01f)
            {
                int dx = (int)Math.Round(4 * scale * gphase);
                Cyber.StrRtl(g, jDateStr, fTitle, Cyber.A(Cyber.Magenta, (int)(190 * gphase)), new RectangleF(titleRect.X + dx, titleRect.Y, titleRect.Width, titleRect.Height), false, true);
                Cyber.StrRtl(g, jDateStr, fTitle, Cyber.A(Cyber.Cyan, (int)(190 * gphase)), new RectangleF(titleRect.X - dx, titleRect.Y, titleRect.Width, titleRect.Height), false, true);
            }
            Cyber.GlowRtl(g, jDateStr, fTitle, Cyber.Cyan, new RectangleF(titleRect.X, titleRect.Y, titleRect.Width, titleRect.Height), false, 1.2f * scale, 34);
            Cyber.TextRtl(g, jDateStr, fTitle, Color.FromArgb(242, 250, 255), titleRect, false, true);

            // meta: Hijri (neon green) + Gregorian (violet)
            int metaY = S(86);
            int metaH = S(24);
            Size hSize = TextRenderer.MeasureText(g, hDateStr, fHijri, new Size(int.MaxValue, metaH), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int hX = w - S(18) - hSize.Width - S(2);
            Cyber.GlowRtl(g, hDateStr, fHijri, Cyber.Lime, new RectangleF(hX, metaY, hSize.Width + 6 * scale, metaH), false, 1.5f * scale, 40);
            Cyber.TextRtl(g, hDateStr, fHijri, Cyber.Lime, new Rectangle(hX, metaY, hSize.Width + S(4), metaH), false, false);
            int gRight = hX - S(10);
            int gLeft = S(18);
            int gW = gRight - gLeft;
            if (gW > S(40))
                Cyber.StrLtr(g, gDateStr, fMetaTech, Color.FromArgb(168, 152, 255), new RectangleF(gLeft, metaY - S(1), gW, metaH), false);

            // divider
            using (Pen div = new Pen(Cyber.A(Cyber.Cyan, 70), 1f * scale))
            {
                div.DashPattern = new float[] { 4f, 3f };
                g.DrawLine(div, 18 * scale, 116 * scale, w - 18 * scale, 116 * scale);
            }
            using (Pen divM = new Pen(Cyber.Magenta, 2f * scale))
            {
                g.DrawLine(divM, w - 60 * scale, 116 * scale, w - 18 * scale, 116 * scale);
            }

            // section header
            Cyber.TextRtl(g, "// مناسبت‌های امروز", fSec, Cyber.Magenta, new Rectangle(S(18), S(122), w - S(36), S(24)), false, false);
            if (upcomingHover)
            {
                using (SolidBrush ub = new SolidBrush(Cyber.A(Cyber.Amber, 30))) g.FillRectangle(ub, upcomingRect);
            }
            Cyber.TextRtl(g, "روزهای آینده ›", fMore, upcomingHover ? Color.White : Cyber.A(Cyber.Amber, 225), upcomingRect, false, false);

            // event rows
            delRects.Clear();
            delIdx.Clear();
            editRects.Clear();
            editIdx.Clear();
            int rowY = S(154);
            int rowH = S(40);
            int badgeW = S(56);
            int badgeH = S(24);
            int delW = S(24);
            int delH = S(24);
            if (events.Count == 0)
            {
                Cyber.TextRtl(g, "— هیچ رویدادی برای امروز ثبت نشده —", fEvent, Cyber.Dim, new Rectangle(S(18), rowY, w - S(36), S(34)), false, true);
                rowY += rowH;
            }
            else
            {
                int maxRows = Math.Min(events.Count, 3);
                for (int i = 0; i < maxRows; i++)
                {
                    EventInfo ev = events[i];
                    bool isH = ev.Tag == "قمری";
                    bool isG = ev.Tag == "میلادی";
                    Color accent = isH ? Cyber.Lime : (isG ? Cyber.Purple : Cyber.Amber);
                    bool delHot = (hoverDel == i);
                    bool editHot = (hoverEdit == i);

                    using (SolidBrush strip = new SolidBrush(delHot || editHot ? Cyber.A(Cyber.Magenta, 26) : Cyber.A(Cyber.Cyan, 16)))
                        g.FillRectangle(strip, 18 * scale, rowY + 3 * scale, w - 36 * scale, 34 * scale);
                    using (SolidBrush tick = new SolidBrush(accent))
                        g.FillRectangle(tick, w - 18 * scale - 2 * scale, rowY + 3 * scale, 2 * scale, 34 * scale);

                    // badge (right) - leave a gap so the accent bar stays outside the badge
                    int bx = w - S(18) - S(7) - badgeW;
                    int by = rowY + (rowH - badgeH) / 2;
                    using (GraphicsPath bp = Cyber.Chamfer(new RectangleF(bx, by, badgeW, badgeH), 6 * scale))
                    {
                        using (SolidBrush sb = new SolidBrush(Cyber.A(accent, 26))) g.FillPath(sb, bp);
                        using (Pen bpen = new Pen(Cyber.A(accent, 220), 1.2f * scale)) g.DrawPath(bpen, bp);
                    }
                    Cyber.TextRtl(g, ev.Tag, fBadge, accent, new Rectangle(bx, by, badgeW, badgeH), true, false);
                    int tagLeft = bx;
                    if (ev.Holiday)
                    {
                        int hbW = S(46), hbH = badgeH;
                        int hbx = bx - S(6) - hbW;
                        using (GraphicsPath hp = Cyber.Chamfer(new RectangleF(hbx, by, hbW, hbH), 6 * scale))
                        {
                            using (SolidBrush sb = new SolidBrush(Cyber.A(Cyber.Magenta, 46))) g.FillPath(sb, hp);
                            using (Pen hpen = new Pen(Cyber.A(Cyber.Magenta, 230), 1.2f * scale)) g.DrawPath(hpen, hp);
                        }
                        Cyber.TextRtl(g, "تعطیل", fBadge, Cyber.Magenta, new Rectangle(hbx, by, hbW, hbH), true, false);
                        tagLeft = hbx;
                    }

                    // delete button (far left) - only for user-added events; built-in calendar events are fixed
                    bool canDelete = !ev.Builtin;
                    int dx0 = S(18);
                    int dy0 = rowY + (rowH - delH) / 2;
                    int textLeft;
                    int chipOrigin;
                    if (canDelete)
                    {
                        Rectangle dr = new Rectangle(dx0, dy0, delW, delH);
                        delRects.Add(dr);
                        delIdx.Add(i);
                        using (GraphicsPath dp = Cyber.Chamfer(new RectangleF(dx0, dy0, delW, delH), 6 * scale))
                        {
                            using (SolidBrush sb = new SolidBrush(delHot ? Color.FromArgb(235, 255, 46, 151) : Color.FromArgb(230, 8, 14, 28))) g.FillPath(sb, dp);
                            using (Pen dpen = new Pen(Cyber.A(Cyber.Magenta, delHot ? 255 : 170), 1.2f * scale)) g.DrawPath(dpen, dp);
                        }
                        Cyber.TextRtl(g, "×", fBadge, delHot ? Color.White : Cyber.Magenta, dr, true, false);
                        // edit button next to delete
                        int ex0 = dx0 + delW + S(6);
                        Rectangle er = new Rectangle(ex0, dy0, delW, delH);
                        editRects.Add(er);
                        editIdx.Add(i);
                        using (GraphicsPath ep = Cyber.Chamfer(new RectangleF(ex0, dy0, delW, delH), 6 * scale))
                        {
                            using (SolidBrush sb = new SolidBrush(editHot ? Color.FromArgb(235, 0, 240, 255) : Color.FromArgb(230, 8, 14, 28))) g.FillPath(sb, ep);
                            using (Pen epen = new Pen(Cyber.A(Cyber.Cyan, editHot ? 255 : 170), 1.2f * scale)) g.DrawPath(epen, ep);
                        }
                        DrawPencil(g, er, editHot ? Cyber.Dark : Cyber.Cyan);
                        textLeft = ex0 + delW + S(8);
                        chipOrigin = ex0 + delW + S(6);
                    }
                    else
                    {
                        textLeft = dx0;
                        chipOrigin = dx0;
                    }
                    if (ev.Time.Length > 0)
                    {
                        int chipW = S(62);
                        int chipH = S(24);
                        int cx = chipOrigin;
                        int cy = rowY + (rowH - chipH) / 2;
                        using (GraphicsPath cp = Cyber.Chamfer(new RectangleF(cx, cy, chipW, chipH), 6 * scale))
                        {
                            using (SolidBrush sb = new SolidBrush(Color.FromArgb(230, 6, 12, 26))) g.FillPath(sb, cp);
                            using (Pen cpen = new Pen(Cyber.A(Cyber.Cyan, 200), 1.2f * scale)) g.DrawPath(cpen, cp);
                        }
                        DrawTech(g, ev.Time, fChip, Cyber.Cyan, Color.FromArgb(180, 252, 255), new Rectangle(cx, cy, chipW, chipH), 45, 1.2f * scale);
                        textLeft = cx + chipW + S(8);
                    }
                    int txW = tagLeft - S(10) - textLeft;
                    if (txW > 10)
                        Cyber.TextRtl(g, ev.Text, fEvent, Cyber.Text, new Rectangle(textLeft, rowY, txW, rowH), false, true);
                    rowY += rowH;
                }
                if (events.Count > 3)
                {
                    string more = "» و " + FaNum((events.Count - 3).ToString()) + " مورد دیگر";
                    Cyber.TextRtl(g, more, fMore, Cyber.Dim, new Rectangle(S(18), rowY, w - S(36), S(30)), false, true);
                    rowY += rowH;
                }
            }

            // day progress line
            int progY = rowY + S(8);
            int progH = S(24);
            DateTime nowT = DateTime.Now;
            double ratio = (nowT.Hour * 3600.0 + nowT.Minute * 60.0 + nowT.Second) / 86400.0;
            if (ratio < 0) ratio = 0;
            if (ratio > 1) ratio = 1;
            int labW = S(92);
            Cyber.TextRtl(g, "روند امروز", fMore, Cyber.Dim, new Rectangle(w - S(18) - labW, progY, labW, progH), false, false);
            int pctW = S(54);
            DrawTech(g, ((int)Math.Round(ratio * 100)).ToString() + "%", fMicroTech, Cyber.Cyan, Color.FromArgb(185, 250, 255), new Rectangle(S(18), progY, pctW, progH), 0, 1f);
            int barX = S(18) + pctW + S(6);
            int barRight = w - S(18) - labW - S(8);
            int barW = barRight - barX;
            int barH = S(8);
            if (barW > S(40))
            {
                int barY = progY + (progH - barH) / 2;
                using (GraphicsPath bp = Cyber.Chamfer(new RectangleF(barX, barY, barW, barH), barH / 2f))
                {
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(235, 8, 14, 28))) g.FillPath(sb, bp);
                    using (Pen pn = new Pen(Cyber.A(Cyber.Cyan, 110), 1f * scale)) g.DrawPath(pn, bp);
                }
                int fillW = (int)Math.Round(barW * ratio);
                if (fillW > 2)
                {
                    RectangleF fr = new RectangleF(barX, barY, Math.Max(fillW, barH), barH);
                    using (GraphicsPath fp = Cyber.Chamfer(fr, barH / 2f))
                    {
                        using (LinearGradientBrush fb = new LinearGradientBrush(fr, Cyber.Cyan, Cyber.Magenta, 0f)) g.FillPath(fb, fp);
                    }
                }
                using (Pen tickP = new Pen(Cyber.A(Color.FromArgb(6, 10, 22), 210), 1.5f * scale))
                {
                    for (int t = 1; t <= 3; t++)
                    {
                        float tx = barX + barW * t / 4f;
                        g.DrawLine(tickP, tx, barY, tx, barY + barH);
                    }
                }
            }

            // footer: add event button
            using (GraphicsPath btn = Cyber.Chamfer(new RectangleF(addBtnRect.X, addBtnRect.Y, addBtnRect.Width, addBtnRect.Height), 10 * scale))
            {
                if (addHover)
                {
                    using (LinearGradientBrush hb = new LinearGradientBrush(addBtnRect, Cyber.Magenta, Color.FromArgb(140, 60, 255), 0f)) g.FillPath(hb, btn);
                    using (Pen hg = new Pen(Cyber.A(Cyber.Magenta, 60), 5 * scale)) g.DrawPath(hg, btn);
                    using (Pen hp = new Pen(Color.FromArgb(255, 120, 200), 1.5f * scale)) g.DrawPath(hp, btn);
                }
                else
                {
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(235, 8, 18, 36))) g.FillPath(sb, btn);
                    using (Pen bp = new Pen(Cyber.A(Cyber.Cyan, 200), 1.4f * scale)) g.DrawPath(bp, btn);
                }
            }
            Cyber.TextRtl(g, "+ ثبت رویداد جدید", fBtn, addHover ? Color.White : Cyber.Cyan, addBtnRect, true, false);

            // footer: made with <heart> ZIG - the whole phrase is the link
            string footerPre = "made with";
            Size fpSize = TextRenderer.MeasureText(g, footerPre, fLink, new Size(int.MaxValue, linkRect.Height), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int fGap = S(6);
            int fHeart = S(11), fHeartH = S(10);
            int preX = linkRect.X;
            int heartX = preX + fpSize.Width + fGap;
            int brandX = heartX + fHeart + fGap;
            Size brandSize = TextRenderer.MeasureText(g, RepoLabel, fLink, new Size(int.MaxValue, linkRect.Height), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int brandW = brandSize.Width;
            TextFormatFlags fFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, footerPre, fLink, new Rectangle(preX, linkRect.Y, fpSize.Width, linkRect.Height), linkHover ? Color.White : Cyber.Dim, fFlags);
            RectangleF heartRect = new RectangleF(heartX, linkRect.Y + (linkRect.Height - fHeartH) / 2f, fHeart, fHeartH);
            DrawHeart(g, heartRect, linkHover ? Color.FromArgb(255, 130, 195) : Cyber.Magenta);
            Color lc = linkHover ? Color.White : Color.FromArgb(190, 252, 255);
            TextRenderer.DrawText(g, RepoLabel, fLink, new Rectangle(brandX, linkRect.Y, Math.Max(0, brandW), linkRect.Height), lc, fFlags);
            using (Pen ul = new Pen(Cyber.A(linkHover ? Color.White : Cyber.Cyan, linkHover ? 255 : 190), 1.2f * scale))
                g.DrawLine(ul, linkRect.X, linkRect.Bottom - S(2), brandX + brandW, linkRect.Bottom - S(2));
        }
    }

    public class UpcomingDay
    {
        public DateTime Date;
        public List<EventInfo> Events = new List<EventInfo>();
    }

    // ===================== Upcoming events window =====================
    public class UpcomingForm : Form
    {
        private float scale;
        private Font fTitle, fMicro, fDay, fSub, fTag, fEvent, fNote, fChip;
        private List<UpcomingDay> days = new List<UpcomingDay>();
        private List<UpcomingDay> allDays = new List<UpcomingDay>();
        private Rectangle closeRect;
        private Rectangle bodyRect;
        private bool closeHover = false;
        private int scrollY = 0;
        private int contentH = 0;
        private Panel searchHost;
        private TextBox txtSearch;
        private string query = "";
        private bool searchFocus = false;
        private List<Rectangle> delRects = new List<Rectangle>();
        private List<EventInfo> delEvents = new List<EventInfo>();
        private List<Rectangle> editRects = new List<Rectangle>();
        private List<EventInfo> editEvents = new List<EventInfo>();
        private Rectangle hoverDelRect = Rectangle.Empty;
        private Rectangle hoverEditRect = Rectangle.Empty;
        public event EventHandler<EventEventArgs> DeleteEventClicked;
        public event EventHandler<EventEventArgs> EditEventClicked;

        private static readonly string[] FaWeek = { "یکشنبه", "دوشنبه", "سه\u200cشنبه", "چهارشنبه", "پنجشنبه", "جمعه", "شنبه" };
        private static readonly string[] FaMonths = { "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند" };
        private static readonly string[] HMonths = { "محرم", "صفر", "ربیع\u200cالاول", "ربیع\u200cالثانی", "جمادی\u200cالاول", "جمادی\u200cالثانی", "رجب", "شعبان", "رمضان", "شوال", "ذی\u200cالقعده", "ذی\u200cالحجه" };

        private int S(float v) { return (int)Math.Round(v * scale); }

        public UpcomingForm(float dpiScale, FontFamily family, FontFamily techFamily, List<UpcomingDay> list)
        {
            scale = dpiScale;
            days = list;
            allDays = list;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            KeyPreview = true;
            BackColor = Cyber.BgBot;
            int w = S(560), h = S(660);
            ClientSize = new Size(w, h);
            using (GraphicsPath p = Cyber.Chamfer(new RectangleF(0, 0, w, h), 18 * scale))
                Region = new Region(p);

            fTitle = new Font(family, 19f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fMicro = new Font(techFamily, 9.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fDay = new Font(family, 15.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fSub = new Font(family, 11f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fTag = new Font(family, 10f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fEvent = new Font(family, 13.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            fNote = new Font(family, 10f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            fChip = new Font(techFamily, 11f * scale, FontStyle.Bold, GraphicsUnit.Pixel);

            // search box
            searchHost = new Panel();
            searchHost.BackColor = Color.FromArgb(8, 13, 28);
            searchHost.Location = new Point(S(24), S(58));
            searchHost.Size = new Size(S(196), S(30));
            searchHost.Padding = new Padding(S(10), S(7), S(10), S(5));
            txtSearch = new TextBox();
            txtSearch.BorderStyle = BorderStyle.None;
            txtSearch.BackColor = Color.FromArgb(8, 13, 28);
            txtSearch.ForeColor = Cyber.Text;
            txtSearch.Font = new Font(family, 12f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            txtSearch.RightToLeft = System.Windows.Forms.RightToLeft.Yes;
            txtSearch.Dock = DockStyle.Fill;
            txtSearch.MaxLength = 80;
            searchHost.Paint += delegate(object s, PaintEventArgs pe)
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Color bc = searchFocus ? Cyber.Magenta : Cyber.A(Cyber.Cyan, 180);
                using (Pen p = new Pen(Cyber.A(bc, 40), 4 * scale)) pe.Graphics.DrawRectangle(p, 1f, 1f, searchHost.Width - 3f, searchHost.Height - 3f);
                using (Pen p2 = new Pen(bc, 1.4f * scale)) pe.Graphics.DrawRectangle(p2, 0.7f, 0.7f, searchHost.Width - 1.4f, searchHost.Height - 1.4f);
                if (txtSearch.Text.Length == 0 && !searchFocus)
                {
                    Cyber.TextRtl(pe.Graphics, "جست\u200cوجو در مناسبت\u200cها…", txtSearch.Font, Cyber.Dim, new Rectangle(S(8), 0, searchHost.Width - S(14), searchHost.Height), false, true);
                }
            };
            txtSearch.Enter += delegate { searchFocus = true; searchHost.Invalidate(); };
            txtSearch.Leave += delegate { searchFocus = false; searchHost.Invalidate(); };
            txtSearch.TextChanged += delegate
            {
                query = txtSearch.Text.Trim();
                ApplyFilter();
                searchHost.Invalidate();
            };
            searchHost.Controls.Add(txtSearch);
            Controls.Add(searchHost);

            closeRect = new Rectangle(S(20), S(18), S(30), S(30));
            bodyRect = new Rectangle(S(16), S(96), w - S(32), h - S(96) - S(58));
            contentH = Measure();
        }

        // Normalize Persian/Arabic letters so search ignores ي/ی and ك/ک differences
        private static string NormFa(string s)
        {
            if (s == null) return "";
            return s.Replace('ي', 'ی').Replace('ك', 'ک').Replace('\u0640', ' ').Replace("\u200c", " ");
        }

        private void ApplyFilter()
        {
            if (query.Length == 0)
            {
                days = allDays;
            }
            else
            {
                string q = NormFa(query);
                List<UpcomingDay> view = new List<UpcomingDay>();
                foreach (UpcomingDay d in allDays)
                {
                    List<EventInfo> hits = new List<EventInfo>();
                    foreach (EventInfo ev in d.Events)
                    {
                        if (NormFa(ev.Text).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            ev.Tag.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                            hits.Add(ev);
                    }
                    if (hits.Count > 0) view.Add(new UpcomingDay { Date = d.Date, Events = hits });
                }
                days = view;
            }
            scrollY = 0;
            contentH = Measure();
            Invalidate();
        }

        public void Reload(List<UpcomingDay> list)
        {
            allDays = list;
            ApplyFilter();
        }

        private void DrawPencil(Graphics g, Rectangle r, Color c)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            float u = r.Width * 0.19f;
            using (Pen p = new Pen(c, Math.Max(1.6f, 2f * scale)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, cx - u * 0.75f, cy + u * 0.75f, cx + u * 1.05f, cy - u * 1.05f);
                g.DrawLine(p, cx - u * 1.35f, cy + u * 1.35f, cx - u * 0.55f, cy + u * 0.95f);
            }
        }

        private int Measure()
        {
            int yy = 0;
            foreach (UpcomingDay d in days)
            {
                yy += S(56);
                yy += d.Events.Count == 0 ? S(24) : d.Events.Count * S(34);
                yy += S(8);
            }
            return yy + S(6);
        }

        private int CountEvents()
        {
            int n = 0;
            foreach (UpcomingDay d in days) n += d.Events.Count;
            return n;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            int w = ClientSize.Width, h = ClientSize.Height;

            using (GraphicsPath shape = Cyber.Chamfer(new RectangleF(0, 0, w, h), 18 * scale))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, w, h), Cyber.BgTop, Cyber.BgBot, LinearGradientMode.Vertical))
                    g.FillPath(bg, shape);
                Region old = g.Clip;
                g.SetClip(shape, CombineMode.Intersect);
                int step = Math.Max(4, S(24));
                using (Pen grid = new Pen(Cyber.A(Cyber.Cyan, 12), 1f))
                {
                    for (int gx = step; gx < w; gx += step) g.DrawLine(grid, gx, 0, gx, h);
                    for (int gy = step; gy < h; gy += step) g.DrawLine(grid, 0, gy, w, gy);
                }
                using (Pen sl = new Pen(Cyber.A(Color.FromArgb(170, 220, 255), 8), 1f))
                {
                    int st = Math.Max(2, S(3));
                    for (int sy = 0; sy < h; sy += st) g.DrawLine(sl, 0, sy, w, sy);
                }
                g.Clip = old;
                using (Pen glow = new Pen(Cyber.A(Cyber.Cyan, 26), 7 * scale)) g.DrawPath(glow, shape);
                using (Pen edge = new Pen(Cyber.A(Cyber.Cyan, 205), 1.5f * scale)) g.DrawPath(edge, shape);
            }

            RectangleF bar = new RectangleF(24 * scale, 4 * scale, w - 48 * scale, 2.2f * scale);
            using (LinearGradientBrush lb = new LinearGradientBrush(bar, Cyber.Cyan, Cyber.Magenta, 0f)) g.FillRectangle(lb, bar);

            Cyber.StrLtr(g, "ZIG//OS  UPCOMING.SCAN", fMicro, Cyber.A(Cyber.Cyan, 165), new RectangleF(S(22), S(42), S(260), S(18)), false);
            Cyber.GlowRtl(g, "روزهای آینده", fTitle, Cyber.Magenta, new RectangleF(S(24), S(12), w - S(70), S(32)), false, 1.6f * scale, 50);
            Cyber.TextRtl(g, "روزهای آینده", fTitle, Color.FromArgb(250, 235, 250), new Rectangle(S(24), S(12), w - S(70), S(32)), false, false);
            string sub = query.Length > 0
                ? "جست\u200cوجو · " + PopupForm.FaNum(CountEvents().ToString()) + " نتیجه"
                : "۳۰ روز آینده · شمسی، قمری و میلادی · " + PopupForm.FaNum(CountEvents().ToString()) + " مناسبت";
            int subX = S(232);
            int subW = w - S(50) - subX;
            if (subW > S(80))
                Cyber.TextRtl(g, sub, fSub, Cyber.A(Cyber.Lime, 210), new Rectangle(subX, S(62), subW, S(22)), false, true);

            using (GraphicsPath cp = Cyber.Chamfer(new RectangleF(closeRect.X, closeRect.Y, closeRect.Width, closeRect.Height), 6 * scale))
            {
                using (SolidBrush sb = new SolidBrush(closeHover ? Cyber.A(Cyber.Magenta, 80) : Color.FromArgb(240, 8, 13, 28))) g.FillPath(sb, cp);
                using (Pen p = new Pen(Cyber.A(Cyber.Magenta, closeHover ? 255 : 170), 1.4f * scale)) g.DrawPath(p, cp);
            }
            Cyber.TextRtl(g, "×", fSub, closeHover ? Color.White : Cyber.Magenta, closeRect, true, false);

            using (GraphicsPath bp = Cyber.Chamfer(new RectangleF(bodyRect.X, bodyRect.Y, bodyRect.Width, bodyRect.Height), 10 * scale))
            {
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(120, 4, 8, 18))) g.FillPath(sb, bp);
                using (Pen pn = new Pen(Cyber.A(Cyber.Cyan, 70), 1f * scale)) g.DrawPath(pn, bp);
            }

            Region oldClip = g.Clip;
            g.SetClip(bodyRect, CombineMode.Intersect);
            g.TranslateTransform(0, -scrollY);

            delRects.Clear();
            delEvents.Clear();
            editRects.Clear();
            editEvents.Clear();

            DateTime today = DateTime.Today;
            int y = bodyRect.Y + S(6);
            foreach (UpcomingDay d in days)
            {
                DrawDay(g, d, y, bodyRect.Width, today);
                y += S(56);
                y += d.Events.Count == 0 ? S(24) : d.Events.Count * S(34);
                y += S(8);
            }
            if (days.Count == 0)
            {
                Cyber.StrRtl(g, "— مناسبت\u200cای با این متن پیدا نشد —", fNote, Cyber.Dim, new RectangleF(bodyRect.X, bodyRect.Y + S(20), bodyRect.Width, S(24)), true, true);
            }

            g.ResetTransform();
            g.Clip = oldClip;

            if (contentH > bodyRect.Height)
            {
                float trackH = bodyRect.Height - S(16);
                float thumbH = Math.Max(S(30), trackH * bodyRect.Height / (float)contentH);
                float maxScroll = Math.Max(1, contentH - bodyRect.Height);
                float t = scrollY / maxScroll;
                float thumbY = bodyRect.Y + S(8) + t * (trackH - thumbH);
                using (SolidBrush sb = new SolidBrush(Cyber.A(Cyber.Cyan, 140)))
                    g.FillRectangle(sb, S(19), thumbY, S(3), thumbH);
            }

            Cyber.TextRtl(g, "ثبت رویداد جدید از پاپ\u200cآپ ساعت · رویدادهای خودتان را اینجا ویرایش یا حذف کنید", fNote, Cyber.Dim, new Rectangle(S(24), h - S(40), w - S(48), S(22)), false, true);
        }

        private void DrawDay(Graphics g, UpcomingDay d, int y, int w, DateTime today)
        {
            PersianCalendar fa = new PersianCalendar();
            int jy = fa.GetYear(d.Date), jm = fa.GetMonth(d.Date), jd = fa.GetDayOfMonth(d.Date);
            int hy, hm, hd;
            IranHijri.GetDate(d.Date, out hy, out hm, out hd);
            int diff = (int)(d.Date.Date - today).TotalDays;
            string rel = diff == 0 ? "امروز" : (diff == 1 ? "فردا" : PopupForm.FaNum(diff.ToString()) + " روز بعد");

            int rightX = S(30);
            int rightW = w - S(46);
            string line1 = FaWeek[(int)d.Date.DayOfWeek] + " " + PopupForm.FaNum(jd.ToString()) + " " + FaMonths[jm - 1] + " " + PopupForm.FaNum(jy.ToString());
            Cyber.StrRtl(g, line1, fDay, diff == 0 ? Cyber.Cyan : Cyber.Text, new RectangleF(rightX, y + S(2), rightW, S(24)), false, false);
            string line2 = "قمری: " + PopupForm.FaNum(hd.ToString()) + " " + HMonths[hm - 1] + " " + PopupForm.FaNum(hy.ToString());
            Cyber.StrRtl(g, line2, fSub, Cyber.Lime, new RectangleF(rightX, y + S(26), rightW, S(20)), false, false);

            Cyber.StrLtr(g, d.Date.ToString("yyyy/MM/dd"), fMicro, Color.FromArgb(168, 152, 255), new RectangleF(S(30), y + S(24), S(110), S(18)), false);
            Cyber.StrRtl(g, rel, fSub, diff == 0 ? Cyber.Magenta : Cyber.Amber, new RectangleF(S(30), y + S(4), S(110), S(20)), false, false);

            int ry = y + S(56);
            if (d.Events.Count == 0)
            {
                Cyber.StrRtl(g, "— مناسبت ثبت\u200cشده\u200cای نیست —", fNote, Cyber.Dim, new RectangleF(S(30), ry, w - S(60), S(22)), false, true);
                ry += S(24);
            }
            else
            {
            foreach (EventInfo ev in d.Events)
            {
                bool isH = ev.Tag == "قمری";
                bool isG = ev.Tag == "میلادی";
                Color accent = isH ? Cyber.Lime : (isG ? Cyber.Purple : Cyber.Amber);
                int leftX = S(32);
                int bW = S(24), bH = S(24);
                int bY = ry + (S(30) - bH) / 2;
                bool dHot = !ev.Builtin && hoverDelRect.Width > 0 && hoverDelRect.Y == bY;
                bool eHot = !ev.Builtin && hoverEditRect.Width > 0 && hoverEditRect.Y == bY;
                using (SolidBrush strip = new SolidBrush((dHot || eHot) ? Cyber.A(Cyber.Magenta, 26) : Cyber.A(Cyber.Cyan, 14)))
                    g.FillRectangle(strip, S(30), ry, w - S(60), S(30));
                using (SolidBrush tick = new SolidBrush(accent))
                    g.FillRectangle(tick, w - S(30) - S(2), ry, S(2), S(30));

                int badgeW = S(52), badgeH = S(22);
                int bx = w - S(30) - S(7) - badgeW;
                int by = ry + (S(30) - badgeH) / 2;
                using (GraphicsPath bp = Cyber.Chamfer(new RectangleF(bx, by, badgeW, badgeH), 6 * scale))
                {
                    using (SolidBrush sb = new SolidBrush(Cyber.A(accent, 24))) g.FillPath(sb, bp);
                    using (Pen pn = new Pen(Cyber.A(accent, 210), 1f * scale)) g.DrawPath(pn, bp);
                }
                Cyber.StrRtl(g, ev.Tag, fTag, accent, new RectangleF(bx, by, badgeW, badgeH), true, false);
                int tagLeft = bx;
                if (ev.Holiday)
                {
                    int hbW = S(42), hbH = badgeH;
                    int hbx = bx - S(5) - hbW;
                    using (GraphicsPath hp = Cyber.Chamfer(new RectangleF(hbx, by, hbW, hbH), 6 * scale))
                    {
                        using (SolidBrush sb = new SolidBrush(Cyber.A(Cyber.Magenta, 40))) g.FillPath(sb, hp);
                        using (Pen hpen = new Pen(Cyber.A(Cyber.Magenta, 220), 1f * scale)) g.DrawPath(hpen, hp);
                    }
                    Cyber.StrRtl(g, "تعطیل", fTag, Cyber.Magenta, new RectangleF(hbx, by, hbW, hbH), true, false);
                    tagLeft = hbx;
                }

                if (!ev.Builtin)
                {
                    Rectangle dr = new Rectangle(leftX, bY, bW, bH);
                    delRects.Add(dr);
                    delEvents.Add(ev);
                    using (GraphicsPath dp = Cyber.Chamfer(new RectangleF(dr.X, dr.Y, dr.Width, dr.Height), 6 * scale))
                    {
                        using (SolidBrush sb = new SolidBrush(dHot ? Color.FromArgb(235, 255, 46, 151) : Color.FromArgb(230, 8, 14, 28))) g.FillPath(sb, dp);
                        using (Pen dpen = new Pen(Cyber.A(Cyber.Magenta, dHot ? 255 : 170), 1f * scale)) g.DrawPath(dpen, dp);
                    }
                    Cyber.StrRtl(g, "×", fSub, dHot ? Color.White : Cyber.Magenta, new RectangleF(dr.X, dr.Y, dr.Width, dr.Height), true, false);

                    Rectangle er = new Rectangle(dr.Right + S(6), bY, bW, bH);
                    editRects.Add(er);
                    editEvents.Add(ev);
                    using (GraphicsPath ep = Cyber.Chamfer(new RectangleF(er.X, er.Y, er.Width, er.Height), 6 * scale))
                    {
                        using (SolidBrush sb = new SolidBrush(eHot ? Color.FromArgb(235, 0, 240, 255) : Color.FromArgb(230, 8, 14, 28))) g.FillPath(sb, ep);
                        using (Pen epen = new Pen(Cyber.A(Cyber.Cyan, eHot ? 255 : 170), 1f * scale)) g.DrawPath(epen, ep);
                    }
                    DrawPencil(g, er, eHot ? Cyber.Dark : Cyber.Cyan);
                    leftX = er.Right + S(6);
                }
                int textLeft = leftX + S(6);
                if (ev.Time.Length > 0)
                {
                    int chipW = S(58), chipH = S(22);
                    int cx = leftX, cy = ry + (S(30) - chipH) / 2;
                    using (GraphicsPath cp = Cyber.Chamfer(new RectangleF(cx, cy, chipW, chipH), 6 * scale))
                    {
                        using (SolidBrush sb = new SolidBrush(Color.FromArgb(220, 6, 12, 26))) g.FillPath(sb, cp);
                        using (Pen pn = new Pen(Cyber.A(Cyber.Cyan, 180), 1f * scale)) g.DrawPath(pn, cp);
                    }
                    Cyber.StrLtr(g, ev.Time, fChip, Color.FromArgb(180, 252, 255), new RectangleF(cx, cy, chipW, chipH), true);
                    textLeft = cx + chipW + S(8);
                }
                int tw = tagLeft - S(10) - textLeft;
                if (tw > 10)
                    Cyber.StrRtl(g, ev.Text, fEvent, Cyber.Text, new RectangleF(textLeft, ry, tw, S(30)), false, true);
                ry += S(34);
            }
            }
            // dashed divider closes the day block, below its events
            using (Pen div = new Pen(Cyber.A(Cyber.Cyan, 55), 1f * scale))
            {
                div.DashPattern = new float[] { 4f, 3f };
                g.DrawLine(div, S(24), ry + S(2), w - S(24), ry + S(2));
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool ch = closeRect.Contains(e.Location);
            Point cp = new Point(e.Location.X, e.Location.Y + scrollY);
            Rectangle hd = Rectangle.Empty, he = Rectangle.Empty;
            foreach (Rectangle r in delRects) if (r.Contains(cp)) { hd = r; break; }
            foreach (Rectangle r in editRects) if (r.Contains(cp)) { he = r; break; }
            if (ch != closeHover || hd != hoverDelRect || he != hoverEditRect)
            {
                closeHover = ch;
                hoverDelRect = hd;
                hoverEditRect = he;
                Cursor = (ch || hd.Width > 0 || he.Width > 0) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (closeHover || hoverDelRect.Width > 0 || hoverEditRect.Width > 0)
            {
                closeHover = false;
                hoverDelRect = Rectangle.Empty;
                hoverEditRect = Rectangle.Empty;
                Cursor = Cursors.Default;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (closeRect.Contains(e.Location))
                {
                    Close();
                    return;
                }
                Point cp = new Point(e.Location.X, e.Location.Y + scrollY);
                for (int i = 0; i < delRects.Count; i++)
                {
                    if (delRects[i].Contains(cp))
                    {
                        if (DeleteEventClicked != null) DeleteEventClicked(this, new EventEventArgs { Event = delEvents[i] });
                        return;
                    }
                }
                for (int i = 0; i < editRects.Count; i++)
                {
                    if (editRects[i].Contains(cp))
                    {
                        if (EditEventClicked != null) EditEventClicked(this, new EventEventArgs { Event = editEvents[i] });
                        return;
                    }
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int maxScroll = Math.Max(0, contentH - bodyRect.Height);
            scrollY -= (int)Math.Round(e.Delta * 0.6);
            if (scrollY < 0) scrollY = 0;
            if (scrollY > maxScroll) scrollY = maxScroll;
            Invalidate();
            base.OnMouseWheel(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try { Native.SetForegroundWindow(this.Handle); } catch { }
            Activate();
            try { txtSearch.Focus(); } catch { }
        }
    }

    // ===================== Custom neon button =====================
    public class NeonButton : Control
    {
        public bool Selected = false;
        public bool Primary = false;
        public Color Accent = Cyber.Cyan;
        private bool hover = false;

        public NeonButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            RectangleF r = new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f);
            float cut = Math.Min(Math.Min(9f * (Width / 88f + 0.4f), r.Height * 0.34f), r.Width * 0.2f);
            using (GraphicsPath p = Cyber.Chamfer(r, cut))
            {
                if (Primary)
                {
                    Color c1 = hover ? Color.FromArgb(120, 250, 255) : Cyber.Cyan;
                    Color c2 = hover ? Cyber.Magenta : Color.FromArgb(140, 60, 255);
                    using (LinearGradientBrush b = new LinearGradientBrush(r, c1, c2, 0f)) g.FillPath(b, p);
                    using (Pen pn = new Pen(Cyber.A(Cyber.Cyan, hover ? 90 : 40), 4f)) g.DrawPath(pn, p);
                }
                else if (Selected)
                {
                    using (SolidBrush b = new SolidBrush(Cyber.A(Accent, 46))) g.FillPath(b, p);
                    using (Pen pn = new Pen(Accent, 2f)) g.DrawPath(pn, p);
                }
                else
                {
                    using (SolidBrush b = new SolidBrush(hover ? Cyber.A(Accent, 34) : Color.FromArgb(10, 16, 32))) g.FillPath(b, p);
                    using (Pen pn = new Pen(Cyber.A(Accent, hover ? 255 : 170), 1.4f)) g.DrawPath(pn, p);
                }
            }
            Color tc = Primary ? Cyber.Dark : (Selected ? Accent : (hover ? Color.White : Cyber.Text));
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), tc,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }

    // ===================== Add-event dialog (cyberpunk) =====================
    public class EventDialog : Form
    {
        private float scale;
        private Font fTitle, fLabel, fInput, fTiny, fNote, fErr, fBtn;
        private TextBox txtTitle;
        private Panel host;
        private NeonButton btnJalali, btnHijri, btnGreg, btnTime, btnSave, btnCancel;
        private ComboBox cbMonth, cbDay, cbHour, cbMinute;
        private int dateType = 0;
        private bool EditMode = false;
        private bool timeOn = false, closeHover = false, initDone = false, hostFocus = false;
        private Rectangle closeRect;
        private string errorMsg = "";

        private static readonly string[] JalaliMonths = { "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند" };
        private static readonly string[] HijriMonths = { "محرم", "صفر", "ربیع\u200cالاول", "ربیع\u200cالثانی", "جمادی\u200cالاول", "جمادی\u200cالثانی", "رجب", "شعبان", "رمضان", "شوال", "ذی\u200cالقعده", "ذی\u200cالحجه" };
        private static readonly string[] GregMonths = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

        public EventDialog(float dpiScale, FontFamily family, EventInfo ev) : this(dpiScale, family)
        {
            EditMode = true;
            txtTitle.Text = ev.Text;
            btnSave.Text = "ذخیره تغییرات";
            int dt = 0, mm = 0, dd = 0;
            string k = ev.Key ?? "";
            if (k.StartsWith("H:")) { dt = 1; k = k.Substring(2); }
            else if (k.StartsWith("G:")) { dt = 2; k = k.Substring(2); }
            int sl = k.IndexOf('/');
            if (sl > 0)
            {
                int.TryParse(k.Substring(0, sl), out mm);
                int.TryParse(k.Substring(sl + 1), out dd);
            }
            if (ev.Time.Length >= 5)
            {
                int hh, mi;
                if (int.TryParse(ev.Time.Substring(0, 2), out hh) && int.TryParse(ev.Time.Substring(3, 2), out mi))
                {
                    timeOn = true;
                    btnTime.Selected = true;
                    cbHour.ForeColor = Cyber.Text;
                    cbMinute.ForeColor = Cyber.Text;
                    cbHour.SelectedIndex = hh;
                    cbMinute.SelectedIndex = mi;
                }
            }
            initDone = false;
            SetType(dt);
            if (mm >= 1 && mm <= cbMonth.Items.Count) cbMonth.SelectedIndex = mm - 1;
            UpdateDays(dd);
            initDone = true;
            Invalidate();
        }

        public bool IsHijri;
        public bool IsGregorian;
        public int DateType;
        public int Month, Day, Hour, Minute;
        public bool HasTime;
        public string EventText = "";

        private int P(float v) { return (int)Math.Round(v * scale); }

        public EventDialog(float dpiScale, FontFamily family)
        {
            scale = dpiScale;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            KeyPreview = true;
            BackColor = Cyber.BgBot;
            ClientSize = new Size(P(430), P(452));
            using (GraphicsPath p = Cyber.Chamfer(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), 18 * scale))
            {
                Region = new Region(p);
            }

            fTitle = new Font(family, 17f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fLabel = new Font(family, 11.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fInput = new Font(family, 13f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            fTiny = new Font(family, 8.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fNote = new Font(family, 10f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            fErr = new Font(family, 11f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            fBtn = new Font(family, 12.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);

            int w = ClientSize.Width;
            int h = ClientSize.Height;
            closeRect = new Rectangle(P(22), P(16), P(28), P(28));

            // title input
            host = new Panel();
            host.BackColor = Color.FromArgb(8, 13, 28);
            host.Location = new Point(P(24), P(82));
            host.Size = new Size(w - P(48), P(38));
            host.Padding = new Padding(P(10), P(8), P(10), P(6));
            txtTitle = new TextBox();
            txtTitle.BorderStyle = BorderStyle.None;
            txtTitle.BackColor = Color.FromArgb(8, 13, 28);
            txtTitle.ForeColor = Cyber.Text;
            txtTitle.Font = fInput;
            txtTitle.RightToLeft = System.Windows.Forms.RightToLeft.Yes;
            txtTitle.Dock = DockStyle.Fill;
            txtTitle.MaxLength = 160;
            host.Paint += delegate(object s, PaintEventArgs pe)
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Color bc = hostFocus ? Cyber.Magenta : Cyber.A(Cyber.Cyan, 190);
                using (Pen p = new Pen(Cyber.A(bc, 45), 4 * scale)) pe.Graphics.DrawRectangle(p, 1f, 1f, host.Width - 3f, host.Height - 3f);
                using (Pen p2 = new Pen(bc, 1.4f * scale)) pe.Graphics.DrawRectangle(p2, 0.7f, 0.7f, host.Width - 1.4f, host.Height - 1.4f);
            };
            txtTitle.Enter += delegate { hostFocus = true; host.Invalidate(); };
            txtTitle.Leave += delegate { hostFocus = false; host.Invalidate(); };
            txtTitle.TextChanged += delegate { if (errorMsg.Length > 0) { errorMsg = ""; Invalidate(); } };
            host.Controls.Add(txtTitle);
            Controls.Add(host);

            // date type toggles
            btnJalali = new NeonButton();
            btnJalali.Text = "شمسی";
            btnJalali.Font = fBtn;
            btnJalali.Accent = Cyber.Amber;
            btnJalali.Selected = true;
            btnJalali.Location = new Point(w - P(24) - P(88), P(148));
            btnJalali.Size = new Size(P(88), P(30));
            Controls.Add(btnJalali);

            btnHijri = new NeonButton();
            btnHijri.Text = "قمری";
            btnHijri.Font = fBtn;
            btnHijri.Accent = Cyber.Lime;
            btnHijri.Location = new Point(btnJalali.Left - P(8) - P(88), P(148));
            btnHijri.Size = new Size(P(88), P(30));
            Controls.Add(btnHijri);

            btnGreg = new NeonButton();
            btnGreg.Text = "میلادی";
            btnGreg.Font = fBtn;
            btnGreg.Accent = Cyber.Purple;
            btnGreg.Location = new Point(btnHijri.Left - P(8) - P(88), P(148));
            btnGreg.Size = new Size(P(88), P(30));
            Controls.Add(btnGreg);

            // date combos
            cbMonth = new ComboBox();
            cbDay = new ComboBox();
            StyleCombo(cbMonth);
            StyleCombo(cbDay);
            cbMonth.Location = new Point(w - P(24) - P(160), P(210));
            cbMonth.Size = new Size(P(160), P(32));
            cbDay.Location = new Point(cbMonth.Left - P(10) - P(90), P(210));
            cbDay.Size = new Size(P(90), P(32));
            Controls.Add(cbMonth);
            Controls.Add(cbDay);

            // time toggle + spinners
            btnTime = new NeonButton();
            btnTime.Text = "با ساعت";
            btnTime.Font = fBtn;
            btnTime.Accent = Cyber.Cyan;
            btnTime.Location = new Point(w - P(24) - P(102), P(272));
            btnTime.Size = new Size(P(102), P(30));
            Controls.Add(btnTime);

            cbHour = new ComboBox();
            cbMinute = new ComboBox();
            StyleCombo(cbHour);
            StyleCombo(cbMinute);
            for (int i = 0; i < 24; i++) cbHour.Items.Add(PopupForm.FaNum(i.ToString("00")));
            for (int i = 0; i < 60; i++) cbMinute.Items.Add(PopupForm.FaNum(i.ToString("00")));
            cbHour.Location = new Point(btnTime.Left - P(8) - P(64), P(271));
            cbHour.Size = new Size(P(64), P(32));
            cbMinute.Location = new Point(cbHour.Left - P(6) - P(64), P(271));
            cbMinute.Size = new Size(P(64), P(32));
            Controls.Add(cbHour);
            Controls.Add(cbMinute);

            // buttons
            btnSave = new NeonButton();
            btnSave.Text = "ثبت رویداد";
            btnSave.Font = fBtn;
            btnSave.Primary = true;
            btnSave.Location = new Point(w - P(24) - P(160), h - P(22) - P(40));
            btnSave.Size = new Size(P(160), P(40));
            Controls.Add(btnSave);

            btnCancel = new NeonButton();
            btnCancel.Text = "انصراف";
            btnCancel.Font = fBtn;
            btnCancel.Accent = Cyber.Dim;
            btnCancel.Location = new Point(btnSave.Left - P(10) - P(110), h - P(22) - P(40));
            btnCancel.Size = new Size(P(110), P(40));
            Controls.Add(btnCancel);

            DateTime now = DateTime.Now;
            cbHour.SelectedIndex = now.Hour;
            cbMinute.SelectedIndex = now.Minute;
            cbHour.ForeColor = Cyber.Dim;
            cbMinute.ForeColor = Cyber.Dim;

            btnJalali.Click += delegate { if (dateType != 0) SetType(0); };
            btnHijri.Click += delegate { if (dateType != 1) SetType(1); };
            btnGreg.Click += delegate { if (dateType != 2) SetType(2); };
            cbMonth.SelectedIndexChanged += delegate { if (initDone) UpdateDays(cbDay.SelectedIndex + 1); };
            btnTime.Click += delegate
            {
                timeOn = !timeOn;
                btnTime.Selected = timeOn;
                cbHour.ForeColor = timeOn ? Cyber.Text : Cyber.Dim;
                cbMinute.ForeColor = timeOn ? Cyber.Text : Cyber.Dim;
                cbHour.Invalidate();
                cbMinute.Invalidate();
                btnTime.Invalidate();
            };
            btnSave.Click += delegate { SaveEvent(); };
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            SetType(0);
            initDone = true;
        }

        private void SetType(int type)
        {
            dateType = type;
            btnHijri.Selected = type == 1;
            btnJalali.Selected = type == 0;
            btnGreg.Selected = type == 2;
            btnHijri.Invalidate();
            btnJalali.Invalidate();
            btnGreg.Invalidate();

            DateTime now = DateTime.Now;
            int m, d;
            string[] months = type == 1 ? HijriMonths : (type == 2 ? GregMonths : JalaliMonths);
            if (type == 1)
            {
                int hyNow;
                IranHijri.GetDate(now, out hyNow, out m, out d);
            }
            else if (type == 2)
            {
                m = now.Month;
                d = now.Day;
            }
            else
            {
                PersianCalendar pc = new PersianCalendar();
                m = pc.GetMonth(now);
                d = pc.GetDayOfMonth(now);
            }
            bool prev = initDone;
            initDone = false;
            cbMonth.BeginUpdate();
            cbMonth.Items.Clear();
            foreach (string s in months) cbMonth.Items.Add(s);
            cbMonth.SelectedIndex = m - 1;
            cbMonth.EndUpdate();
            UpdateDays(d);
            initDone = prev;
        }

        private void UpdateDays(int wantDay)
        {
            int m = cbMonth.SelectedIndex + 1;
            if (m < 1) m = 1;
            int max;
            if (dateType == 1) max = 30;
            else if (dateType == 2) max = DateTime.DaysInMonth(DateTime.Now.Year, m);
            else max = m <= 6 ? 31 : 30;
            cbDay.BeginUpdate();
            cbDay.Items.Clear();
            for (int i = 1; i <= max; i++) cbDay.Items.Add(PopupForm.FaNum(i.ToString()));
            if (wantDay < 1) wantDay = 1;
            if (wantDay > max) wantDay = max;
            cbDay.SelectedIndex = wantDay - 1;
            cbDay.EndUpdate();
        }

        private void StyleCombo(ComboBox cb)
        {
            cb.DropDownStyle = ComboBoxStyle.DropDownList;
            cb.FlatStyle = FlatStyle.Flat;
            cb.BackColor = Color.FromArgb(8, 13, 28);
            cb.ForeColor = Cyber.Text;
            cb.Font = fInput;
            cb.RightToLeft = System.Windows.Forms.RightToLeft.Yes;
            cb.DrawMode = DrawMode.OwnerDrawFixed;
            cb.ItemHeight = P(26);
            cb.IntegralHeight = false;
            cb.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                using (SolidBrush b = new SolidBrush(sel ? Cyber.A(Cyber.Cyan, 70) : Color.FromArgb(8, 13, 28)))
                    e.Graphics.FillRectangle(b, e.Bounds);
                if (e.Index >= 0)
                {
                    string t = cb.Items[e.Index].ToString();
                    Color tc = sel ? Color.White : Cyber.Text;
                    using (SolidBrush tb = new SolidBrush(tc))
                    using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.DirectionRightToLeft))
                    {
                        sf.Alignment = StringAlignment.Near;
                        sf.LineAlignment = StringAlignment.Center;
                        e.Graphics.DrawString(t, cb.Font, tb, new RectangleF(e.Bounds.X, e.Bounds.Y, e.Bounds.Width, e.Bounds.Height), sf);
                    }
                }
            };
        }

        private void SaveEvent()
        {
            string t = txtTitle.Text.Trim();
            if (t.Length == 0)
            {
                errorMsg = "! عنوان مناسبت را بنویسید";
                Invalidate();
                txtTitle.Focus();
                return;
            }
            if (cbMonth.SelectedIndex < 0 || cbDay.SelectedIndex < 0)
            {
                errorMsg = "! تاریخ را انتخاب کنید";
                Invalidate();
                return;
            }
            IsHijri = dateType == 1;
            IsGregorian = dateType == 2;
            DateType = dateType;
            Month = cbMonth.SelectedIndex + 1;
            Day = cbDay.SelectedIndex + 1;
            HasTime = timeOn;
            Hour = cbHour.SelectedIndex < 0 ? 0 : cbHour.SelectedIndex;
            Minute = cbMinute.SelectedIndex < 0 ? 0 : cbMinute.SelectedIndex;
            EventText = t.Replace("\r", " ").Replace("\n", " ");
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try { Native.SetForegroundWindow(this.Handle); } catch { }
            Activate();
            txtTitle.Focus();
            txtTitle.SelectAll();
            Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }
            if (keyData == Keys.Enter)
            {
                if (txtTitle.Focused)
                {
                    SaveEvent();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = closeRect.Contains(e.Location);
            if (h != closeHover)
            {
                closeHover = h;
                Cursor = h ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (closeHover) { closeHover = false; Cursor = Cursors.Default; Invalidate(); }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (closeRect.Contains(e.Location))
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                    return;
                }
                // drag the borderless window
                Native.ReleaseCapture();
                Native.SendMessage(this.Handle, 0xA1, (IntPtr)0x2, IntPtr.Zero);
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            int w = ClientSize.Width;
            int h = ClientSize.Height;

            using (GraphicsPath shape = Cyber.Chamfer(new RectangleF(0, 0, w, h), 18 * scale))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, w, h), Cyber.BgTop, Cyber.BgBot, LinearGradientMode.Vertical))
                    g.FillPath(bg, shape);
                Region old = g.Clip;
                g.SetClip(shape, CombineMode.Intersect);
                int step = Math.Max(4, P(24));
                using (Pen grid = new Pen(Cyber.A(Cyber.Cyan, 13), 1f))
                {
                    for (int x = step; x < w; x += step) g.DrawLine(grid, x, 0, x, h);
                    for (int y = step; y < h; y += step) g.DrawLine(grid, 0, y, w, y);
                }
                using (Pen sl = new Pen(Cyber.A(Color.FromArgb(170, 220, 255), 9), 1f))
                {
                    int st = Math.Max(2, P(3));
                    for (int y = 0; y < h; y += st) g.DrawLine(sl, 0, y, w, y);
                }
                g.Clip = old;
                using (Pen glow = new Pen(Cyber.A(Cyber.Cyan, 26), 7 * scale)) g.DrawPath(glow, shape);
                using (Pen edge = new Pen(Cyber.A(Cyber.Cyan, 210), 1.5f * scale)) g.DrawPath(edge, shape);
            }

            RectangleF bar = new RectangleF(24 * scale, 4 * scale, w - 48 * scale, 2.2f * scale);
            using (LinearGradientBrush lb = new LinearGradientBrush(bar, Cyber.Cyan, Cyber.Magenta, 0f)) g.FillRectangle(lb, bar);

            // header
            string headText = EditMode ? "// ویرایش رویداد" : "// ثبت رویداد جدید";
            Cyber.GlowRtl(g, headText, fTitle, Cyber.Magenta, new RectangleF(P(24), P(10), w - P(48), P(28)), false, 2f * scale, 55);
            Cyber.TextRtl(g, headText, fTitle, Color.FromArgb(255, 244, 251), new Rectangle(P(24), P(10), w - P(48), P(28)), false, false);
            Cyber.StrLtr(g, EditMode ? "EVENT.EDIT // WRITE TO events.txt" : "EVENT.ADD // WRITE TO events.txt", fTiny, Cyber.A(Cyber.Cyan, 150), new RectangleF(P(58), P(40), P(240), P(12)), false);

            // close box
            using (GraphicsPath cp = Cyber.Chamfer(new RectangleF(closeRect.X, closeRect.Y, closeRect.Width, closeRect.Height), 6 * scale))
            {
                using (SolidBrush sb = new SolidBrush(closeHover ? Cyber.A(Cyber.Magenta, 80) : Color.FromArgb(240, 8, 13, 28))) g.FillPath(sb, cp);
                using (Pen p = new Pen(Cyber.A(Cyber.Magenta, closeHover ? 255 : 170), 1.4f * scale)) g.DrawPath(p, cp);
            }
            Cyber.TextRtl(g, "×", fLabel, closeHover ? Color.White : Cyber.Magenta, closeRect, true, false);

            // labels
            Cyber.TextRtl(g, "عنوان مناسبت", fLabel, Cyber.Cyan, new Rectangle(P(24), P(62), w - P(48), P(18)), false, false);
            Cyber.TextRtl(g, "نوع تاریخ", fLabel, Cyber.Cyan, new Rectangle(P(24), P(128), w - P(48), P(18)), false, false);
            Cyber.TextRtl(g, "تاریخ (ماه / روز)", fLabel, Cyber.Cyan, new Rectangle(P(24), P(188), w - P(48), P(18)), false, false);
            Cyber.TextRtl(g, "ساعت (اختیاری)", fLabel, Cyber.Cyan, new Rectangle(P(24), P(250), w - P(48), P(18)), false, false);

            // repeat-year note left of day combo
            int noteLeft = P(24);
            int noteRight = cbDay.Left - P(10);
            if (noteRight - noteLeft > P(50))
                Cyber.TextRtl(g, "هر سال تکرار می‌شود", fNote, Cyber.Dim, new Rectangle(noteLeft, P(212), noteRight - noteLeft, P(28)), false, true);

            // dashed divider above buttons
            using (Pen div = new Pen(Cyber.A(Cyber.Cyan, 60), 1f * scale))
            {
                div.DashPattern = new float[] { 4f, 3f };
                g.DrawLine(div, 24 * scale, 366 * scale, w - 24 * scale, 366 * scale);
            }

            // error + path hint
            if (errorMsg.Length > 0)
                Cyber.TextRtl(g, errorMsg, fErr, Color.FromArgb(255, 70, 160), new Rectangle(P(24), P(314), w - P(48), P(20)), false, false);
            Cyber.StrLtr(g, "-> %LOCALAPPDATA%\\ZIG\\events.txt", fNote, Cyber.A(Cyber.Cyan, 105), new RectangleF(P(24), P(340), w - P(48), P(18)), false);
        }
    }

    // ===================== Tray application context =====================
    public class TrayAppContext : ApplicationContext
    {
        private NotifyIcon notify;
        private ContextMenuStrip menu;
        private ToolStripMenuItem miStartup;
        private System.Windows.Forms.Timer timer;
        private PopupForm popup;
        private ShieldForm shield;

        private string localDir;
        private string installedExe;
        private FontFamily family;
        private FontFamily techFamily;
        private Dictionary<string, List<EventInfo>> eventDict = new Dictionary<string, List<EventInfo>>();

        private float scale = 1f;
        private Rectangle screenBounds;
        private Rectangle workArea;
        private Rectangle clockRect;

        private enum AnimState { Hidden, Showing, Visible, Hiding }
        private AnimState animState = AnimState.Hidden;
        private double animT = 0.0;
        private int targetX, targetY;
        private Rectangle popupHitRect;

        private bool panelOpen = false;
        private bool upcomingOpen = false;
        private DateTime panelOpenTime = DateTime.MinValue;
        private string lastMinute = "";
        private string reminderMinute = "";
        private string reminderDay = "";
        private HashSet<string> firedReminders = new HashSet<string>();
        private int tickCount = 0;

        public TrayAppContext(string dir)
        {
            localDir = dir;
            installedExe = Assembly.GetExecutingAssembly().Location;

            LoadEvents();
            family = LoadFamily("Vazirmatn", "Segoe UI");
            techFamily = LoadFamily("Chakra", "Consolas");

            Graphics gScreen = Graphics.FromHwnd(IntPtr.Zero);
            scale = gScreen.DpiX / 96f;
            gScreen.Dispose();
            if (scale < 1f) scale = 1f;

            screenBounds = Screen.PrimaryScreen.Bounds;
            workArea = Screen.PrimaryScreen.WorkingArea;

            int cw = (int)Math.Round(104 * scale);
            int ch = (int)Math.Round(48 * scale);
            clockRect = new Rectangle(
                screenBounds.Right - cw - (int)Math.Round(4 * scale),
                screenBounds.Bottom - ch,
                cw, ch
            );

            popup = new PopupForm(scale, family, techFamily);
            popup.UpdateContent(DateTime.Now, eventDict);

            shield = new ShieldForm();
            shield.FormBorderStyle = FormBorderStyle.None;
            shield.ShowInTaskbar = false;
            shield.TopMost = true;
            shield.StartPosition = FormStartPosition.Manual;
            shield.BackColor = Color.Black;
            shield.Opacity = 0.01;
            shield.Bounds = clockRect;
            shield.ClickForward += delegate
            {
                panelOpen = true;
                panelOpenTime = DateTime.Now;
                if (popup.Visible) popup.Hide();
                animState = AnimState.Hidden;
            };
            shield.Show();
            Native.KeepTopMost(shield.Handle);

            // add-event button inside the popup
            popup.AddEventClicked += delegate
            {
                popup.Cursor = Cursors.Default;
                if (popup.Visible) popup.Hide();
                animState = AnimState.Hidden;
                animT = 0.0;
                try
                {
                    using (EventDialog dlg = new EventDialog(scale, family))
                    {
                        if (dlg.ShowDialog() == DialogResult.OK)
                        {
                            AppendEvent(dlg.DateType, dlg.Month, dlg.Day, dlg.HasTime, dlg.Hour, dlg.Minute, dlg.EventText);
                            LoadEvents();
                            popup.UpdateContent(DateTime.Now, eventDict);
                        }
                    }
                }
                catch { }
            };

            // delete button (x) on each event row inside the popup
            popup.DeleteEventClicked += delegate(object s, EventEventArgs ee)
            {
                DeleteEvent(ee.Event);
                LoadEvents();
                popup.UpdateContent(DateTime.Now, eventDict);
                RepositionPopup();
            };

            // edit button on each event row inside the popup
            popup.EditEventClicked += delegate(object s, EventEventArgs ee)
            {
                popup.Cursor = Cursors.Default;
                EditEvent(ee.Event, null);
            };

            popup.UpcomingClicked += delegate { ShowUpcoming(); };

            // Tray icon
            Icon appIcon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            menu = new ContextMenuStrip();
            menu.RightToLeft = System.Windows.Forms.RightToLeft.Yes;

            miStartup = new ToolStripMenuItem("اجرای خودکار با ویندوز");
            miStartup.CheckOnClick = true;
            miStartup.Checked = IsStartupEnabled();
            miStartup.Click += delegate
            {
                if (miStartup.Checked) EnableStartup();
                else DisableStartup();
            };

            ToolStripMenuItem miUpcoming = new ToolStripMenuItem("روزهای آینده (۳۰ روز)");
            miUpcoming.Click += delegate { ShowUpcoming(); };

            ToolStripMenuItem miFolder = new ToolStripMenuItem("پوشه مناسبت\u200cها (events.txt)");
            miFolder.Click += delegate
            {
                EnsureEventsTemplate();
                try { Process.Start("explorer.exe", localDir); } catch { }
            };

            ToolStripMenuItem miExit = new ToolStripMenuItem("خروج");
            miExit.Click += delegate
            {
                timer.Stop();
                notify.Visible = false;
                shield.Close();
                popup.Close();
                ExitThread();
            };

            menu.Items.Add(miStartup);
            menu.Items.Add(miUpcoming);
            menu.Items.Add(miFolder);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miExit);

            notify = new NotifyIcon();
            notify.Icon = appIcon;
            notify.Text = "زیگ | تقویم و ساعت فارسی";
            notify.ContextMenuStrip = menu;
            notify.Visible = true;

            lastMinute = DateTime.Now.ToString("HH:mm");
            timer = new System.Windows.Forms.Timer();
            timer.Interval = 15;
            timer.Tick += Timer_Tick;
            timer.Start();
        }

        private List<EventInfo> BuildDayEvents(DateTime date)
        {
            PersianCalendar fa = new PersianCalendar();
            int jm = fa.GetMonth(date), jd = fa.GetDayOfMonth(date);
            int hyIgnored, hm, hd;
            IranHijri.GetDate(date, out hyIgnored, out hm, out hd);
            List<string> keys = new List<string>();
            keys.Add("H:" + hm + "/" + hd);
            // شهادت امام رضا (ع) = آخر ماه صفر (۲۹ یا ۳۰)
            if (hm == 2 && hd >= 29 && IranHijri.IsLastDayOfMonth(date)) keys.Add("H:2/30");
            keys.Add(jm + "/" + jd);
            keys.Add("G:" + date.Month + "/" + date.Day);
            List<EventInfo> timed = new List<EventInfo>();
            List<EventInfo> untimed = new List<EventInfo>();
            foreach (string k in keys)
            {
                List<EventInfo> list;
                if (!eventDict.TryGetValue(k, out list)) continue;
                foreach (EventInfo ev in list)
                {
                    EventInfo copy = new EventInfo { Tag = ev.Tag, Text = ev.Text, Time = ev.Time, Key = ev.Key, Builtin = ev.Builtin, Holiday = ev.Holiday, SourceLine = ev.SourceLine };
                    if (copy.Time.Length > 0) timed.Add(copy);
                    else untimed.Add(copy);
                }
            }
            timed.Sort(delegate(EventInfo a, EventInfo b) { return string.CompareOrdinal(a.Time, b.Time); });
            List<EventInfo> all = new List<EventInfo>();
            all.AddRange(timed);
            all.AddRange(untimed);
            return all;
        }

        private List<UpcomingDay> BuildUpcomingList()
        {
            List<UpcomingDay> list = new List<UpcomingDay>();
            DateTime start = DateTime.Today;
            for (int i = 0; i < 30; i++)
            {
                DateTime d = start.AddDays(i);
                list.Add(new UpcomingDay { Date = d, Events = BuildDayEvents(d) });
            }
            return list;
        }

        private void ShowUpcoming()
        {
            if (upcomingOpen) return;
            upcomingOpen = true;
            popup.Cursor = Cursors.Default;
            if (popup.Visible) popup.Hide();
            animState = AnimState.Hidden;
            animT = 0.0;
            try
            {
                using (UpcomingForm dlg = new UpcomingForm(scale, family, techFamily, BuildUpcomingList()))
                {
                    dlg.EditEventClicked += delegate(object s, EventEventArgs ee) { EditEvent(ee.Event, dlg); };
                    dlg.DeleteEventClicked += delegate(object s, EventEventArgs ee)
                    {
                        DeleteEvent(ee.Event);
                        LoadEvents();
                        popup.UpdateContent(DateTime.Now, eventDict);
                        dlg.Reload(BuildUpcomingList());
                    };
                    dlg.ShowDialog();
                }
            }
            catch { }
            upcomingOpen = false;
        }

        private void AddBuiltin(string key, string text)
        {
            List<EventInfo> list;
            if (!eventDict.TryGetValue(key, out list))
            {
                list = new List<EventInfo>();
                eventDict[key] = list;
            }
            list.Add(new EventInfo
            {
                Tag = key.StartsWith("H:") ? "قمری" : "شمسی",
                Text = text,
                Time = "",
                Key = key,
                Builtin = true,
                Holiday = IsHolidayKey(key)
            });
        }

        // Official public holidays of Iran (fixed dates + lunar dates)
        private static readonly string[] HolidayKeys = {
            "1/1", "1/2", "1/3", "1/4", "1/12", "1/13", "3/14", "3/15", "11/22", "12/29",
            "H:1/9", "H:1/10", "H:2/20", "H:2/28", "H:2/30", "H:3/8", "H:3/17", "H:6/3",
            "H:7/13", "H:7/27", "H:8/15", "H:9/21", "H:10/1", "H:10/2", "H:10/25", "H:12/10", "H:12/18"
        };

        private static bool IsHolidayKey(string key)
        {
            return Array.IndexOf(HolidayKeys, key) >= 0;
        }

        private static string NormalizeKey(string rawKey, out string tm)
        {
            tm = "";
            string k = (rawKey ?? "").Trim();
            if (k.Length == 0) return null;
            int at = k.IndexOf('@');
            if (at >= 0)
            {
                tm = k.Substring(at + 1).Trim();
                k = k.Substring(0, at).Trim();
            }
            bool isH = false, isG = false;
            if (k.StartsWith("H:", StringComparison.OrdinalIgnoreCase))
            {
                isH = true;
                k = k.Substring(2).Trim();
            }
            else if (k.StartsWith("G:", StringComparison.OrdinalIgnoreCase))
            {
                isG = true;
                k = k.Substring(2).Trim();
            }
            int slash = k.IndexOf('/');
            if (slash <= 0) return null;
            int mm, dd;
            if (!int.TryParse(k.Substring(0, slash).Trim(), out mm)) return null;
            if (!int.TryParse(k.Substring(slash + 1).Trim(), out dd)) return null;
            if (mm < 1 || mm > 12 || dd < 1 || dd > 31) return null;
            return (isH ? "H:" : (isG ? "G:" : "")) + mm + "/" + dd;
        }

        private static string NormalizeTime(string tm)
        {
            if (tm.Length == 0) return "";
            string[] tp = tm.Replace('.', ':').Split(':');
            int hh, mi;
            if (tp.Length != 2 || !int.TryParse(tp[0].Trim(), out hh) || !int.TryParse(tp[1].Trim(), out mi) || hh < 0 || hh > 23 || mi < 0 || mi > 59)
                return "";
            return hh.ToString("00") + ":" + mi.ToString("00");
        }

        private void LoadEvents()
        {
            eventDict.Clear();

            AddBuiltin("1/1", "عید نوروز و آغاز سال نو");
            AddBuiltin("1/2", "تعطیل رسمی نوروز");
            AddBuiltin("1/3", "تعطیل رسمی نوروز");
            AddBuiltin("1/4", "تعطیل رسمی نوروز");
            AddBuiltin("1/12", "روز جمهوری اسلامی");
            AddBuiltin("1/13", "روز طبیعت (سیزده\u200cبدر)");
            AddBuiltin("2/25", "روز بزرگداشت حکیم فردوسی");
            AddBuiltin("3/14", "رحلت حضرت امام خمینی (ره)");
            AddBuiltin("3/15", "قیام ۱۵ خرداد");
            AddBuiltin("6/5", "روز داروسازی و بزرگداشت رازی");
            AddBuiltin("9/30", "شب یلدا (بلندترین شب سال)");
            AddBuiltin("10/1", "آغاز فصل زمستان");
            AddBuiltin("11/12", "بازگشت امام خمینی به ایران");
            AddBuiltin("11/22", "پیروزی انقلاب اسلامی");
            AddBuiltin("12/29", "روز ملی شدن صنعت نفت ایران");

            AddBuiltin("H:1/1", "آغاز سال جدید هجری قمری");
            AddBuiltin("H:1/9", "تاسوعای حسینی");
            AddBuiltin("H:1/10", "عاشورای حسینی");
            AddBuiltin("H:2/20", "اربعین حسینی");
            AddBuiltin("H:2/28", "رحلت پیامبر اکرم (ص) و شهادت امام حسن مجتبی (ع)");
            AddBuiltin("H:2/30", "شهادت امام رضا (ع)");
            AddBuiltin("H:3/8", "شهادت امام حسن عسکری (ع)");
            AddBuiltin("H:3/17", "میلاد پیامبر اکرم (ص) و امام جعفر صادق (ع)");
            AddBuiltin("H:6/3", "شهادت حضرت فاطمه زهرا (س)");
            AddBuiltin("H:6/20", "ولادت حضرت فاطمه زهرا (س)");
            AddBuiltin("H:7/13", "ولادت امام علی (ع)");
            AddBuiltin("H:7/27", "مبعث پیامبر اکرم (ص)");
            AddBuiltin("H:8/3", "ولادت امام حسین (ع)");
            AddBuiltin("H:8/4", "ولادت حضرت ابوالفضل (ع)");
            AddBuiltin("H:8/15", "ولادت امام زمان (عج)");
            AddBuiltin("H:9/1", "آغاز ماه مبارک رمضان");
            AddBuiltin("H:9/15", "ولادت امام حسن مجتبی (ع)");
            AddBuiltin("H:9/21", "شهادت امام علی (ع)");
            AddBuiltin("H:10/1", "عید سعید فطر");
            AddBuiltin("H:10/2", "عید سعید فطر (روز دوم)");
            AddBuiltin("H:10/25", "شهادت امام جعفر صادق (ع)");
            AddBuiltin("H:11/11", "ولادت امام رضا (ع)");
            AddBuiltin("H:12/9", "روز عرفه");
            AddBuiltin("H:12/10", "عید سعید قربان");
            AddBuiltin("H:12/18", "عید سعید غدیر خم");
            AddBuiltin("H:12/20", "ولادت امام موسی کاظم (ع)");
            AddBuiltin("H:12/27", "روز مباهله پیامبر اکرم (ص)");

            string evFile = Path.Combine(localDir, "events.txt");
            if (File.Exists(evFile))
            {
                try
                {
                    foreach (string raw in File.ReadAllLines(evFile, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#")) continue;

                        if (!line.Contains("=")) continue;

                        int idx = line.IndexOf('=');
                        string key = line.Substring(0, idx).Trim();
                        string val = line.Substring(idx + 1).Trim();
                        if (key.Length == 0 || val.Length == 0) continue;

                        string tm;
                        string baseKey = NormalizeKey(key, out tm);
                        if (baseKey == null) continue;
                        tm = NormalizeTime(tm);
                        bool isH = baseKey.StartsWith("H:");
                        bool isG = baseKey.StartsWith("G:");

                        List<EventInfo> list;
                        if (!eventDict.TryGetValue(baseKey, out list))
                        {
                            list = new List<EventInfo>();
                            eventDict[baseKey] = list;
                        }
                        foreach (string part in val.Split('|'))
                        {
                            string t = part.Trim();
                            if (t.Length > 0)
                            {
                                list.Add(new EventInfo
                                {
                                    Tag = isH ? "قمری" : (isG ? "میلادی" : "شمسی"),
                                    Text = t,
                                    Time = tm,
                                    Key = baseKey,
                                    Builtin = false,
                                    SourceLine = line
                                });
                            }
                        }
                    }
                }
                catch { }
            }

        }

        private FontFamily LoadFamily(string preferred, string fallbackName)
        {
            try
            {
                string fontDir = Path.Combine(localDir, "fonts");
                if (Directory.Exists(fontDir))
                {
                    PrivateFontCollection pfc = new PrivateFontCollection();
                    foreach (string file in Directory.GetFiles(fontDir, "*.ttf"))
                    {
                        try { pfc.AddFontFile(file); } catch { }
                    }
                    foreach (FontFamily ff in pfc.Families)
                    {
                        if (ff.Name.IndexOf(preferred, StringComparison.OrdinalIgnoreCase) >= 0) return ff;
                    }
                }
            }
            catch { }
            try { return new FontFamily(fallbackName); } catch { }
            return FontFamily.GenericSansSerif;
        }

        private void RepositionPopup()
        {
            if (!popup.Visible) return;
            targetX = screenBounds.Right - popup.Width - (int)Math.Round(10 * scale);
            targetY = workArea.Bottom - popup.Height - (int)Math.Round(8 * scale);
            if (targetY < screenBounds.Top + (int)(10 * scale))
                targetY = screenBounds.Top + (int)(10 * scale);
            popup.Location = new Point(targetX, targetY);
            popupHitRect = Rectangle.Inflate(new Rectangle(targetX, targetY, popup.Width, popup.Height), (int)(10 * scale), (int)(10 * scale));
            Native.KeepTopMost(popup.Handle);
        }

        private void EditEvent(EventInfo ev, UpcomingForm owner)
        {
            if (ev == null || ev.Builtin) return;
            try
            {
                using (EventDialog dlg = new EventDialog(scale, family, ev))
                {
                    DialogResult res = owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
                    if (res == DialogResult.OK)
                    {
                        ReplaceEvent(ev, dlg.DateType, dlg.Month, dlg.Day, dlg.HasTime, dlg.Hour, dlg.Minute, dlg.EventText);
                        LoadEvents();
                        popup.UpdateContent(DateTime.Now, eventDict);
                        RepositionPopup();
                        if (owner != null) owner.Reload(BuildUpcomingList());
                    }
                }
            }
            catch { }
        }

        private void DeleteEvent(EventInfo ev)
        {
            if (ev == null) return;
            string evFile = Path.Combine(localDir, "events.txt");
            try
            {
                if (ev.Builtin) return; // built-in calendar events are fixed
                if (File.Exists(evFile) && ev.SourceLine.Length > 0)
                {
                    string[] lines = File.ReadAllLines(evFile, Encoding.UTF8);
                    int removeIdx = -1;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        if (lines[i].Trim() == ev.SourceLine) { removeIdx = i; break; }
                    }
                    if (removeIdx >= 0)
                    {
                        List<string> keep = new List<string>();
                        for (int i = 0; i < lines.Length; i++) if (i != removeIdx) keep.Add(lines[i]);
                        string text = keep.Count > 0 ? string.Join("\r\n", keep.ToArray()) + "\r\n" : "";
                        File.WriteAllText(evFile, text, new UTF8Encoding(true));
                    }
                }
            }
            catch { }
        }

        private void EnsureEventsTemplate()
        {
            string evFile = Path.Combine(localDir, "events.txt");
            if (!File.Exists(evFile))
            {
                try
                {
                    File.WriteAllText(evFile,
                        "# قالب: ماه/روز=متن (شمسی)  |  H:ماه/روز=متن (قمری)  |  G:ماه/روز=متن (میلادی)\r\n" +
                        "# با ساعت: ماه/روز@HH:mm=متن  |  H:ماه/روز@HH:mm=متن  |  G:ماه/روز@HH:mm=متن\r\n" +
                        "# مثال:\r\n" +
                        "# 4/10=تولد من\r\n" +
                        "# 4/10@18:30=تولد من (با ساعت)\r\n" +
                        "# H:9/15=ولادت امام حسن مجتبی (ع)\r\n" +
                        "# G:12/25=کریسمس\r\n", Encoding.UTF8);
                }
                catch { }
            }
        }

        private void ReplaceEvent(EventInfo ev, int dateType, int month, int day, bool hasTime, int hour, int minute, string text)
        {
            try
            {
                string evFile = Path.Combine(localDir, "events.txt");
                string line = (dateType == 1 ? "H:" : (dateType == 2 ? "G:" : "")) + month + "/" + day +
                    (hasTime ? "@" + hour.ToString("00") + ":" + minute.ToString("00") : "") +
                    "=" + text.Replace("\r", " ").Replace("\n", " ").Trim();
                if (File.Exists(evFile) && ev.SourceLine.Length > 0)
                {
                    string[] lines = File.ReadAllLines(evFile, Encoding.UTF8);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        if (lines[i].Trim() == ev.SourceLine)
                        {
                            lines[i] = line;
                            File.WriteAllText(evFile, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(true));
                            return;
                        }
                    }
                }
                AppendEvent(dateType, month, day, hasTime, hour, minute, text);
            }
            catch { }
        }

        private void AppendEvent(int dateType, int month, int day, bool hasTime, int hour, int minute, string text)
        {
            try
            {
                EnsureEventsTemplate();
                string evFile = Path.Combine(localDir, "events.txt");
                string line = (dateType == 1 ? "H:" : (dateType == 2 ? "G:" : "")) + month + "/" + day +
                    (hasTime ? "@" + hour.ToString("00") + ":" + minute.ToString("00") : "") +
                    "=" + text.Replace("\r", " ").Replace("\n", " ").Trim();
                File.AppendAllText(evFile, line + "\r\n", new UTF8Encoding(false));
            }
            catch { }
        }

        private bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    if (rk == null) return false;
                    object val = rk.GetValue("ZIG");
                    return val != null && val.ToString().Length > 0;
                }
            }
            catch { return false; }
        }

        private void EnableStartup()
        {
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (rk != null) rk.SetValue("ZIG", "\"" + installedExe + "\" --startup");
                }
            }
            catch { }
        }

        private void DisableStartup()
        {
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (rk != null)
                    {
                        rk.DeleteValue("ZIG", false);
                    }
                }
            }
            catch { }
        }

        private void CheckReminders(DateTime now)
        {
            string day = now.ToString("yyyy-MM-dd");
            if (day != reminderDay)
            {
                reminderDay = day;
                firedReminders.Clear();
            }
            string hm = now.ToString("HH:mm");
            foreach (EventInfo ev in BuildDayEvents(now))
            {
                if (ev.Time != hm) continue;
                string id = day + "|" + ev.Key + "@" + ev.Time + "=" + ev.Text;
                if (firedReminders.Contains(id)) continue;
                firedReminders.Add(id);
                string body = ev.Text;
                if (body.Length > 240) body = body.Substring(0, 237) + "...";
                try { notify.ShowBalloonTip(10000, "زیگ | یادآور", body, ToolTipIcon.Info); } catch { }
            }
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            tickCount++;
            Point pt = Cursor.Position;
            DateTime now = DateTime.Now;

            string curMinute = now.ToString("HH:mm");
            if (curMinute != reminderMinute)
            {
                reminderMinute = curMinute;
                CheckReminders(now);
            }

            // اگر کاربر روی ساعت کلیک کرده و پنل ویندوز بازه، سپر مخفی بمونه
            if (panelOpen)
            {
                Rectangle panelZone = new Rectangle(
                    screenBounds.Right - (int)(460 * scale),
                    screenBounds.Bottom - (int)(520 * scale),
                    (int)(460 * scale),
                    (int)(520 * scale)
                );
                bool outside = !panelZone.Contains(pt);
                bool timeout = (now - panelOpenTime).TotalSeconds > 5.0;
                if (outside || timeout)
                {
                    panelOpen = false;
                    if (!shield.Visible)
                    {
                        shield.Bounds = clockRect;
                        shield.Show();
                    }
                    Native.KeepTopMost(shield.Handle);
                }
                else
                {
                    if (popup.Visible) popup.Hide();
                    return;
                }
            }

            if (shield.Visible) Native.KeepTopMost(shield.Handle);

            if (upcomingOpen)
            {
                if (popup.Visible) popup.Hide();
                animState = AnimState.Hidden;
                animT = 0.0;
                return;
            }

            if (tickCount % 4 == 0 && pt.X > screenBounds.Right - 480 && pt.Y > screenBounds.Bottom - 220)
            {
                Native.KillTaskbarTooltips(screenBounds);
            }

            bool inClock = clockRect.Contains(pt);
            bool inPopup = (animState != AnimState.Hidden) && popupHitRect.Contains(pt);
            bool wantShow = inClock || inPopup;

            if (wantShow)
            {
                if (animState == AnimState.Hidden)
                {
                    popup.UpdateContent(now, eventDict);
                    popup.ResetAnimation();
                    lastMinute = now.ToString("HH:mm");

                    targetX = screenBounds.Right - popup.Width - (int)Math.Round(10 * scale);
                    targetY = workArea.Bottom - popup.Height - (int)Math.Round(8 * scale);
                    if (targetY < screenBounds.Top + (int)(10 * scale))
                        targetY = screenBounds.Top + (int)(10 * scale);

                    popupHitRect = Rectangle.Inflate(new Rectangle(targetX, targetY, popup.Width, popup.Height), (int)(10 * scale), (int)(10 * scale));
                    popup.Opacity = 0.02;
                    popup.Location = new Point(targetX, targetY + (int)Math.Round(8 * scale));
                    popup.Show();
                    Native.KeepTopMost(popup.Handle);
                    animState = AnimState.Showing;
                    animT = 0.0;
                }
                else if (animState == AnimState.Hiding)
                {
                    animState = AnimState.Showing;
                }
            }
            else
            {
                if (animState == AnimState.Visible || animState == AnimState.Showing)
                {
                    animState = AnimState.Hiding;
                }
            }

            if (animState == AnimState.Showing)
            {
                animT += 0.085;
                if (animT > 1.0) animT = 1.0;
                double ease = 1.0 - Math.Pow(1.0 - animT, 3.0);
                popup.Opacity = 0.02 + 0.98 * ease;
                popup.Top = targetY + (int)Math.Round(8 * scale * (1.0 - ease));
                if (animT >= 1.0)
                {
                    animState = AnimState.Visible;
                    popup.Opacity = 1.0;
                    popup.Top = targetY;
                }
            }
            else if (animState == AnimState.Hiding)
            {
                animT -= 0.11;
                if (animT <= 0.0)
                {
                    animT = 0.0;
                    animState = AnimState.Hidden;
                    popup.Hide();
                    popup.Opacity = 1.0;
                }
                else
                {
                    double ease = animT * animT;
                    popup.Opacity = 0.02 + 0.98 * ease;
                    popup.Top = targetY + (int)Math.Round(6 * scale * (1.0 - ease));
                }
            }

            if (animState != AnimState.Hidden)
            {
                popup.Step();
                string curMin = now.ToString("HH:mm");
                if (curMin != lastMinute)
                {
                    lastMinute = curMin;
                    popup.UpdateContent(now, eventDict);
                    targetX = screenBounds.Right - popup.Width - (int)Math.Round(10 * scale);
                    targetY = workArea.Bottom - popup.Height - (int)Math.Round(8 * scale);
                    popupHitRect = Rectangle.Inflate(new Rectangle(targetX, targetY, popup.Width, popup.Height), (int)Math.Round(10 * scale), (int)Math.Round(10 * scale));
                }
            }
        }
    }
}
