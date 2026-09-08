using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace DSHLauncher
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                // npm registry 只接受 TLS 1.2+；.NET Framework 默认协议可能握手失败
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }

            AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs e)
            {
                WriteCrash(e.ExceptionObject as Exception);
            };
            Application.ThreadException += delegate (object s, System.Threading.ThreadExceptionEventArgs e)
            {
                WriteCrash(e.Exception);
            };

            // Headless build check: build the control tree, write a marker, exit.
            if (args.Length > 0 && args[0] == "--smoke")
            {
                MainForm form = new MainForm();
                form.CreateControl();
                ForceCreateControl(form);
                File.WriteAllText(
                    Path.Combine(Path.GetTempPath(), "dshlauncher-smoke.txt"),
                    "OK " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                return 0;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }

        static void WriteCrash(Exception ex)
        {
            try
            {
                string crash = ex == null ? "unknown" : ex.ToString();
                File.WriteAllText(
                    Path.Combine(Path.GetTempPath(), "dshlauncher-crash.log"),
                    crash + Environment.NewLine + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            }
            catch { }
        }

        static void ForceCreateControl(Control c)
        {
            foreach (Control child in c.Controls)
            {
                child.CreateControl();
                ForceCreateControl(child);
            }
            c.CreateControl();
        }
    }

    class RoundedButton : Button
    {
        public Color FillColor { get; set; }
        public Color HoverColor { get; set; }
        public Color PressColor { get; set; }
        public int Radius { get; set; }

        bool hover = false;
        bool press = false;

        public RoundedButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.Transparent;
            ForeColor = Color.White;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 10F);
            Radius = 12;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; press = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); press = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); press = false; Invalidate(); }

        // Suppress the square focus rectangle: WinForms draws it after OnPaint,
        // which would break the rounded look of the focused button.
        protected override bool ShowFocusCues
        {
            get { return false; }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Initialize the buffer with the panel background so anti-aliased
            // rounded corners blend against it instead of uninitialized pixels
            // (which previously showed as a dark frame).
            e.Graphics.Clear(Theme.Bg);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width, Height);
            Color c = press ? PressColor : (hover ? HoverColor : FillColor);
            if (!Enabled) c = Color.FromArgb(110, c); // dim clearly while disabled
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, Rounded(r, Radius));
            Color textColor = Enabled ? ForeColor : Color.FromArgb(130, Color.White);
            TextRenderer.DrawText(g, Text, Font, r, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        static GraphicsPath Rounded(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    /// <summary>
    /// Card-style radio option (used for launch-mode selection). Drawn as a
    /// rounded tile with title + subtitle and a selection dot; keeps RadioButton
    /// semantics so the existing CheckedChanged logic is untouched.
    /// </summary>
    class OptionCard : RadioButton
    {
        public string Title { get; set; }
        public string Subtitle { get; set; }

        bool hover = false;

        public OptionCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            Size = new Size(224, 58);
            BackColor = Theme.Card;
            ForeColor = Theme.Text;
            Font = new Font("Microsoft YaHei UI", 9F);
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        protected override bool ShowFocusCues { get { return false; } }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Bg);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle fill = new Rectangle(0, 0, Width, Height);

            Color bg = Checked ? Theme.AccentSoft : (hover ? Theme.CardHi : Theme.Card);
            using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, Rounded(fill, 10));

            int cx = 18;
            int cy = Height / 2;
            if (Checked)
            {
                using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, cx - 5, cy - 5, 10, 10);
                using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, cx - 2, cy - 2, 4, 4);
            }
            else
            {
                using (Pen p = new Pen(Theme.Muted)) g.DrawEllipse(p, cx - 5, cy - 5, 10, 10);
            }

            Color titleColor = Checked ? Theme.Text : Color.FromArgb(222, 222, 220);
            TextRenderer.DrawText(g, Title, Font, new Point(cx + 14, 10), titleColor, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Subtitle, new Font("Microsoft YaHei UI", 8.5F),
                new Point(cx + 14, 30), Theme.Muted, TextFormatFlags.NoPadding);
        }

        static GraphicsPath Rounded(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    /// <summary>
    /// Colored status badge: a dot whose colour reflects the current state
    /// (idle / starting / running) plus a short label.
    /// </summary>
    class StatusBadge : Control
    {
        string text = "已停止";
        Color dotColor = Theme.StatusIdle;

        public StatusBadge()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Microsoft YaHei UI", 9F);
            Size = new Size(224, 22);
        }

        public void SetState(string t, Color c)
        {
            text = t;
            dotColor = c;
            if (InvokeRequired) BeginInvoke((Action)(delegate { Invalidate(); }));
            else Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(dotColor)) g.FillEllipse(b, 1, 7, 9, 9);
            TextRenderer.DrawText(g, text, Font, new Point(16, 3), Theme.Text, TextFormatFlags.NoPadding);
        }
    }

    /// <summary>
    /// Rounded card container used for the info / status block.
    /// </summary>
    class Card : Panel
    {
        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Bg);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle fill = new Rectangle(0, 0, Width, Height);
            using (SolidBrush b = new SolidBrush(Theme.Card)) g.FillPath(b, Rounded(fill, 10));
        }

        static GraphicsPath Rounded(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(25, 25, 27);
        public static readonly Color Text = Color.FromArgb(236, 236, 234);
        public static readonly Color Muted = Color.FromArgb(152, 152, 150);
        public static readonly Color HeaderBg = Color.FromArgb(18, 18, 20);
        public static readonly Color HeaderText = Color.FromArgb(176, 176, 174);
        public static readonly Color PanelEdge = Color.FromArgb(44, 44, 46);
        public static readonly Color Card = Color.FromArgb(33, 33, 35);
        public static readonly Color CardHi = Color.FromArgb(42, 42, 44);
        public static readonly Color CardEdge = Color.FromArgb(52, 52, 54);
        public static readonly Color LogBg = Color.FromArgb(17, 17, 19);
        public static readonly Color LogText = Color.FromArgb(212, 212, 210);
        public static readonly Color Accent = Color.FromArgb(198, 198, 202);
        public static readonly Color AccentHover = Color.FromArgb(218, 218, 222);
        public static readonly Color AccentPress = Color.FromArgb(170, 170, 174);
        public static readonly Color AccentSoft = Color.FromArgb(46, 46, 48);
        public static readonly Color Danger = Color.FromArgb(200, 82, 82);
        public static readonly Color DangerHover = Color.FromArgb(216, 96, 96);
        public static readonly Color DangerPress = Color.FromArgb(176, 64, 64);
        public static readonly Color ScrollTrack = Color.FromArgb(36, 36, 38);
        public static readonly Color ScrollThumb = Color.FromArgb(74, 74, 76);
        public static readonly Color ScrollThumbHover = Color.FromArgb(94, 94, 96);
        public static readonly Color ScrollThumbDrag = Color.FromArgb(114, 114, 116);
        public static readonly Color StatusOk = Color.FromArgb(96, 188, 114);
        public static readonly Color StatusWarn = Color.FromArgb(216, 176, 96);
        public static readonly Color StatusIdle = Color.FromArgb(122, 122, 120);
    }

    /// <summary>
    /// Slim themed vertical scrollbar used next to the log view (the native
    /// RichTextBox scrollbar is white and clashes with the dark theme).
    /// </summary>
    class ThemeVScroll : Control
    {
        public event Action<int> Scrolled;

        int pos = 0;
        int maxPos = 0;
        int page = 1;
        bool dragging = false;
        bool hover = false;
        int dragStartY = 0;
        int dragStartPos = 0;
        Rectangle thumbRect = Rectangle.Empty;

        public ThemeVScroll()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.LogBg;
            Width = 12;
        }

        public void SetState(int newPos, int newMaxPos, int newPage)
        {
            pos = Math.Max(0, Math.Min(newPos, Math.Max(0, newMaxPos)));
            maxPos = Math.Max(0, newMaxPos);
            page = Math.Max(1, newPage);
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (thumbRect.Contains(e.Location))
            {
                dragging = true;
                dragStartY = e.Y;
                dragStartPos = pos;
                Capture = true;
                Invalidate();
                return;
            }
            if (maxPos > 0)
            {
                int thumbH = ThumbHeight();
                int trackH = Math.Max(1, Height);
                int newPos = (int)Math.Round((e.Y - thumbH / 2f) * (float)maxPos / Math.Max(1, trackH - thumbH));
                pos = Math.Max(0, Math.Min(newPos, maxPos));
                Invalidate();
                if (Scrolled != null) Scrolled(pos);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging)
            {
                int thumbH = ThumbHeight();
                int trackH = Math.Max(1, Height);
                int newPos = dragStartPos + (int)Math.Round((e.Y - dragStartY) * (float)maxPos / Math.Max(1, trackH - thumbH));
                pos = Math.Max(0, Math.Min(newPos, maxPos));
                Invalidate();
                if (Scrolled != null) Scrolled(pos);
                return;
            }
            bool h = thumbRect.Contains(e.Location);
            if (h != hover) { hover = h; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left) { dragging = false; Capture = false; }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (maxPos <= 0 || Scrolled == null) return;
            int newPos = pos - (e.Delta / 120) * 3;
            pos = Math.Max(0, Math.Min(newPos, maxPos));
            Invalidate();
            Scrolled(pos);
        }

        int ThumbHeight()
        {
            int trackH = Height;
            int total = maxPos + page;
            if (total <= 0) return trackH;
            return Math.Max(28, (int)(trackH * (float)page / total));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Theme.ScrollTrack)) g.FillRectangle(b, ClientRectangle);
            int thumbH = ThumbHeight();
            int thumbY = 0;
            if (maxPos > 0)
                thumbY = (int)((Height - thumbH) * (float)pos / maxPos);
            thumbRect = new Rectangle(1, thumbY, Width - 3, thumbH);
            Color c = dragging ? Theme.ScrollThumbDrag : (hover ? Theme.ScrollThumbHover : Theme.ScrollThumb);
            using (GraphicsPath gp = RoundedRect(thumbRect, (Width - 3) / 2))
            using (SolidBrush tb = new SolidBrush(c)) g.FillPath(tb, gp);
        }

        static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    /// <summary>
    /// Read-only log console built on RichTextBox: native text selection,
    /// Ctrl+C copy, Ctrl+A select-all, plus a coloured line per message.
    /// </summary>
    class LogView : RichTextBox
    {
        public LogView()
        {
            ReadOnly = true;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.LogBg;
            ForeColor = Theme.LogText;
            Font = new Font("Consolas", 9.5F);
            DetectUrls = false;
            WordWrap = true;
            HideSelection = false;
            ScrollBars = RichTextBoxScrollBars.Vertical; // native scrolling stays on; the bar itself is clipped out of view
            ShortcutsEnabled = true;
        }

        public void AddLine(string timestamp, string message, Color color)
        {
            SelectionStart = TextLength;
            SelectionLength = 0;
            SelectionColor = Theme.Muted;
            AppendText(timestamp + "  ");
            SelectionColor = color;
            AppendText(message + Environment.NewLine);
            SelectionColor = ForeColor;
            SelectionStart = TextLength;
            ScrollToCaret();
        }

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref POINT lParam);

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref RECT lParam);

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        const int EM_SETSCROLLPOS = 0x04DE;
        const int EM_SETRECT = 0x00B3;
        int rightInsetPixels = 0;

        /// <summary>
        /// Reserve a right-side strip for the watermark by shrinking the
        /// RichEdit format rectangle. The native scrollbar stays enabled, so
        /// wheel scrolling keeps working.
        /// </summary>
        public void SetWatermarkInset(int inset)
        {
            rightInsetPixels = inset;
            ApplyContentRect();
        }

        void ApplyContentRect()
        {
            if (!IsHandleCreated || rightInsetPixels <= 0) return;
            RECT rc = new RECT
            {
                Left = 0,
                Top = 0,
                Right = Math.Max(0, ClientSize.Width - rightInsetPixels),
                Bottom = ClientSize.Height
            };
            SendMessage(Handle, EM_SETRECT, IntPtr.Zero, ref rc);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyContentRect();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyContentRect();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            Focus();
        }

        // ---- themed scrollbar sync ----

        [DllImport("user32.dll")]
        static extern bool GetScrollInfo(IntPtr hWnd, int fnBar, ref SCROLLINFO lpsi);

        [StructLayout(LayoutKind.Sequential)]
        struct SCROLLINFO
        {
            public int cbSize;
            public int fMask;
            public int nMin;
            public int nMax;
            public int nPage;
            public int nPos;
            public int nTrackPos;
        }

        const int SB_VERT = 1;
        const int SIF_ALL = 0x17;

        ThemeVScroll vbar;

        public void AttachVScroll(ThemeVScroll v)
        {
            vbar = v;
            v.Scrolled += delegate (int newPos) { SetScrollPos(newPos); };
            SyncVBar();
        }

        void SetScrollPos(int newPos)
        {
            if (!IsHandleCreated) return;
            POINT pt = new POINT { X = 0, Y = newPos };
            SendMessage(Handle, EM_SETSCROLLPOS, IntPtr.Zero, ref pt);
            Invalidate();
            SyncVBar();
        }

        void SyncVBar()
        {
            if (vbar == null || !IsHandleCreated) return;
            SCROLLINFO si = new SCROLLINFO();
            si.cbSize = Marshal.SizeOf(typeof(SCROLLINFO));
            si.fMask = SIF_ALL;
            if (GetScrollInfo(Handle, SB_VERT, ref si))
            {
                int max = Math.Max(0, si.nMax - si.nPage + 1);
                vbar.SetState(si.nPos, max, si.nPage);
            }
        }

        protected override void OnVScroll(EventArgs e)
        {
            base.OnVScroll(e);
            SyncVBar();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            SyncVBar();
        }

    }

    /// <summary>
    /// Bottom-right watermark overlay drawn above the log view. Mouse events
    /// pass through via WM_NCHITTEST so the log view keeps native selection.
    /// </summary>
    class Watermark : Control
    {
        readonly Image image;

        public Watermark(Image img, int displayWidth)
        {
            image = img;
            // SupportsTransparentBackColor keeps the PNG alpha channel. Do NOT
            // enable OptimizedDoubleBuffer (its backing bitmap is opaque) and
            // do NOT use WS_EX_TRANSPARENT (it fights WinForms' transparent
            // painting and leaves a grey rectangle behind).
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint, true);
            BackColor = Color.Transparent;
            int h = Math.Max(1, (int)(img.Height * (float)displayWidth / Math.Max(1, img.Width)));
            Size = new Size(displayWidth, h);
        }

        // Mouse pass-through: route hit-testing to the log view underneath.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0084) // WM_NCHITTEST
            {
                m.Result = (IntPtr)(-1); // HTTRANSPARENT
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (image != null) e.Graphics.DrawImage(image, 0, 0, Width, Height);
        }
    }

    class MainForm : Form
    {
        // ---- configuration ----
        const int port = 3080;
        const string BinRel = @"apps\cli\src\bin.ts";
        const string EdgePath = @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe";
        const string ChromePath = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
        static string Url { get { return "http://127.0.0.1:" + port; } }
        static string PidFile { get { return Path.Combine(Path.GetTempPath(), "dsh-web.pid"); } }

        // ---- title bar: follow the system light/dark theme ----
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        static bool SystemUsesDarkTheme()
        {
            try
            {
                object v = Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 1);
                return v != null && Convert.ToInt32(v) == 0;
            }
            catch { return false; }
        }

        void ApplyTitleBarTheme()
        {
            try
            {
                if (!IsHandleCreated) return;
                int dark = SystemUsesDarkTheme() ? 1 : 0;
                DwmSetWindowAttribute(Handle, 20, ref dark, 4); // DWMWA_USE_IMMERSIVE_DARK_MODE (Win10 20H1+)
                DwmSetWindowAttribute(Handle, 19, ref dark, 4); // legacy attribute, harmless if unsupported
            }
            catch { }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x001A) // WM_SETTINGCHANGE: re-sync the title bar on theme switch
            {
                try { ApplyTitleBarTheme(); } catch { }
            }
        }

        // ---- runtime state ----
        Process serverProc = null;
        string serverProcId = null;
        string webUrl = null;           // dsh web 打印的带 token 认证地址（跨线程：string 引用赋值原子）
        string dshRoot = null;          // resolved DeepSeek Harness root (source mode)
        string launchMode = "npx";      // "npx" | "source"
        bool configuring = false;       // guard for radio events during startup
        string dshVersion = null;       // detected local DSH version

        // ---- controls ----
        SplitContainer split;
        RoundedButton btnStart;
        RoundedButton btnStop;
        StatusBadge badge;
        Card infoCard;
        Label status;
        Label header;
        LogView log;
        Watermark wm;
        LinkLabel changeLink;
        OptionCard rbNpx;
        OptionCard rbSource;

        public MainForm()
        {
            BuildUi();
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        }

        void BuildUi()
        {
            Text = "DSH 桌面启动器";
            ClientSize = new Size(1040, 660);
            MinimumSize = new Size(900, 560);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;

            split = new SplitContainer();
            split.Dock = DockStyle.Fill;
            split.FixedPanel = FixedPanel.Panel1;
            split.SplitterWidth = 6;
            split.IsSplitterFixed = true;
            split.BackColor = Theme.PanelEdge;
            split.Panel2.BackColor = Theme.LogBg;

            // ---------- left: branding + controls ----------
            Panel1_Frame();

            // ---------- right: command-line log ----------
            header = new Label();
            header.Text = "命令行动态输出 · dsh web 实时日志";
            header.Dock = DockStyle.Top;
            header.Height = 34;
            header.Padding = new Padding(14, 8, 0, 0);
            header.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            header.ForeColor = Theme.HeaderText;
            header.BackColor = Theme.HeaderBg;
            header.TextAlign = ContentAlignment.MiddleLeft;

            // ---------- log view ----------
            log = new LogView();
            log.Location = new Point(0, 0);

            // The holder clips the log's native scrollbar out of view while
            // RichEdit keeps managing scrolling (wheel, ranges) natively.
            Panel logHolder = new Panel();
            logHolder.Dock = DockStyle.Fill;
            logHolder.BackColor = Theme.LogBg;
            logHolder.Controls.Add(log);

            ThemeVScroll vbar = new ThemeVScroll();
            vbar.Dock = DockStyle.Right;

            split.Panel2.Controls.Add(logHolder);
            split.Panel2.Controls.Add(vbar);
            split.Panel2.Controls.Add(header);

            logHolder.Resize += delegate
            {
                log.Width = logHolder.ClientSize.Width + 20;   // overflow pushes the native bar outside
                log.Height = logHolder.ClientSize.Height;
                logHolder.Region = new Region(new Rectangle(0, 0, logHolder.ClientSize.Width, logHolder.ClientSize.Height));
            };

            AddWatermark();

            log.AttachVScroll(vbar);

            Controls.Add(split);
            Log("> DSH 桌面启动器就绪。点击左侧按钮开始。");
            Log("> 监听端口: " + Url);
            Log("> dsh web 日志将实时显示在下方。");
        }

        void AddWatermark()
        {
            try
            {
                using (Stream rs = Assembly.GetExecutingAssembly().GetManifestResourceStream("DSHLauncher.watermark.png"))
                {
                    if (rs == null) return;
                    wm = new Watermark(new Bitmap(rs), 160); // scaled down so the reserved strip stays slim
                }
                split.Panel2.Controls.Add(wm);
                wm.BringToFront();
                split.Panel2.Resize += delegate { PositionWatermark(); };
                PositionWatermark();
                // Keep log text out of the watermark strip: format and scroll
                // only in the area left of the image.
                log.SetWatermarkInset(wm.Width + 24);
            }
            catch { }
        }

        void PositionWatermark()
        {
            if (wm == null) return;
            const int margin = 14;
            wm.Location = new Point(
                split.Panel2.ClientSize.Width - wm.Width - margin,
                split.Panel2.ClientSize.Height - wm.Height - margin);
        }

        void Panel1_Frame()
        {
            Panel p = split.Panel1;
            p.BackColor = Theme.Bg;

            Label title = new Label();
            title.Text = "DSH 桌面启动器";
            title.Location = new Point(20, 20);
            title.Size = new Size(224, 30);
            title.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold);
            title.ForeColor = Theme.Text;

            Label subtitle = new Label();
            subtitle.Text = "DeepSeek Harness";
            subtitle.Location = new Point(21, 54);
            subtitle.Size = new Size(224, 20);
            subtitle.Font = new Font("Microsoft YaHei UI", 9F);
            subtitle.ForeColor = Theme.Muted;

            badge = new StatusBadge();
            badge.Location = new Point(20, 84);
            badge.Size = new Size(224, 22);

            Panel divider = new Panel();
            divider.Location = new Point(20, 116);
            divider.Size = new Size(224, 1);
            divider.BackColor = Theme.PanelEdge;

            rbNpx = new OptionCard();
            rbNpx.Title = "npx 启动";
            rbNpx.Subtitle = "无需本地安装，自动下载";
            rbNpx.Location = new Point(20, 130);
            rbNpx.CheckedChanged += delegate
            {
                if (configuring || !rbNpx.Checked) return;
                launchMode = "npx";
                SaveConfig();
                Log("> 已切换到 npx 模式（npx @deepseek-ai/dsh）。");
                UpdateStatusText();
            };

            rbSource = new OptionCard();
            rbSource.Title = "源码目录启动";
            rbSource.Subtitle = "使用本地 DSH 源码运行";
            rbSource.Location = new Point(20, 196);
            rbSource.CheckedChanged += delegate
            {
                if (configuring || !rbSource.Checked) return;
                launchMode = "source";
                if (!IsValidDshRoot(dshRoot)) dshRoot = ResolveDshRoot();
                if (!IsValidDshRoot(dshRoot))
                {
                    Log("> 请选择 DSH 源码目录。");
                    if (!PromptForDshRoot()) Log("  x 未配置 DSH 目录。");
                }
                SaveConfig();
                Log("> 已切换到源码目录模式: " + (dshRoot ?? "（未配置）"));
                UpdateStatusText();
            };

            btnStart = new RoundedButton();
            btnStart.Text = "启动DSH / 重新打开窗口";
            btnStart.Location = new Point(20, 268);
            btnStart.Size = new Size(224, 46);
            btnStart.FillColor = Theme.Accent;
            btnStart.ForeColor = Color.FromArgb(26, 26, 28); // dark text on the light button
            btnStart.HoverColor = Theme.AccentHover;
            btnStart.PressColor = Theme.AccentPress;
            btnStart.Click += delegate { btnStart.Enabled = false; ThreadPool.QueueUserWorkItem(delegate { StartOrReopen(); }); };

            btnStop = new RoundedButton();
            btnStop.Text = "关闭DSH";
            btnStop.Location = new Point(20, 322);
            btnStop.Size = new Size(224, 46);
            btnStop.FillColor = Color.FromArgb(44, 44, 46);     // neutral grey, no loud red
            btnStop.HoverColor = Color.FromArgb(56, 56, 58);
            btnStop.PressColor = Color.FromArgb(36, 36, 38);
            btnStop.Click += delegate { ThreadPool.QueueUserWorkItem(delegate { StopDsh(); }); };

            infoCard = new Card();
            infoCard.Location = new Point(20, 384);
            infoCard.Size = new Size(224, 128);

            status = new Label();
            status.Location = new Point(14, 10);
            status.Size = new Size(196, 108);
            status.BackColor = Theme.Card;
            status.ForeColor = Theme.Muted;
            status.Font = new Font("Microsoft YaHei UI", 8.5F);

            infoCard.Controls.Add(status);

            changeLink = new LinkLabel();
            changeLink.Text = "更改DSH目录...";
            changeLink.Location = new Point(20, 526);
            changeLink.AutoSize = true;
            changeLink.LinkColor = Theme.Accent;
            changeLink.ActiveLinkColor = Theme.AccentHover;
            changeLink.Font = new Font("Microsoft YaHei UI", 9F);
            changeLink.LinkClicked += delegate
            {
                if (PromptForDshRoot())
                {
                    launchMode = "source";
                    SaveConfig();
                    UpdateStatusText();
                    Log("> 已更新 DSH 目录: " + dshRoot);
                }
                else
                {
                    Log("  未更改 DSH 目录。");
                }
            };

            p.Controls.Add(title);
            p.Controls.Add(subtitle);
            p.Controls.Add(badge);
            p.Controls.Add(divider);
            p.Controls.Add(rbNpx);
            p.Controls.Add(rbSource);
            p.Controls.Add(btnStart);
            p.Controls.Add(btnStop);
            p.Controls.Add(infoCard);
            p.Controls.Add(changeLink);

            UpdateStatusText();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                split.Panel1MinSize = 250;
                split.Panel2MinSize = 440;
                split.SplitterDistance = 266;
            }
            catch { }

            ApplyTitleBarTheme();

            LoadConfig();

            configuring = true;
            rbNpx.Checked = (launchMode == "npx");
            rbSource.Checked = (launchMode == "source");
            configuring = false;

            if (launchMode == "source")
            {
                dshRoot = ResolveDshRoot();
                if (dshRoot == null)
                {
                    Log("> 未找到 DeepSeek Harness 源码目录，请在弹出的窗口中选择（包含 " + BinRel + " 的目录）。");
                    if (PromptForDshRoot())
                    {
                        Log("  已配置 DSH 目录: " + dshRoot);
                    }
                    else
                    {
                        Log("  x 未配置 DSH 目录。可随时点击左下角「更改DSH目录...」重新选择。");
                    }
                }
                else
                {
                    Log("> DSH 目录: " + dshRoot);
                }
            }
            else
            {
                Log("> 启动方式: npx @deepseek-ai/dsh（无需本地安装，首次运行自动下载）");
            }
            UpdateStatusText();

            // 版本检测与更新检查（后台线程，不阻塞界面）
            ThreadPool.QueueUserWorkItem(delegate { DetectVersionAndCheckUpdate(); });
        }

        // ---------- launch mode + DSH root resolution ----------

        void LoadConfig()
        {
            string[] configs = new string[] { ConfigPath(), ConfigPathFallback() };
            foreach (string cfg in configs)
            {
                try
                {
                    if (!File.Exists(cfg)) continue;
                    string[] lines = File.ReadAllLines(cfg);
                    if (lines.Length == 0) continue;
                    string first = (lines[0] ?? "").Trim().ToLowerInvariant();
                    string root = lines.Length > 1 ? (lines[1] ?? "").Trim() : "";
                    if (first == "npx")
                    {
                        launchMode = "npx";
                        dshRoot = null;
                        return;
                    }
                    if (first == "source")
                    {
                        launchMode = "source";
                        dshRoot = root.Length == 0 ? null : root;
                        return;
                    }
                    // legacy format: the first line was the root path itself
                    launchMode = "source";
                    dshRoot = first;
                    return;
                }
                catch { }
            }
        }

        void UpdateStatusText()
        {
            if (status == null) return;
            string root = (dshRoot == null || dshRoot.Length == 0) ? "（未配置）" : dshRoot;
            string modeText = (launchMode == "npx")
                ? "npx @deepseek-ai/dsh"
                : "源码目录\nDSH目录: " + root;
            string ver = dshVersion == null ? "读取中…" : dshVersion;
            status.Text = "启动方式: " + modeText
                + "\nDSH版本: " + ver
                + "\n监听:  " + Url
                + "\n日志:  %TEMP%\\dsh-web.*.log";
        }

        static string ExeDir()
        {
            try { return Path.GetDirectoryName(Application.ExecutablePath); }
            catch { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        static string ConfigPath()
        {
            return Path.Combine(ExeDir(), "DSHLauncher.ini");
        }

        static string ConfigPathFallback()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DSHLauncher", "DSHLauncher.ini");
        }

        static bool IsValidDshRoot(string root)
        {
            try
            {
                return !String.IsNullOrEmpty(root) && File.Exists(Path.Combine(root, BinRel));
            }
            catch { return false; }
        }

        string ResolveDshRoot()
        {
            // 1. DSH_ROOT environment variable
            string env = Environment.GetEnvironmentVariable("DSH_ROOT");
            if (IsValidDshRoot(env)) return env;

            // 2. path already loaded from the config file
            if (IsValidDshRoot(dshRoot)) return dshRoot;

            // 3. walk up from the exe location (exe placed inside a DSH checkout)
            string dir = ExeDir();
            for (int i = 0; i < 6 && !String.IsNullOrEmpty(dir); i++)
            {
                if (IsValidDshRoot(dir)) return dir;
                try { dir = Path.GetDirectoryName(dir); }
                catch { dir = null; }
            }
            return null;
        }

        bool PromptForDshRoot()
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "请选择 DeepSeek Harness 安装目录（包含 " + BinRel + " 的目录）";
                dlg.ShowNewFolderButton = false;
                if (dlg.ShowDialog(this) == DialogResult.OK && IsValidDshRoot(dlg.SelectedPath))
                {
                    dshRoot = dlg.SelectedPath;
                    SaveConfig();
                    return true;
                }
            }
            return false;
        }

        void SaveConfig()
        {
            string content = launchMode + Environment.NewLine + (dshRoot == null ? "" : dshRoot);
            string[] targets = new string[] { ConfigPath(), ConfigPathFallback() };
            foreach (string cfg in targets)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(cfg));
                    File.WriteAllText(cfg, content, new UTF8Encoding(false));
                    return;
                }
                catch { }
            }
        }

        // ---- UI-safe logging ----
        void Log(string message)
        {
            if (log == null) return;
            if (log.InvokeRequired)
            {
                log.BeginInvoke((Action)(delegate { LogLine(message); }));
            }
            else
            {
                LogLine(message);
            }
        }

        void LogLine(string message)
        {
            string ts = DateTime.Now.ToString("HH:mm:ss");
            Color mc = Theme.LogText;
            if (message.StartsWith(">", StringComparison.Ordinal)) mc = Theme.Accent;
            else if (message.StartsWith("   [err]", StringComparison.Ordinal)) mc = Theme.Danger;
            log.AddLine(ts, message, mc);
        }

        void SetStatus(string text)
        {
            if (status == null) return;
            if (status.InvokeRequired)
            {
                status.BeginInvoke((Action)(delegate { SetStatus(text); }));
            }
            else
            {
                status.Text = text;
            }
        }

        // ---- version detection & update check ----

        string ReadPackageVersion(string packageDir)
        {
            try
            {
                string pkg = Path.Combine(packageDir, "package.json");
                if (!File.Exists(pkg)) return null;
                string text = File.ReadAllText(pkg);
                Match m = Regex.Match(text, "\"version\"\\s*:\\s*\"([^\"]+)\"");
                return m.Success ? m.Groups[1].Value : null;
            }
            catch { return null; }
        }

        void DetectVersionAndCheckUpdate()
        {
            string local = null;
            if (launchMode == "source")
            {
                if (IsValidDshRoot(dshRoot)) local = ReadPackageVersion(dshRoot);
            }
            else
            {
                // npx 模式：若本机全局安装了 dsh，以它近似当前版本；否则 npx 按需下载，无法预知
                string globalDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "npm", "node_modules", "@deepseek-ai", "dsh");
                if (Directory.Exists(globalDir)) local = ReadPackageVersion(globalDir);
            }
            dshVersion = local;
            RefreshStatusText();

            Dictionary<string, string> tags = QueryNpmDistTags();
            if (tags == null || tags.Count == 0)
            {
                if (local != null)
                    Log("> 已读取 DSH 版本 " + local + "（无法连接 npm registry，跳过更新检查）。");
                else
                    Log("> 未能读取本地 DSH 版本，且无法连接 npm registry。");
                return;
            }

            string latest = tags.ContainsKey("latest") ? tags["latest"] : null; // 正式/推荐线
            string rc = tags.ContainsKey("rc") ? tags["rc"]
                      : (tags.ContainsKey("next") ? tags["next"] : null);      // RC 线
            string alpha = tags.ContainsKey("alpha") ? tags["alpha"] : null;   // Alpha 线

            Log("> npm 版本线: 正式/推荐(latest)=" + (latest ?? "-")
                + ", RC=" + (rc ?? "-") + ", Alpha=" + (alpha ?? "-"));

            if (local == null)
            {
                Log("> 当前 npx 模式将使用 npm 推荐版本（latest）: " + (latest ?? "-") + "。");
                return;
            }

            // 按本地版本后缀判定它属于哪条线，并用该线最新版对比
            string lv = local.ToLowerInvariant();
            string lineName;
            string lineHead;
            if (lv.Contains("-alpha") || lv.Contains("-beta")) { lineName = "Alpha"; lineHead = alpha; }
            else if (lv.Contains("-rc")) { lineName = "RC"; lineHead = rc ?? latest; }
            else { lineName = "稳定/正式"; lineHead = latest; }

            if (String.IsNullOrEmpty(lineHead))
            {
                Log("> 本地 DSH " + local + "（" + lineName + " 线，npm 无对应版本可对比）。");
                return;
            }
            int cmp = CompareVersions(lineHead, local);
            if (cmp > 0)
                Log("> 本地 DSH " + local + "（" + lineName + " 线）有新版: " + lineHead + "。");
            else
                Log("> 本地 DSH " + local + " 已是 " + lineName + " 线最新版本。");
        }

        /// <summary>查询 npm dist-tags（latest / next / rc / alpha 等版本线标签）。</summary>
        Dictionary<string, string> QueryNpmDistTags()
        {
            // 依次尝试：npm 配置的 registry（如国内镜像）→ 官方 registry
            List<string> endpoints = new List<string>();
            string configured = ReadNpmRegistry();
            if (configured != null) endpoints.Add(configured);
            endpoints.Add("https://registry.npmjs.org");

            foreach (string endpoint in endpoints)
            {
                try
                {
                    string url = endpoint.TrimEnd('/') + "/@deepseek-ai/dsh";
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "GET";
                    req.Timeout = 10000;
                    req.UserAgent = "DSHLauncher";
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        string body = sr.ReadToEnd();
                        Match dt = Regex.Match(body, "\"dist-tags\"\\s*:\\s*\\{(.*?)\\}", RegexOptions.Singleline);
                        if (!dt.Success) return new Dictionary<string, string>();
                        Dictionary<string, string> tags = new Dictionary<string, string>();
                        foreach (Match m in Regex.Matches(dt.Groups[1].Value, "\"([A-Za-z0-9_-]+)\"\\s*:\\s*\"([^\"]+)\""))
                            tags[m.Groups[1].Value] = m.Groups[2].Value;
                        if (tags.Count > 0) return tags;
                    }
                }
                catch { }
            }
            return null;
        }

        /// <summary>读取 ~/.npmrc 中配置的 registry（便于走国内镜像）；未配置返回 null。</summary>
        static string ReadNpmRegistry()
        {
            try
            {
                string npmrc = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".npmrc");
                if (File.Exists(npmrc))
                {
                    foreach (string line in File.ReadAllLines(npmrc))
                    {
                        string t = line.Trim();
                        if (t.StartsWith("registry=", StringComparison.OrdinalIgnoreCase))
                        {
                            string v = t.Substring("registry=".Length).Trim();
                            if (v.Length > 0) return v.TrimEnd('/');
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        void RefreshStatusText()
        {
            if (status == null) return;
            if (status.InvokeRequired) status.BeginInvoke((Action)delegate { UpdateStatusText(); });
            else UpdateStatusText();
        }

        /// <summary>Semver 比较：a &lt; b 返回负数，a == b 返回 0，a &gt; b 返回正数。</summary>
        static int CompareVersions(string a, string b)
        {
            try
            {
                a = a.Trim().TrimStart('v');
                b = b.Trim().TrimStart('v');
                string[] ac = a.Split('-');
                string[] bc = b.Split('-');
                int[] an = ParseVersionCore(ac[0]);
                int[] bn = ParseVersionCore(bc[0]);
                for (int i = 0; i < an.Length && i < bn.Length; i++)
                    if (an[i] != bn[i]) return an[i].CompareTo(bn[i]);
                if (an.Length != bn.Length) return an.Length.CompareTo(bn.Length);
                bool aPre = ac.Length > 1, bPre = bc.Length > 1;
                if (aPre != bPre) return aPre ? -1 : 1; // 稳定版大于预发布
                if (!aPre) return 0;
                return ComparePrerelease(ac[1], bc[1]);
            }
            catch { return String.Compare(a, b, StringComparison.Ordinal); }
        }

        static int[] ParseVersionCore(string s)
        {
            string[] parts = s.Split('.');
            int[] r = new int[3];
            for (int i = 0; i < 3; i++)
            {
                int v = 0;
                if (i < parts.Length) int.TryParse(parts[i], out v);
                r[i] = v;
            }
            return r;
        }

        static int ComparePrerelease(string a, string b)
        {
            string[] as_ = a.Split('.');
            string[] bs = b.Split('.');
            int n = Math.Min(as_.Length, bs.Length);
            for (int i = 0; i < n; i++)
            {
                int x, y;
                bool ax = int.TryParse(as_[i], out x);
                bool by = int.TryParse(bs[i], out y);
                if (ax && by)
                {
                    if (x != y) return x.CompareTo(y);
                }
                else if (ax != by)
                {
                    return ax ? -1 : 1; // 数字段小于字母段
                }
                else
                {
                    int c = String.Compare(as_[i], bs[i], StringComparison.Ordinal);
                    if (c != 0) return c;
                }
            }
            return as_.Length.CompareTo(bs.Length);
        }

        // ---- HTTP readiness probe ----
        bool ProbeHttp()
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(Url);
                req.Method = "GET";
                req.Timeout = 2000;
                req.AllowAutoRedirect = false;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    // 新版 dsh web 对未带 token 的请求返回 401：只要收到 HTTP
                    // 响应就说明服务已在线，不再要求 200。
                    return true;
                }
            }
            catch (WebException we)
            {
                // 4xx/5xx 会抛 WebException 但带有 Response，同样说明服务在线；
                // 连接被拒绝 / 超时则没有 Response。
                return we.Response != null;
            }
            catch
            {
                return false;
            }
        }

        // ---- start or reopen (idempotent) ----
        void StartOrReopen()
        {
            try
            {
                Log("> 检查服务是否运行 ...");
                if (ProbeHttp())
                {
                    Log("  服务已在运行，重新打开窗口。");
                    Log("  提示: 新版 dsh web 需要启动时生成的 token 才能进入；若页面提示未授权，请先点「关闭DSH」再重新启动。");
                    badge.SetState("运行中", Theme.StatusOk);
                    OpenAppWindow();
                    return;
                }

                Log("> 启动 dsh web ...");
                StartServer();
                Log("  等待服务就绪 ...");
                bool ready = false;
                for (int i = 0; i < 60; i++)
                {
                    Thread.Sleep(500);
                    // 出现 `dsh web:` 就绪行即视为就绪（比 HTTP 轮询更快更可靠）
                    if (ProbeHttp() || webUrl != null) { ready = true; break; }
                    if (serverProc != null && serverProc.HasExited) break;
                }

                if (!ready)
                {
                    if (launchMode == "npx")
                    {
                        Log("  x 服务未在 30 秒内就绪。npx 首次下载可能较慢，请查看上方日志；也可在终端手动运行 npx -y @deepseek-ai/dsh web 排查。");
                    }
                    else
                    {
                        Log("  x 服务未在 30 秒内就绪。请在 " + dshRoot + " 手动运行 dsh web 排查。");
                    }
                    return;
                }

                Log("  服务就绪。");
                badge.SetState("运行中", Theme.StatusOk);
                OpenAppWindow();
            }
            catch (Exception ex)
            {
                Log("  ERROR: " + ex.Message);
            }
            finally
            {
                Log("> 完成。");
                BeginInvoke((Action)(delegate { btnStart.Enabled = true; }));
            }
        }

        void StartServer()
        {
            try
            {
                using (Process nodeProbe = Process.Start("node", "--version"))
                {
                    if (nodeProbe == null) throw new Exception("node not found");
                    nodeProbe.WaitForExit(3000);
                    if (nodeProbe.ExitCode != 0) throw new Exception("node exited " + nodeProbe.ExitCode);
                }
            }
            catch
            {
                Log("  x 未找到 Node.js。请先安装 Node.js（含 npx）并确保 node 在 PATH 中。");
                return;
            }

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;

            if (launchMode == "npx")
            {
                psi.FileName = "cmd.exe";
                psi.WorkingDirectory = ExeDir();
                psi.Arguments = "/c npx -y @deepseek-ai/dsh web --no-open --port " + port;
                Log("  使用 npx @deepseek-ai/dsh 启动（首次运行会自动下载 DSH，请耐心等待）。");
            }
            else
            {
                if (dshRoot == null || !IsValidDshRoot(dshRoot))
                {
                    Log("  x 未配置有效的 DSH 目录。请点击左下角「更改DSH目录...」选择 DeepSeek Harness 源码目录。");
                    return;
                }
                string bin = Path.Combine(dshRoot, BinRel);
                if (!File.Exists(bin))
                {
                    Log("  x 找不到 " + bin);
                    return;
                }
                psi.FileName = "node";
                psi.WorkingDirectory = dshRoot;
                psi.Arguments = "--import tsx/esm apps/cli/src/bin.ts web --no-open --port " + port;
            }

            webUrl = null; // 每次启动前重置认证地址
            serverProc = new Process();
            serverProc.StartInfo = psi;
            serverProc.OutputDataReceived += delegate (object s, DataReceivedEventArgs e)
            {
                if (!String.IsNullOrEmpty(e.Data))
                {
                    TryCaptureWebUrl(e.Data);
                    Log("   " + e.Data);
                }
            };
            serverProc.ErrorDataReceived += delegate (object s, DataReceivedEventArgs e)
            {
                if (!String.IsNullOrEmpty(e.Data)) Log("   [err] " + e.Data);
            };
            serverProc.Start();
            serverProcId = serverProc.Id.ToString();
            try { File.WriteAllText(PidFile, serverProcId); } catch { }
            serverProc.BeginOutputReadLine();
            serverProc.BeginErrorReadLine();

            Log("  已启动 dsh web（PID " + serverProcId + "）。");
            badge.SetState("启动中", Theme.StatusWarn);
        }

        /// <summary>
        /// 捕获 dsh web 打印的 `dsh web: <url>` 就绪行中的认证地址。新版 dsh
        /// web 的根路径需要启动 token 才能访问，token 只出现在该输出行里。
        /// </summary>
        void TryCaptureWebUrl(string data)
        {
            string line = data.TrimStart();
            if (!line.StartsWith("dsh web: ", StringComparison.Ordinal)) return;
            string rest = line.Substring("dsh web: ".Length).Trim();
            int sp = rest.IndexOf(' ');
            if (sp > 0) rest = rest.Substring(0, sp); // 去掉可选的 " (LAN: ...)"
            if (rest.StartsWith("http://") || rest.StartsWith("https://"))
            {
                webUrl = rest;
                Log("  -> 已捕获 DSH Web 认证地址，将用它打开窗口。");
            }
        }

        void OpenAppWindow()
        {
            string target = (webUrl != null && webUrl.Length > 0) ? webUrl : Url;
            string browser = null;
            if (File.Exists(EdgePath)) browser = EdgePath;
            else if (File.Exists(ChromePath)) browser = ChromePath;

            try
            {
                if (browser != null)
                {
                    Process.Start(browser, "--app=\"" + target + "\" --window-size=1440,900");
                    Log("  已打开独立桌面窗口（--app 模式）。");
                }
                else
                {
                    Process.Start(target);
                    Log("  未找到 Edge/Chrome，已用默认浏览器打开。");
                }
            }
            catch (Exception ex)
            {
                Log("  打开窗口失败: " + ex.Message);
            }
        }

        // ---- stop ----
        void StopDsh()
        {
            try
            {
                Log("> 停止 dsh web ...");
                int pid = 0;
                bool killed = false;

                if (File.Exists(PidFile))
                {
                    if (int.TryParse(File.ReadAllText(PidFile).Trim(), out pid))
                    {
                        killed = TryKillProcess(pid);
                        if (killed) Log("  已停止 dsh web（PID " + pid + "）。");
                        else Log("  PID " + pid + " 已不存在。");
                    }
                    try { File.Delete(PidFile); } catch { }
                }

                if (!killed && serverProc != null)
                {
                    try
                    {
                        if (!serverProc.HasExited)
                        {
                            serverProc.Kill();
                            killed = true;
                            Log("  已停止 dsh web（PID " + serverProc.Id + "）。");
                        }
                    }
                    catch (Exception ex) { Log("  停止失败: " + ex.Message); }
                }

                if (!killed)
                {
                    Log("  未找到由本启动器启动的服务。可打开任务管理器结束命令行含 apps\\cli\\src\\bin.ts 的 node.exe。");
                }
                badge.SetState("已停止", Theme.StatusIdle);
            }
            catch (Exception ex)
            {
                Log("  ERROR: " + ex.Message);
            }
        }

        bool TryKillProcess(int pid)
        {
            try
            {
                Process p = Process.GetProcessById(pid);
                p.Kill();
                p.WaitForExit(3000);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
