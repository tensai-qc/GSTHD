using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>
    /// Single-line text box that keeps the layout's height (AutoSize off) with its text centered vertically:
    /// a single-line edit draws its text at the top, so the client area is reduced to one line (WM_NCCALCSIZE)
    /// and the bands around it, now non-client, are painted here (PaintNonClient).
    /// </summary>
    class CenteredTextBox : TextBox
    {
        private const int WM_NCPAINT = 0x85;
        private const int WM_NCCALCSIZE = 0x83;
        private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20;

        [DllImport("user32.dll")] private static extern IntPtr GetWindowDC(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        public CenteredTextBox()
        {
            AutoSize = false;
        }

        /// <summary>Whether this class paints the non-client area (and so may center the text).</summary>
        protected virtual bool PaintsNonClient => true;

        /// <summary>
        /// Paints the non-client area: bounds is the whole window, client the text line (excluded from the clip).
        /// By default the box's background (there is no border).
        /// </summary>
        protected virtual void PaintNonClient(Graphics g, Rectangle bounds, Rectangle client)
        {
            using (var brush = new SolidBrush(BackColor)) g.FillRectangle(brush, bounds);
        }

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

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            // The centered line depends on the font's height: recompute the client area
            if (IsHandleCreated)
                SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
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
    }
}
