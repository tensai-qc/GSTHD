using System;
using System.Drawing;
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
            // Small enough for the title bar's buttons, but not below the scale already chosen
            minScale = MinDragScale;
            while (minScale < Layout.MaxScale && windowSizeAt(minScale / 100.0).Width < CustomTitleBar.ButtonsWidth + Dpi.Px(48))
                minScale++;
            minScale = Math.Min(minScale, scale);
            attached = true;
            UpdateFrame();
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

            // Corners: also a little along the edges, easier to grab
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
            form.Capture = true;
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
            if (!apply)
                form.Bounds = dragStart;
            else if (Enabled && chosen.HasValue && chosen.Value != scale)
                setScale(chosen.Value);
        }

        // The start rectangle with the dragged edges moved
        private RECT Proposed(int dx, int dy)
        {
            var rect = new RECT { Left = dragStart.Left, Top = dragStart.Top, Right = dragStart.Right, Bottom = dragStart.Bottom };
            if (dragEdge == WMSZ_LEFT || dragEdge == WMSZ_TOPLEFT || dragEdge == WMSZ_BOTTOMLEFT) rect.Left += dx;
            if (dragEdge == WMSZ_RIGHT || dragEdge == WMSZ_TOPRIGHT || dragEdge == WMSZ_BOTTOMRIGHT) rect.Right += dx;
            if (dragEdge == WMSZ_TOP || dragEdge == WMSZ_TOPLEFT || dragEdge == WMSZ_TOPRIGHT) rect.Top += dy;
            if (dragEdge == WMSZ_BOTTOM || dragEdge == WMSZ_BOTTOMLEFT || dragEdge == WMSZ_BOTTOMRIGHT) rect.Bottom += dy;
            return rect;
        }

        private Rectangle Fit(RECT rect)
        {
            Fit(ref rect, dragEdge);
            return Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        }

        // The rectangle proposed, changed to the window's size at the closest scale, the edge opposite to the one
        // dragged staying in place
        private void Fit(ref RECT rect, int edge)
        {
            Size start = windowSizeAt(scale / 100.0);
            int width = rect.Right - rect.Left, height = rect.Bottom - rect.Top;
            bool horizontal = edge == WMSZ_LEFT || edge == WMSZ_RIGHT;
            bool vertical = edge == WMSZ_TOP || edge == WMSZ_BOTTOM;
            // Corners: the direction moved the most
            bool byWidth = horizontal || (!vertical &&
                Math.Abs(width / (double)start.Width - 1) >= Math.Abs(height / (double)start.Height - 1));

            int best = scale;
            int bestGap = int.MaxValue;
            for (int percent = minScale; percent <= Layout.MaxScale; percent++)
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

            Size fitted = windowSizeAt(best / 100.0);
            if (edge == WMSZ_LEFT || edge == WMSZ_TOPLEFT || edge == WMSZ_BOTTOMLEFT)
                rect.Left = rect.Right - fitted.Width;
            else
                rect.Right = rect.Left + fitted.Width;
            if (edge == WMSZ_TOP || edge == WMSZ_TOPLEFT || edge == WMSZ_TOPRIGHT)
                rect.Top = rect.Bottom - fitted.Height;
            else
                rect.Bottom = rect.Top + fitted.Height;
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
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private const int HTNOWHERE = 0;
        private const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;

        private const int WMSZ_LEFT = 1, WMSZ_RIGHT = 2, WMSZ_TOP = 3, WMSZ_TOPLEFT = 4, WMSZ_TOPRIGHT = 5;
        private const int WMSZ_BOTTOM = 6, WMSZ_BOTTOMLEFT = 7, WMSZ_BOTTOMRIGHT = 8;
    }
}
