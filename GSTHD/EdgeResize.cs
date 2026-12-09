using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>
    /// Resizing by the window's edges, grabbed just outside the window (as native windows): the size follows the
    /// layout's at each scale (1 % steps, ratio kept), and the layout is loaded again at the new scale on release.
    /// </summary>
    class EdgeResize
    {
        /// <summary>Grab band around the window.</summary>
        public static readonly int Border = Dpi.Px(6);
        public const int MinDragScale = 50;

        private readonly Form form;
        private readonly Func<double, Size> windowSizeAt;
        private readonly Action<int> setScale;
        private readonly Func<bool> allowed;
        private int scale;
        private int minScale;
        private int? dragged;
        private ResizeFrame frame;

        /// <param name="windowSizeAt">The window's size at a scale (1 = 100 %).</param>
        /// <param name="allowed">The user's setting (Menu → Settings).</param>
        public EdgeResize(Form form, Func<double, Size> windowSizeAt, Action<int> setScale, Func<bool> allowed)
        {
            this.form = form;
            this.windowSizeAt = windowSizeAt;
            this.setScale = setScale;
            this.allowed = allowed;
            form.LocationChanged += (s, e) => UpdateFrame();
            form.SizeChanged += (s, e) => UpdateFrame();
            form.VisibleChanged += (s, e) => UpdateFrame();
        }

        private bool attached;

        public bool Enabled => attached && allowed();

        /// <summary>The band around the window, where it can be grabbed (tests).</summary>
        internal Form Frame => frame;

        /// <summary>A layout shown, at this scale (%).</summary>
        public void Attach(int scale)
        {
            this.scale = scale;
            // Not above the scale already chosen
            minScale = Math.Min(SmallestScale(), scale);
            attached = true;
            UpdateFrame();
        }

        /// <summary>The smallest scale (%) offered (edges, Scale…): MinDragScale, or more for the title bar's buttons.</summary>
        internal int SmallestScale()
        {
            int smallest = MinDragScale;
            while (smallest < Layout.MaxScale && windowSizeAt(smallest / 100.0).Width < CustomTitleBar.ButtonsWidth + Dpi.Px(48))
                smallest++;
            return smallest;
        }

        public void Detach()
        {
            attached = false;
            UpdateFrame();
        }

        /// <summary>After a change of the setting.</summary>
        public void UpdateFrame()
        {
            if (!Enabled || !form.Visible || form.WindowState != FormWindowState.Normal || form.IsDisposed)
            {
                frame?.Hide();
                return;
            }
            if (frame == null || frame.IsDisposed)
                frame = new ResizeFrame(this);

            Rectangle outer = form.Bounds;
            outer.Inflate(Border, Border);
            frame.Bounds = outer;
            var ring = new Region(new Rectangle(Point.Empty, outer.Size));
            ring.Exclude(new Rectangle(Border, Border, form.Width, form.Height));
            var old = frame.Region;
            frame.Region = ring;
            old?.Dispose();
            if (!frame.Visible) frame.Show(form);
        }

        /// <summary>
        /// Nearly transparent band around the window, still hit by the mouse (layered window, alpha above 0). Owned by
        /// the window: above it, hidden with it, not in the taskbar nor in a capture of the window.
        /// </summary>
        private class ResizeFrame : Form
        {
            private readonly EdgeResize owner;

            public ResizeFrame(EdgeResize owner)
            {
                this.owner = owner;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                BackColor = Color.Black;
                Opacity = 0.01;
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                    return cp;
                }
            }

            // Windows shows the resize cursors and resizes only windows with a sizing frame (WS_THICKFRAME, which
            // would also let Windows snap the window to any size): done here
            protected override void WndProc(ref Message m)
            {
                switch (m.Msg)
                {
                    case WM_NCHITTEST:
                        m.Result = (IntPtr)owner.HitTest(PointOf(m.LParam));
                        return;

                    case WM_SETCURSOR:
                        Cursor cursor = CursorFor((short)(m.LParam.ToInt64() & 0xFFFF));
                        if (cursor == null) break;
                        Cursor.Current = cursor;
                        m.Result = (IntPtr)1;
                        return;

                    case WM_MOUSEACTIVATE:
                        m.Result = (IntPtr)MA_NOACTIVATE;
                        return;

                    case WM_NCLBUTTONDOWN:
                        if (CursorFor(m.WParam.ToInt32()) == null) break;
                        owner.StartDrag(m.WParam.ToInt32(), PointOf(m.LParam));
                        m.Result = IntPtr.Zero;
                        return;
                }
                base.WndProc(ref m);
            }
        }

        /// <summary>The resize zone of the band under a point (screen), HTNOWHERE if none.</summary>
        private int HitTest(Point screen)
        {
            if (!Enabled) return HTNOWHERE;

            Rectangle window = form.Bounds;
            int x = screen.X - window.Left, y = screen.Y - window.Top;
            bool left = x < 0, right = x >= window.Width, top = y < 0, bottom = y >= window.Height;
            if (!left && !right && !top && !bottom) return HTNOWHERE;

            int corner = 3 * Border;
            bool nearLeft = x < corner, nearRight = x >= window.Width - corner;
            bool nearTop = y < corner, nearBottom = y >= window.Height - corner;

            if ((top && nearLeft) || (left && nearTop)) return HTTOPLEFT;
            if ((top && nearRight) || (right && nearTop)) return HTTOPRIGHT;
            if ((bottom && nearLeft) || (left && nearBottom)) return HTBOTTOMLEFT;
            if ((bottom && nearRight) || (right && nearBottom)) return HTBOTTOMRIGHT;
            if (left) return HTLEFT;
            if (right) return HTRIGHT;
            if (top) return HTTOP;
            return HTBOTTOM;
        }

        private int dragEdge;   // WMSZ_xxx, 0 when not dragging
        private Rectangle dragStart;
        private Point dragFrom;

        // The mouse captured by the window: its moves and release come to HandleMessage
        private void StartDrag(int hitTest, Point screen)
        {
            dragEdge = hitTest - HTLEFT + WMSZ_LEFT;
            dragStart = form.Bounds;
            dragFrom = screen;
            dragged = null;
            dragMaxScale = MaxScaleOnScreen();
            form.Capture = true;
            ShowPreview();
        }

        private DragPreview preview;

        /// <summary>The blurred capture shown during a drag, null otherwise (tests).</summary>
        internal Form Preview => preview;
        internal int? PreviewPercent => preview?.Percent;

        // Reloading the layout at each step would be too slow: a capture of it, blurred and stretched over the window
        // until the layout is loaded and painted again
        private void ShowPreview()
        {
            Size client = form.ClientSize;
            if (client.Width <= 0 || client.Height <= 0) return;

            // Without alpha: GDI leaves it at 0
            var image = new Bitmap(client.Width, client.Height, PixelFormat.Format32bppRgb);
            bool captured;
            using (var g = Graphics.FromImage(image))
            {
                IntPtr hdc = g.GetHdc();
                try
                {
                    captured = PrintWindow(form.Handle, hdc, PW_CLIENTONLY | PW_RENDERFULLCONTENT);
                }
                finally
                {
                    g.ReleaseHdc(hdc);
                }
            }
            if (!captured)
            {
                image.Dispose();
                return;
            }

            // A window of its own: the layout under it can be loaded and fully painted before it goes away
            preview = new DragPreview(image, form.BackColor) { Percent = scale };
            MovePreview();
            preview.Show(form);
            preview.Update();
        }

        private void MovePreview()
        {
            if (preview == null) return;
            preview.Bounds = form.RectangleToScreen(form.ClientRectangle);
            preview.Update();
        }

        // After everything pending is painted (the native text boxes included)
        private void HidePreviewWhenPainted()
        {
            if (preview == null) return;
            MovePreview();
            RedrawWindow(form.Handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_UPDATENOW | RDW_ALLCHILDREN);
            form.BeginInvoke((Action)HidePreview);
        }

        private void HidePreview()
        {
            preview?.Dispose();
            preview = null;
        }

        private class DragPreview : Form
        {
            private const int Reduction = 4, BlurRadius = 1;
            private readonly Bitmap image;

            // Blurred on a reduced copy, stretched when painted
            public DragPreview(Bitmap capture, Color background)
            {
                image = Resized(capture, capture.Width / Reduction, capture.Height / Reduction);
                capture.Dispose();
                Blur(image, BlurRadius);

                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                BackColor = background;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                    | ControlStyles.ResizeRedraw | ControlStyles.Opaque, true);
            }

            // Three box blurs: close to a Gaussian blur
            private static void Blur(Bitmap bitmap, int radius)
            {
                var rect = new Rectangle(Point.Empty, bitmap.Size);
                var data = bitmap.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
                try
                {
                    int width = bitmap.Width, height = bitmap.Height, stride = data.Stride;
                    var pixels = new byte[stride * height];
                    Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                    var buffer = new byte[pixels.Length];
                    for (int pass = 0; pass < 3; pass++)
                    {
                        BoxBlur(pixels, buffer, width, height, stride, radius, horizontal: true);
                        BoxBlur(buffer, pixels, width, height, stride, radius, horizontal: false);
                    }
                    Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
                }
                finally
                {
                    bitmap.UnlockBits(data);
                }
            }

            // Each pixel: the average of the 2 × radius + 1 around it on its row (or column), edges repeated
            private static void BoxBlur(byte[] from, byte[] to, int width, int height, int stride, int radius, bool horizontal)
            {
                int lines = horizontal ? height : width, length = horizontal ? width : height;
                int step = horizontal ? 4 : stride, window = 2 * radius + 1;
                for (int line = 0; line < lines; line++)
                {
                    int start = horizontal ? line * stride : line * 4;
                    for (int channel = 0; channel < 3; channel++)
                    {
                        int sum = 0;
                        for (int i = -radius; i <= radius; i++)
                            sum += from[start + Math.Max(0, Math.Min(length - 1, i)) * step + channel];
                        for (int i = 0; i < length; i++)
                        {
                            to[start + i * step + channel] = (byte)(sum / window);
                            int leaving = Math.Max(0, i - radius), entering = Math.Min(length - 1, i + radius + 1);
                            sum += from[start + entering * step + channel] - from[start + leaving * step + channel];
                        }
                    }
                }
            }

            private static Bitmap Resized(Bitmap source, int width, int height)
            {
                var resized = new Bitmap(Math.Max(1, width), Math.Max(1, height), PixelFormat.Format32bppRgb);
                using (var g = Graphics.FromImage(resized))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    using (var attributes = new ImageAttributes())
                    {
                        // No dark fringe from the pixels beyond the edges
                        attributes.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(source, new Rectangle(Point.Empty, resized.Size), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
                    }
                }
                return resized;
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                    return cp;
                }
            }

            protected override void WndProc(ref Message m)
            {
                // Clicks go to the tracker under it
                if (m.Msg == WM_NCHITTEST)
                {
                    m.Result = (IntPtr)HTTRANSPARENT;
                    return;
                }
                if (m.Msg == WM_MOUSEACTIVATE)
                {
                    m.Result = (IntPtr)MA_NOACTIVATE;
                    return;
                }
                base.WndProc(ref m);
            }

            private int percent;

            /// <summary>The scale shown in the middle.</summary>
            public int Percent
            {
                get => percent;
                set
                {
                    if (percent == value) return;
                    percent = value;
                    Invalidate();
                }
            }

            private readonly Font percentFont = new Font("Segoe UI Semibold", Dpi.Px(26), GraphicsUnit.Pixel);

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(image, ClientRectangle);

                string text = percent + " %";
                Size textSize = TextRenderer.MeasureText(g, text, percentFont, Size.Empty, TextFormatFlags.NoPadding);
                int padX = Dpi.Px(16), padY = Dpi.Px(8), radius = Dpi.Px(10);
                var box = new Rectangle((Width - textSize.Width) / 2 - padX, (Height - textSize.Height) / 2 - padY,
                    textSize.Width + 2 * padX, textSize.Height + 2 * padY);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = RoundedRectangle(box, radius))
                using (var backdrop = new SolidBrush(Color.FromArgb(180, Color.Black)))
                    g.FillPath(backdrop, path);
                TextRenderer.DrawText(g, text, percentFont, box, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            private static GraphicsPath RoundedRectangle(Rectangle r, int radius)
            {
                int d = 2 * radius;
                var path = new GraphicsPath();
                path.AddArc(r.Left, r.Top, d, d, 180, 90);
                path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                return path;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    image.Dispose();
                    percentFont.Dispose();
                }
                base.Dispose(disposing);
            }
        }

        /// <summary>Call first in the window's WndProc. Returns true if the message was handled.</summary>
        public bool HandleMessage(ref Message m)
        {
            if (dragEdge == 0) return false;
            switch (m.Msg)
            {
                case WM_MOUSEMOVE:
                    Cursor.Current = CursorFor(dragEdge - WMSZ_LEFT + HTLEFT);
                    Point to = form.PointToScreen(PointOf(m.LParam));
                    form.Bounds = Fit(Proposed(to.X - dragFrom.X, to.Y - dragFrom.Y));
                    if (preview != null) preview.Percent = dragged ?? scale;
                    MovePreview();
                    return true;

                case WM_LBUTTONUP:
                    EndDrag(apply: true);
                    return true;

                case WM_CAPTURECHANGED:
                    // Capture lost (Alt+Tab...): the window back to its size
                    EndDrag(apply: false);
                    return false;
            }
            return false;
        }

        private void EndDrag(bool apply)
        {
            int? chosen = dragged;
            dragEdge = 0;
            dragged = null;
            form.Capture = false;
            if (!apply || !chosen.HasValue || chosen.Value == scale || !Enabled)
                form.Bounds = dragStart;
            else
                setScale(chosen.Value);
            HidePreviewWhenPainted();
        }

        private RECT Proposed(int dx, int dy)
        {
            var rect = new RECT { Left = dragStart.Left, Top = dragStart.Top, Right = dragStart.Right, Bottom = dragStart.Bottom };
            if (dragEdge == WMSZ_LEFT || dragEdge == WMSZ_TOPLEFT || dragEdge == WMSZ_BOTTOMLEFT) rect.Left += dx;
            if (dragEdge == WMSZ_RIGHT || dragEdge == WMSZ_TOPRIGHT || dragEdge == WMSZ_BOTTOMRIGHT) rect.Right += dx;
            if (dragEdge == WMSZ_TOP || dragEdge == WMSZ_TOPLEFT || dragEdge == WMSZ_TOPRIGHT) rect.Top += dy;
            if (dragEdge == WMSZ_BOTTOM || dragEdge == WMSZ_BOTTOMLEFT || dragEdge == WMSZ_BOTTOMRIGHT) rect.Bottom += dy;
            return rect;
        }

        // The rectangle proposed, changed to the window's size at the closest scale, the edge opposite to the one
        // dragged staying in place
        private Rectangle Fit(RECT rect)
        {
            Size start = windowSizeAt(scale / 100.0);
            int width = rect.Right - rect.Left, height = rect.Bottom - rect.Top;
            bool horizontal = dragEdge == WMSZ_LEFT || dragEdge == WMSZ_RIGHT;
            bool vertical = dragEdge == WMSZ_TOP || dragEdge == WMSZ_BOTTOM;
            // Corners: the direction moved the most
            bool byWidth = horizontal || (!vertical &&
                Math.Abs(width / (double)start.Width - 1) >= Math.Abs(height / (double)start.Height - 1));

            int best = scale;
            int bestGap = int.MaxValue;
            for (int percent = minScale; percent <= dragMaxScale; percent++)
            {
                Size size = windowSizeAt(percent / 100.0);
                int gap = byWidth ? Math.Abs(size.Width - width) : Math.Abs(size.Height - height);
                if (gap < bestGap)
                {
                    best = percent;
                    bestGap = gap;
                }
            }
            dragged = best;
            return RectAt(best);
        }

        private Rectangle RectAt(int percent)
        {
            Size size = windowSizeAt(percent / 100.0);
            int left = dragEdge == WMSZ_LEFT || dragEdge == WMSZ_TOPLEFT || dragEdge == WMSZ_BOTTOMLEFT
                ? dragStart.Right - size.Width : dragStart.Left;
            int top = dragEdge == WMSZ_TOP || dragEdge == WMSZ_TOPLEFT || dragEdge == WMSZ_TOPRIGHT
                ? dragStart.Bottom - size.Height : dragStart.Top;
            return new Rectangle(left, top, size.Width, size.Height);
        }

        /// <summary>The usable area of the screen of a rectangle (tests replace it).</summary>
        internal static Func<Rectangle, Rectangle> WorkAreaOf = r => Screen.FromRectangle(r).WorkingArea;

        private int dragMaxScale;

        // Windows limits a window's height to the screen's (layout cut, out of proportion). Only the size if the window
        // already went beyond the usable area.
        private int MaxScaleOnScreen()
        {
            Rectangle work = WorkAreaOf(dragStart);
            bool inside = work.Contains(dragStart);
            int max = scale;
            for (int percent = scale + 1; percent <= Layout.MaxScale; percent++)
            {
                Rectangle rect = RectAt(percent);
                bool fits = inside ? work.Contains(rect) : rect.Width <= work.Width && rect.Height <= work.Height;
                if (!fits) break;
                max = percent;
            }
            return max;
        }

        private static Cursor CursorFor(int hitTest)
        {
            switch (hitTest)
            {
                case HTLEFT: case HTRIGHT: return Cursors.SizeWE;
                case HTTOP: case HTBOTTOM: return Cursors.SizeNS;
                case HTTOPLEFT: case HTBOTTOMRIGHT: return Cursors.SizeNWSE;
                case HTTOPRIGHT: case HTBOTTOMLEFT: return Cursors.SizeNESW;
                default: return null;
            }
        }

        // Screen coordinates for WM_NCxxx, client for WM_MOUSEMOVE
        private static Point PointOf(IntPtr lParam) =>
            new Point((short)(lParam.ToInt64() & 0xFFFF), (short)((lParam.ToInt64() >> 16) & 0xFFFF));

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private const int WM_SETCURSOR = 0x0020;
        private const int WM_MOUSEACTIVATE = 0x0021;
        private const int WM_NCHITTEST = 0x0084;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_CAPTURECHANGED = 0x0215;
        private const int MA_NOACTIVATE = 3;
        private const uint PW_CLIENTONLY = 1, PW_RENDERFULLCONTENT = 2;

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hWnd, IntPtr rect, IntPtr region, int flags);

        private const int RDW_INVALIDATE = 0x0001, RDW_ALLCHILDREN = 0x0080, RDW_UPDATENOW = 0x0100;
        private const int HTTRANSPARENT = -1;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private const int HTNOWHERE = 0;
        private const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;

        private const int WMSZ_LEFT = 1, WMSZ_RIGHT = 2, WMSZ_TOP = 3, WMSZ_TOPLEFT = 4, WMSZ_TOPRIGHT = 5;
        private const int WMSZ_BOTTOM = 6, WMSZ_BOTTOMLEFT = 7, WMSZ_BOTTOMRIGHT = 8;
    }
}
