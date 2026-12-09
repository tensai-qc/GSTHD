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
            this.Location = new Point(data.X, data.Y);
            this.Size = new Size(data.Width, data.Height);
        }

        private bool ThemedBorder =>
            BorderStyle == BorderStyle.Fixed3D && Application.RenderWithVisualStyles &&
            VisualStyleRenderer.IsElementDefined(VisualStyleElement.CreateElement("EDIT", EP_EDITBORDER_NOSCROLL, EPSN_NORMAL));

        // Otherwise left to Windows, text at the top
        private bool PaintsNonClient => BorderStyle == BorderStyle.None || ThemedBorder;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCPAINT && PaintsNonClient)
            {
                PaintNonClientArea();
                m.Result = IntPtr.Zero;
                return;
            }

            base.WndProc(ref m);

            // lParam starts with the client rectangle whatever wParam: a RECT (0, at creation) or NCCALCSIZE_PARAMS.rgrc[0]
            if (m.Msg == WM_NCCALCSIZE && PaintsNonClient)
            {
                var rect = (RECT)Marshal.PtrToStructure(m.LParam, typeof(RECT));
                int extra = rect.Bottom - rect.Top - FontHeight;
                if (extra > 0)
                {
                    rect.Top += extra / 2;
                    rect.Bottom = rect.Top + FontHeight;
                    Marshal.StructureToPtr(rect, m.LParam, false);
                }
            }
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
