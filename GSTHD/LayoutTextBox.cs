using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;

namespace GSTHD
{
    /// <summary>
    /// The layout's single-line text boxes. They keep the layout's height (AutoSize off) with their text centered
    /// vertically: a single-line edit draws its text at the top, so the client area is reduced to one line
    /// (WM_NCCALCSIZE) and the bands around it, now non-client, are painted here, with the themed border always in
    /// its normal state. Optional BorderColor and TextPadding.
    /// </summary>
    class LayoutTextBox : TextBox, IKeepsState
    {
        private const int WM_NCPAINT = 0x85;
        private const int WM_NCCALCSIZE = 0x83;
        private const int EM_SETMARGINS = 0xD3;
        private const int EC_LEFTMARGIN = 1, EC_RIGHTMARGIN = 2;
        private const int EP_EDITBORDER_NOSCROLL = 6;
        private const int EPSN_NORMAL = 1;
        private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20;

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr GetWindowDC(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private readonly Color borderColor;
        // None: the edit control's own margins, which depend on the font
        private readonly int? textPadding;
        private readonly int borderRadius;
        private Bitmap tintedBorder;

        protected LayoutTextBox()
        {
            AutoSize = false;
        }

        public object SaveState() => Text;

        public void RestoreState(object state)
        {
            if (!(state is string text)) return;
            Text = text;
            // Otherwise the first focus not by the mouse (the window's, after the reload) selects all the text
            Select(text.Length, 0);
        }

        public LayoutTextBox(GenericTextBox data) : this()
        {
            this.BackColor = data.BackColor;
            this.Font = Dpi.CreateFont(data.FontName, data.FontSize, data.FontStyle);
            this.ForeColor = data.FontColor;
            this.Name = data.Name;
            this.borderColor = data.BorderColor;
            this.textPadding = System.Math.Max(0, data.TextPadding);
            this.borderRadius = System.Math.Max(0, data.BorderRadius);
            this.Location = new Point(data.X, data.Y);
            this.Size = new Size(data.Width, data.Height);
        }

        private bool ThemedBorder =>
            BorderStyle == BorderStyle.Fixed3D && Application.RenderWithVisualStyles &&
            VisualStyleRenderer.IsElementDefined(VisualStyleElement.CreateElement("EDIT", EP_EDITBORDER_NOSCROLL, EPSN_NORMAL));

        // Drawn here rather than the themed border
        private bool Rounded => borderRadius > 0;

        // Otherwise left to Windows, text at the top
        private bool PaintsNonClient => BorderStyle == BorderStyle.None || Rounded || ThemedBorder;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCPAINT && PaintsNonClient)
            {
                PaintNonClientArea();
                m.Result = IntPtr.Zero;
                return;
            }

            // lParam starts with the window rectangle, replaced by the client one: a RECT (wParam 0, at creation) or
            // NCCALCSIZE_PARAMS.rgrc[0]
            RECT window = default(RECT);
            if (m.Msg == WM_NCCALCSIZE && PaintsNonClient)
                window = (RECT)Marshal.PtrToStructure(m.LParam, typeof(RECT));

            base.WndProc(ref m);

            if (m.Msg == WM_NCCALCSIZE && PaintsNonClient)
            {
                var rect = (RECT)Marshal.PtrToStructure(m.LParam, typeof(RECT));
                int extra = rect.Bottom - rect.Top - FontHeight;
                if (extra > 0)
                {
                    rect.Top += extra / 2;
                    rect.Bottom = rect.Top + FontHeight;
                }
                if (Rounded)
                {
                    // The edit fills its client area square: keep its corners inside the rounded shape and its border
                    int inset = CornerInset(window.Right - window.Left, window.Bottom - window.Top, rect.Top - window.Top, rect.Left - window.Left);
                    rect.Left = System.Math.Max(rect.Left, window.Left + inset);
                    rect.Right = System.Math.Max(rect.Left, System.Math.Min(rect.Right, window.Right - inset));
                }
                Marshal.StructureToPtr(rect, m.LParam, false);
            }
        }

        // The client area is moved further in around the corners: not the border's width
        private int NativeEdge =>
            BorderStyle == BorderStyle.Fixed3D ? SystemInformation.Border3DSize.Width :
            BorderStyle == BorderStyle.FixedSingle ? SystemInformation.BorderSize.Width : 0;

        private int Radius(int width, int height) => System.Math.Min(borderRadius, System.Math.Min(width, height) / 2);

        /// <summary>How far from the side the inside of the border leaves a line starting <paramref name="top"/> pixels down.</summary>
        private int CornerInset(int width, int height, int top, int border)
        {
            // The border's inner edge: a curve of radius r around the same center as the outer one
            double r = Radius(width, height) - border;
            double dy = r - (top - border);
            if (r <= 0 || dy <= 0) return border;
            return (int)System.Math.Ceiling(border + r - System.Math.Sqrt(System.Math.Max(0, r * r - dy * dy)));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyTextPadding();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (!IsHandleCreated) return;
            // The centered line depends on the font's height: recompute the client area
            SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
            // reset by the edit control when the font changes
            ApplyTextPadding();
        }

        private void ApplyTextPadding()
        {
            if (textPadding is int padding)
                SendMessage(Handle, EM_SETMARGINS, (IntPtr)(EC_LEFTMARGIN | EC_RIGHTMARGIN), (IntPtr)((padding << 16) | padding));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tintedBorder?.Dispose();
                tintedBorder = null;
            }
            base.Dispose(disposing);
        }

        private void PaintNonClientArea()
        {
            GetWindowRect(Handle, out RECT window);
            Point clientOrigin = PointToScreen(Point.Empty);
            var bounds = new Rectangle(0, 0, window.Right - window.Left, window.Bottom - window.Top);
            var client = new Rectangle(clientOrigin.X - window.Left, clientOrigin.Y - window.Top, ClientSize.Width, ClientSize.Height);

            IntPtr hdc = GetWindowDC(Handle);
            if (hdc == IntPtr.Zero) return;
            try
            {
                using (Graphics g = Graphics.FromHdc(hdc))
                {
                    g.SetClip(client, CombineMode.Exclude);
                    PaintNonClient(g, bounds, client);
                }
            }
            finally
            {
                ReleaseDC(Handle, hdc);
            }
        }

        /// <summary>bounds: the whole window; client: the text line, excluded from the clip.</summary>
        private void PaintNonClient(Graphics g, Rectangle bounds, Rectangle client)
        {
            if (Rounded)
            {
                PaintRounded(g, bounds, System.Math.Max(1, NativeEdge));
                return;
            }

            if (!ThemedBorder)
            {
                using (var brush = new SolidBrush(BackColor)) g.FillRectangle(brush, bounds);
                return;
            }

            var renderer = new VisualStyleRenderer("EDIT", EP_EDITBORDER_NOSCROLL, EPSN_NORMAL);
            Color background = Parent?.BackColor ?? BackColor;
            if (!borderColor.IsEmpty)
            {
                g.DrawImageUnscaled(GetTintedBorder(renderer, bounds.Size, background), 0, 0);
            }
            else if (renderer.IsBackgroundPartiallyTransparent())
            {
                using (var brush = new SolidBrush(background)) g.FillRectangle(brush, bounds);
                renderer.DrawBackground(g, bounds);
            }
            else
            {
                renderer.DrawBackground(g, bounds);
            }

            // Inside the border, around the centered line: the box's background
            int border = System.Math.Max(0, client.X);
            var inside = Rectangle.Inflate(bounds, -border, -border);
            using (var brush = new SolidBrush(BackColor)) g.FillRectangle(brush, inside);
        }

        /// <summary>
        /// The corners show what the parent paints behind the box: its color, and its background image. The border is
        /// as thick as the native one.
        /// </summary>
        private void PaintRounded(Graphics g, Rectangle bounds, int thickness)
        {
            Control parent = Parent;
            using (var brush = new SolidBrush(parent?.BackColor ?? BackColor)) g.FillRectangle(brush, bounds);
            if (parent?.BackgroundImage != null && parent.BackgroundImageLayout == ImageLayout.None)
                g.DrawImageUnscaled(parent.BackgroundImage, -Left, -Top);

            float r = Radius(bounds.Width, bounds.Height);
            // The pen is centered on the path: through the middle of the border
            float half = thickness / 2f;
            var shape = RectangleF.Inflate(bounds, -half, -half);
            using (var path = RoundedRectangle(shape, System.Math.Max(half, r - half)))
            using (var brush = new SolidBrush(BackColor))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.FillPath(brush, path);
                Color border = borderColor.IsEmpty ? NativeBorderColor() : borderColor;
                if (!border.IsEmpty)
                    using (var pen = new Pen(border, thickness)) g.DrawPath(pen, path);
            }
        }

        private static Color? nativeBorderColor;

        /// <summary>The themed border's color, from the middle of its top edge.</summary>
        private static Color NativeBorderColor()
        {
            if (nativeBorderColor is Color known) return known;
            Color color = SystemColors.WindowFrame;
            if (Application.RenderWithVisualStyles &&
                VisualStyleRenderer.IsElementDefined(VisualStyleElement.CreateElement("EDIT", EP_EDITBORDER_NOSCROLL, EPSN_NORMAL)))
            {
                using (var bmp = new Bitmap(40, 20))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        // Opaque: drawn on transparent, the edge keeps some of its antialiasing
                        g.Clear(Color.Black);
                        new VisualStyleRenderer("EDIT", EP_EDITBORDER_NOSCROLL, EPSN_NORMAL).DrawBackground(g, new Rectangle(0, 0, 40, 20));
                    }
                    color = bmp.GetPixel(20, 0);
                }
            }
            nativeBorderColor = color;
            return color;
        }

        private static GraphicsPath RoundedRectangle(RectangleF r, float radius)
        {
            float d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>
        /// The themed border's brightness, drawn over black, is the coverage of BorderColor: the native shape stays
        /// (rounded corners, antialiasing).
        /// </summary>
        private Bitmap GetTintedBorder(VisualStyleRenderer renderer, Size size, Color background)
        {
            if (tintedBorder != null && tintedBorder.Size == size) return tintedBorder;

            tintedBorder?.Dispose();
            var bmp = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Black);
                renderer.DrawBackground(g, new Rectangle(Point.Empty, size));
            }

            for (int y = 0; y < size.Height; y++)
            {
                for (int x = 0; x < size.Width; x++)
                {
                    Color c = bmp.GetPixel(x, y);
                    float a = System.Math.Max(c.R, System.Math.Max(c.G, c.B)) / 255f;
                    bmp.SetPixel(x, y, Color.FromArgb(
                        (int)(background.R + (borderColor.R - background.R) * a),
                        (int)(background.G + (borderColor.G - background.G) * a),
                        (int)(background.B + (borderColor.B - background.B) * a)));
                }
            }

            tintedBorder = bmp;
            return bmp;
        }
    }
}
