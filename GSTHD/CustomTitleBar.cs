using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>
    /// Title bar drawn by the application, for a borderless window: icon, title, and
    /// Settings (gear) / Minimize / Maximize / Close buttons. The window cannot be maximized: the Maximize
    /// button is drawn disabled, as Windows does for a non-resizable window.
    /// Dimensions are those of Windows 11 at 96 DPI, scaled to the display DPI (Dpi.Px).
    ///
    /// The bar is in the window's non-client area, like a native one: a capture of the client area (OBS's
    /// window capture) leaves it out. The window passes its messages to HandleMessage, which reserves the
    /// strip (WM_NCCALCSIZE), paints it (WM_NCPAINT) and handles the mouse over it (WM_NCHITTEST and the
    /// non-client mouse messages).
    /// </summary>
    class CustomTitleBar : IDisposable
    {
        /// <summary>Height in pixels.</summary>
        public static readonly int BarHeight = Dpi.Px(32);

        private static readonly int ButtonWidth = Dpi.Px(46);
        private static readonly int IconSize = Dpi.Px(16);
        private static readonly int GlyphHalf = Dpi.Px(5);   // half the size of the minimize/maximize/close glyphs
        private static readonly float GlyphPen = Math.Max(1, Dpi.Px(1));
        private const int ButtonCount = 4;
        private const float GearSoftening = 0.3f;   // share of the background mixed into the gear's color

        // Left to right
        private const int GearButton = 0;
        private const int MinimizeButton = 1;
        private const int MaximizeButton = 2;
        private const int CloseButton = 3;

        private readonly Form form;
        private IntPtr titleFont;   // GDI font (HFONT): see DrawTitle
        private Bitmap iconBitmap;

        private Color BackColor { get; set; } = SystemColors.Control;
        private Color ForeColor { get; set; } = SystemColors.ControlText;
        private bool dark = true;
        private bool windowActive = true;
        private int hover = -1;
        private int pressed = -1;

        /// <summary>Click on the gear.</summary>
        public event EventHandler SettingsClicked;

        /// <summary>Create before the window's handle: Windows computes the client area when creating it.</summary>
        public CustomTitleBar(Form form)
        {
            this.form = form;

            titleFont = CreateTitleFont();

            form.TextChanged += (s, e) => Redraw();
            form.Activated += (s, e) => { windowActive = true; Redraw(); };
            form.Deactivate += (s, e) => { windowActive = false; Redraw(); };
            form.Disposed += (s, e) => Dispose();
        }

        /// <summary>Bottom-left corner of the gear, on screen (where to open a menu).</summary>
        public Point SettingsButtonBottomLeft
        {
            get
            {
                Rectangle r = ButtonRect(GearButton);
                Rectangle window = WindowRect();
                return new Point(window.Left + r.Left, window.Top + r.Bottom);
            }
        }

        public void ApplyTheme(Color background)
        {
            dark = background.GetBrightness() < 0.5f;
            BackColor = background;
            ForeColor = dark ? Color.White : Color.Black;
            Redraw();
        }

        // The window is borderless: the bar spans its whole width, from its top-left corner
        private int Width => form.Width;
        private int Height => BarHeight;

        private Rectangle ButtonRect(int index)
        {
            return new Rectangle(Width - ButtonWidth * (ButtonCount - index), 0, ButtonWidth, Height);
        }

        private int HitButton(Point p)
        {
            for (int i = 0; i < ButtonCount; i++)
            {
                if (ButtonRect(i).Contains(p)) return i;
            }
            return -1;
        }

        // Shifts each component, clamped to 0..255
        private static Color Shade(Color c, int delta)
        {
            return Color.FromArgb(
                Math.Max(0, Math.Min(255, c.R + delta)),
                Math.Max(0, Math.Min(255, c.G + delta)),
                Math.Max(0, Math.Min(255, c.B + delta)));
        }

        // Mix of two colors: amount 0 gives a, 1 gives b
        private static Color Blend(Color a, Color b, float amount = 0.5f)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * amount),
                (int)(a.G + (b.G - a.G) * amount),
                (int)(a.B + (b.B - a.B) * amount));
        }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateFont(int height, int width, int escapement, int orientation, int weight,
            uint italic, uint underline, uint strikeOut, uint charSet, uint outPrecision, uint clipPrecision,
            uint quality, uint pitchAndFamily, string faceName);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr obj);

        [DllImport("gdi32.dll")]
        private static extern int SetBkMode(IntPtr hdc, int mode);

        [DllImport("gdi32.dll")]
        private static extern int SetTextColor(IntPtr hdc, int color);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int DrawText(IntPtr hdc, string text, int length, ref RECT rect, uint format);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT track);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct TRACKMOUSEEVENT
        {
            public int cbSize;
            public uint dwFlags;
            public IntPtr hwndTrack;
            public uint dwHoverTime;
        }

        private const uint TME_LEAVE = 0x2, TME_NONCLIENT = 0x10;

        private const int FW_NORMAL = 400;
        private const uint DEFAULT_CHARSET = 1;
        private const uint ANTIALIASED_QUALITY = 4;   // grayscale antialiasing, whatever the ClearType setting
        private const int TRANSPARENT = 1;
        private const uint DT_LEFT = 0x0, DT_VCENTER = 0x4, DT_SINGLELINE = 0x20, DT_NOPREFIX = 0x800, DT_END_ELLIPSIS = 0x8000;

        // Windows 11 draws captions with Segoe UI Variable; falls back to the system caption font elsewhere.
        // The size is that of the caption at 96 DPI in whole pixels (9 pt: 12 px), then scaled: the width the
        // title had when Windows stretched the window.
        private static IntPtr CreateTitleFont()
        {
            string face = "Segoe UI Variable Text";
            using (var probe = new Font(face, 9))
            {
                if (probe.Name != face)   // GDI would silently substitute another font
                    face = SystemFonts.CaptionFont.Name;
            }

            int pixels = Dpi.Px((int)Math.Round(SystemFonts.CaptionFont.SizeInPoints * 96 / 72));
            return CreateFont(-pixels, 0, 0, 0, FW_NORMAL, 0, 0, 0, DEFAULT_CHARSET, 0, 0, ANTIALIASED_QUALITY, 0, face);
        }

        private const uint DT_CALCRECT = 0x400;

        /// <summary>Shown instead of the window's text when that one does not fit (narrow layouts).</summary>
        public string ShortTitle { get; set; }

        private static int TextWidth(IntPtr hdc, string text)
        {
            var rect = new RECT();
            DrawText(hdc, text, text.Length, ref rect, DT_LEFT | DT_SINGLELINE | DT_NOPREFIX | DT_CALCRECT);
            return rect.Right - rect.Left;
        }

        // Drawn with GDI rather than GDI+ (Graphics.DrawString): GDI fits the stems of the letters to whole
        // pixels, as for the native caption, where GDI+ spreads them over two half-lit pixels and the text
        // looks blurry.
        private void DrawTitle(Graphics g, Rectangle area, Color color)
        {
            IntPtr hdc = g.GetHdc();
            try
            {
                IntPtr previous = SelectObject(hdc, titleFont);
                SetBkMode(hdc, TRANSPARENT);
                SetTextColor(hdc, CustomFrame.ToColorRef(color));

                // Narrow layouts: the short title rather than a cut one
                string title = form.Text;
                if (!string.IsNullOrEmpty(ShortTitle) && TextWidth(hdc, title) > area.Width)
                    title = ShortTitle;

                var rect = new RECT { Left = area.Left, Top = area.Top, Right = area.Right, Bottom = area.Bottom };
                DrawText(hdc, title, title.Length, ref rect,
                    DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX | DT_END_ELLIPSIS);

                SelectObject(hdc, previous);
            }
            finally
            {
                g.ReleaseHdc(hdc);
            }
        }

        // Paints the bar into the window's non-client area, through a bitmap so it does not flicker
        private void Redraw()
        {
            if (!form.IsHandleCreated || Width <= 0) return;

            // No alpha channel: GDI (the title) leaves the alpha of what it draws at 0
            using (var buffer = new Bitmap(Width, Height, PixelFormat.Format32bppRgb))
            {
                using (var g = Graphics.FromImage(buffer))
                    Paint(g);

                IntPtr hdc = GetWindowDC(form.Handle);
                if (hdc == IntPtr.Zero) return;
                try
                {
                    using (var g = Graphics.FromHdc(hdc))
                        g.DrawImageUnscaled(buffer, 0, 0);
                }
                finally
                {
                    ReleaseDC(form.Handle, hdc);
                }
            }
        }

        private void Paint(Graphics g)
        {
            g.Clear(BackColor);

            Color text = windowActive ? ForeColor : Blend(ForeColor, BackColor);

            int x = Dpi.Px(12);

            Bitmap icon = GetIconBitmap();
            if (icon != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(icon, new Rectangle(x, (Height - IconSize) / 2, IconSize, IconSize));
                x += IconSize + Dpi.Px(10);
            }

            DrawTitle(g, new Rectangle(x, 0, Math.Max(0, Width - x - ButtonWidth * ButtonCount - Dpi.Px(8)), Height), text);

            // Native caption buttons use pure white (or black) glyphs
            Color glyph = dark ? Color.White : Color.Black;
            if (!windowActive) glyph = Blend(glyph, BackColor);

            for (int i = 0; i < ButtonCount; i++)
                DrawButton(g, i, glyph);
        }

        private void DrawButton(Graphics g, int index, Color glyphColor)
        {
            Rectangle r = ButtonRect(index);
            bool isClose = index == CloseButton;

            if (index == MaximizeButton)
                glyphColor = Blend(glyphColor, BackColor, 0.6f);   // disabled

            bool isPressed = pressed == index && hover == index;
            bool isHover = hover == index && pressed < 0;

            if (isPressed || isHover)
            {
                Color fill;
                if (isClose)
                {
                    fill = isPressed ? Color.FromArgb(160, 36, 25) : Color.FromArgb(196, 43, 28);
                    glyphColor = Color.White;
                }
                else
                {
                    int delta = isPressed ? 16 : 28;
                    fill = Shade(BackColor, dark ? delta : -delta);
                }

                using (var brush = new SolidBrush(fill))
                    g.FillRectangle(brush, r);
            }

            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;

            switch (index)
            {
                case GearButton:
                    // A filled shape: toned down to weigh as much as the line glyphs
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var path = CreateGearPath(cx, cy))
                    using (var brush = new SolidBrush(Blend(glyphColor, BackColor, GearSoftening)))
                        g.FillPath(brush, path);
                    break;

                case MinimizeButton:
                    using (var pen = new Pen(glyphColor, GlyphPen))
                    {
                        g.SmoothingMode = SmoothingMode.None;
                        g.DrawLine(pen, (int)cx - GlyphHalf, (int)cy, (int)cx + GlyphHalf, (int)cy);
                    }
                    break;

                case MaximizeButton:
                    using (var pen = new Pen(glyphColor, GlyphPen))
                    {
                        g.SmoothingMode = SmoothingMode.None;
                        g.DrawRectangle(pen, (int)cx - GlyphHalf, (int)cy - GlyphHalf, 2 * GlyphHalf, 2 * GlyphHalf);
                    }
                    break;

                case CloseButton:
                    using (var pen = new Pen(glyphColor, GlyphPen))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.DrawLine(pen, cx - GlyphHalf, cy - GlyphHalf, cx + GlyphHalf, cy + GlyphHalf);
                        g.DrawLine(pen, cx - GlyphHalf, cy + GlyphHalf, cx + GlyphHalf, cy - GlyphHalf);
                    }
                    break;
            }
        }

        // Gear: 8 teeth around a disc, with a hole in the middle (filled in "alternate" mode).
        private static GraphicsPath CreateGearPath(float cx, float cy)
        {
            const int teeth = 8;
            float outer = 7.5f * (float)Dpi.Scale;   // radius at the tip of the teeth
            float root = 5.7f * (float)Dpi.Scale;    // radius at the root of the teeth
            float hole = 2.4f * (float)Dpi.Scale;    // radius of the center hole

            var points = new List<PointF>();
            for (int i = 0; i < teeth; i++)
            {
                double center = i * 2 * Math.PI / teeth;
                double[] angles = { center - 0.34, center - 0.17, center + 0.17, center + 0.34 };
                float[] radii = { root, outer, outer, root };

                for (int k = 0; k < 4; k++)
                {
                    points.Add(new PointF(
                        cx + radii[k] * (float)Math.Cos(angles[k]),
                        cy + radii[k] * (float)Math.Sin(angles[k])));
                }
            }

            var path = new GraphicsPath(FillMode.Alternate);
            path.AddPolygon(points.ToArray());
            path.AddEllipse(cx - hole, cy - hole, hole * 2, hole * 2);
            return path;
        }

        private void SetHover(int index)
        {
            if (index == GearButton || index == MaximizeButton)
                index = -1;
            if (hover == index) return;
            hover = index;
            Redraw();
        }

        private const int WM_WINDOWPOSCHANGED = 0x0047;
        private const int WM_NCCALCSIZE = 0x0083;
        private const int WM_NCHITTEST = 0x0084;
        private const int WM_NCPAINT = 0x0085;
        private const int WM_NCACTIVATE = 0x0086;
        private const int WM_NCMOUSEMOVE = 0x00A0;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int WM_NCLBUTTONDBLCLK = 0x00A3;
        private const int WM_NCRBUTTONDOWN = 0x00A4;
        private const int WM_NCRBUTTONUP = 0x00A5;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_CAPTURECHANGED = 0x0215;
        private const int WM_NCMOUSELEAVE = 0x02A2;
        private const int WM_POPUPSYSTEMMENU = 0x0313;   // undocumented, stable since Windows XP

        private const int HTCLIENT = 1;
        private const int HTCAPTION = 2;
        private const int HTMINBUTTON = 8;
        private const int HTBORDER = 18;   // the disabled Maximize button: an area that does nothing
        private const int HTCLOSE = 20;
        private const int HTOBJECT = 19;   // the gear: unused by DefWindowProc, so no tooltip

        public delegate void WndProcHandler(ref Message m);

        /// <summary>
        /// Call first in the window's WndProc, with its base WndProc. Returns true if the message was handled.
        /// </summary>
        public bool HandleMessage(ref Message m, WndProcHandler baseWndProc)
        {
            switch (m.Msg)
            {
                case WM_NCCALCSIZE:
                    // lParam: the proposed window rectangle (first field of NCCALCSIZE_PARAMS when wParam is
                    // TRUE). Borderless window: the client area is that rectangle without the bar.
                    var rect = Marshal.PtrToStructure<RECT>(m.LParam);
                    rect.Top += BarHeight;
                    Marshal.StructureToPtr(rect, m.LParam, false);
                    m.Result = IntPtr.Zero;
                    return true;

                case WM_NCHITTEST:
                    m.Result = (IntPtr)HitTest(ScreenToWindow(m.LParam));
                    return true;

                case WM_WINDOWPOSCHANGED:
                    // Restored from minimized: the bar still shows what Windows painted on the minimized window
                    // (its small caption: icon and buttons), WM_NCPAINT came before the window had its size back
                    baseWndProc(ref m);
                    if (form.WindowState != FormWindowState.Minimized)
                        Redraw();
                    return true;

                case WM_NCPAINT:
                    Redraw();
                    m.Result = IntPtr.Zero;
                    return true;

                case WM_NCACTIVATE:
                    // Default handling, but lParam -1 keeps Windows from painting its own frame over the bar
                    m.LParam = (IntPtr)(-1);
                    baseWndProc(ref m);
                    Redraw();
                    return true;

                case WM_NCMOUSEMOVE:
                    if (ButtonOf(m.WParam) < 0)
                    {
                        SetHover(-1);
                        return false;
                    }
                    TrackNonClientLeave();
                    SetHover(ButtonOf(m.WParam));
                    return true;

                case WM_NCMOUSELEAVE:
                    SetHover(-1);
                    return false;

                case WM_NCLBUTTONDOWN:
                case WM_NCLBUTTONDBLCLK:
                    int button = ButtonOf(m.WParam);
                    if (button < 0) return false;   // the drag area: Windows moves the window

                    // Like a native button: the mouse is captured until released, and the click counts
                    // only if released over the button where it was pressed
                    if (button != MaximizeButton)
                    {
                        pressed = button;
                        hover = button;
                        form.Capture = true;
                        Redraw();
                    }
                    m.Result = IntPtr.Zero;
                    return true;

                case WM_NCRBUTTONDOWN:
                    return ButtonOf(m.WParam) >= 0;   // nothing over the buttons

                case WM_NCRBUTTONUP:
                    if (m.WParam.ToInt32() == HTCAPTION)
                    {
                        // Windows only opens the system menu itself over a native caption: ask for it, with
                        // the message the taskbar sends (Shift + right click), at the cursor
                        PostMessage(form.Handle, WM_POPUPSYSTEMMENU, IntPtr.Zero, m.LParam);
                        m.Result = IntPtr.Zero;
                        return true;
                    }
                    return ButtonOf(m.WParam) >= 0;

                case WM_MOUSEMOVE:
                    if (pressed < 0) return false;
                    hover = HitButton(ClientToWindow(m.LParam));
                    Redraw();
                    return true;

                case WM_LBUTTONUP:
                    if (pressed < 0) return false;
                    int was = pressed;
                    pressed = -1;
                    hover = -1;
                    form.Capture = false;
                    Redraw();
                    if (was == HitButton(ClientToWindow(m.LParam)))
                        Execute(was);
                    return true;

                case WM_CAPTURECHANGED:
                    // Capture taken away (another window, Alt+Tab...): the press is cancelled
                    if (pressed >= 0)
                    {
                        pressed = -1;
                        hover = -1;
                        Redraw();
                    }
                    return false;
            }
            return false;
        }

        private int HitTest(Point p)
        {
            if (p.Y < 0 || p.Y >= BarHeight) return HTCLIENT;

            switch (HitButton(p))
            {
                case GearButton: return HTOBJECT;
                case MinimizeButton: return HTMINBUTTON;
                case MaximizeButton: return HTBORDER;
                case CloseButton: return HTCLOSE;
                default: return HTCAPTION;
            }
        }

        // The button of a hit-test code (wParam of the non-client mouse messages), -1 for none
        private static int ButtonOf(IntPtr hitTest)
        {
            switch (hitTest.ToInt32())
            {
                case HTOBJECT: return GearButton;
                case HTMINBUTTON: return MinimizeButton;
                case HTBORDER: return MaximizeButton;
                case HTCLOSE: return CloseButton;
                default: return -1;
            }
        }

        private Rectangle WindowRect()
        {
            GetWindowRect(form.Handle, out RECT r);
            return new Rectangle(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
        }

        // lParam of a non-client message (screen coordinates) to window coordinates
        private Point ScreenToWindow(IntPtr lParam)
        {
            Rectangle window = WindowRect();
            return new Point(LowWord(lParam) - window.Left, HighWord(lParam) - window.Top);
        }

        // lParam of a client message to window coordinates: the client area starts below the bar
        private static Point ClientToWindow(IntPtr lParam)
        {
            return new Point(LowWord(lParam), HighWord(lParam) + BarHeight);
        }

        private static int LowWord(IntPtr lParam) => (short)(lParam.ToInt64() & 0xFFFF);
        private static int HighWord(IntPtr lParam) => (short)((lParam.ToInt64() >> 16) & 0xFFFF);

        // Asks for WM_NCMOUSELEAVE, sent once when the mouse leaves the non-client area
        private void TrackNonClientLeave()
        {
            var track = new TRACKMOUSEEVENT
            {
                cbSize = Marshal.SizeOf(typeof(TRACKMOUSEEVENT)),
                dwFlags = TME_LEAVE | TME_NONCLIENT,
                hwndTrack = form.Handle,
            };
            TrackMouseEvent(ref track);
        }

        private void Execute(int button)
        {
            switch (button)
            {
                case GearButton:
                    SettingsClicked?.Invoke(this, EventArgs.Empty);
                    break;
                case MinimizeButton:
                    form.WindowState = FormWindowState.Minimized;
                    break;
                case CloseButton:
                    form.Close();
                    break;
            }
        }

        // Bitmap of the window icon at 16 px (scaled to the DPI), prepared once: scaled down from its largest
        // size, then given more contrast and sharpness, because the gray stone turns into a dull blur at that size.
        private Bitmap GetIconBitmap()
        {
            if (iconBitmap == null && form.Icon != null)
            {
                using (var icon = new Icon(form.Icon, 256, 256))   // closest size available: the largest
                using (var source = icon.ToBitmap())
                using (var small = ResizeBitmap(source, IconSize))
                    iconBitmap = Sharpen(AdjustContrast(small, 1.3f, 0.05f), 0.5f);
            }
            return iconBitmap;
        }

        private static Bitmap ResizeBitmap(Bitmap source, int size)
        {
            var result = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(result))
            using (var attributes = new ImageAttributes())
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                attributes.SetWrapMode(WrapMode.TileFlipXY);   // no dark fringe from sampling outside the image
                g.DrawImage(source, new Rectangle(0, 0, size, size),
                    0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
            }
            return result;
        }

        // Scales colors around mid-gray (contrast), then shifts them (brightness). Alpha is kept.
        private static Bitmap AdjustContrast(Bitmap source, float contrast, float brightness)
        {
            float t = 0.5f * (1 - contrast) + brightness;
            var matrix = new ColorMatrix(new[]
            {
                new[] { contrast, 0, 0, 0, 0 },
                new[] { 0, contrast, 0, 0, 0 },
                new[] { 0, 0, contrast, 0, 0 },
                new[] { 0, 0, 0, 1f, 0 },
                new[] { t, t, t, 0, 1f },
            });

            var result = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(result))
            using (var attributes = new ImageAttributes())
            {
                attributes.SetColorMatrix(matrix);
                g.DrawImage(source, new Rectangle(0, 0, source.Width, source.Height),
                    0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
            }
            return result;
        }

        // Pushes each pixel away from the average of its opaque neighbors. Takes ownership of source.
        // GetPixel is slow, but this runs once on an icon-sized bitmap.
        private static Bitmap Sharpen(Bitmap source, float amount)
        {
            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };

            var result = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
            for (int y = 0; y < source.Height; y++)
            {
                for (int x = 0; x < source.Width; x++)
                {
                    Color c = source.GetPixel(x, y);
                    int r = 0, gr = 0, b = 0, n = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = x + dx[k], ny = y + dy[k];
                        if (nx < 0 || ny < 0 || nx >= source.Width || ny >= source.Height) continue;
                        Color q = source.GetPixel(nx, ny);
                        if (q.A == 0) continue;
                        r += q.R; gr += q.G; b += q.B; n++;
                    }

                    if (n == 0 || c.A == 0)
                    {
                        result.SetPixel(x, y, c);
                        continue;
                    }

                    result.SetPixel(x, y, Color.FromArgb(c.A,
                        Push(c.R, r / (float)n, amount),
                        Push(c.G, gr / (float)n, amount),
                        Push(c.B, b / (float)n, amount)));
                }
            }

            source.Dispose();
            return result;
        }

        private static int Push(int value, float average, float amount)
        {
            return Math.Max(0, Math.Min(255, (int)(value + (value - average) * amount)));
        }

        public void Dispose()
        {
            iconBitmap?.Dispose();
            iconBitmap = null;
            if (titleFont != IntPtr.Zero)
            {
                DeleteObject(titleFont);
                titleFont = IntPtr.Zero;
            }
        }
    }
}