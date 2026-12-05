using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;

namespace GSTHD
{
    class SometimesHint : TextBox, IFocusEntry
    {
        readonly SortedSet<string> ListSometimesHints;

        public SometimesHint(SortedSet<string> listSometimesHints, AutoFillTextBox textInput)
        {
            this.BackColor = textInput.BackColor;
            this.Font = Dpi.CreateFont(textInput.FontName, textInput.FontSize, textInput.FontStyle, textInput.HighDpiFontBoost);
            this.ForeColor = textInput.FontColor;
            this.Name = textInput.Name;
            this.ListSometimesHints = listSometimesHints;
            this.borderColor = textInput.BorderColor;
            this.textPadding = System.Math.Max(0, textInput.TextPadding);

            this.AutoCompleteCustomSource = new AutoCompleteStringCollection();
            this.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            this.AutoCompleteSource = AutoCompleteSource.CustomSource;
            this.AutoCompleteCustomSource.AddRange(listSometimesHints.ToArray());

            this.KeyDown += TextBox_KeyDown;
            this.KeyUp += TextBox_KeyUp;
        }

        public void FocusEntry()
        {
            Focus();
        }

        private const int WM_NCPAINT = 0x85;
        private const int EM_SETMARGINS = 0xD3;
        private const int EC_LEFTMARGIN = 1, EC_RIGHTMARGIN = 2;
        private const int EP_EDITBORDER_NOSCROLL = 6;
        private const int EPSN_NORMAL = 1;

        private readonly Color borderColor;
        private readonly int textPadding;
        private Bitmap tintedBorder;

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr GetWindowDC(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        protected override void WndProc(ref Message m)
        {
            // The themed border shows a blue line at the bottom while focused (and changes on hover):
            // always draw it in its normal state instead
            if (m.Msg == WM_NCPAINT && BorderStyle == BorderStyle.Fixed3D && Application.RenderWithVisualStyles &&
                VisualStyleRenderer.IsElementDefined(VisualStyleElement.CreateElement("EDIT", EP_EDITBORDER_NOSCROLL, EPSN_NORMAL)))
            {
                PaintNormalBorder();
                m.Result = IntPtr.Zero;
                return;
            }

            base.WndProc(ref m);
        }

        // Text margins: reset by the edit control when the font changes
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyTextPadding();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (IsHandleCreated) ApplyTextPadding();
        }

        private void ApplyTextPadding()
        {
            SendMessage(Handle, EM_SETMARGINS, (IntPtr)(EC_LEFTMARGIN | EC_RIGHTMARGIN), (IntPtr)((textPadding << 16) | textPadding));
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

        /// <summary>
        /// The themed border recolored with BorderColor: its brightness, drawn over black, is used as coverage,
        /// so the shape (rounded corners, antialiasing, darker bottom row) stays native.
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

        private void PaintNormalBorder()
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
                }
            }
            finally
            {
                ReleaseDC(Handle, hdc);
            }
        }

        private bool HasActiveSuggestion =>
            Text.Length > 0 &&
            (SelectionLength > 0 ||
             ListSometimesHints.Any(h => h.StartsWith(Text, StringComparison.OrdinalIgnoreCase)));

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // Select all here: left to the native autocomplete, Ctrl+A clears a text that matches a hint exactly
            if (keyData == (Keys.Control | Keys.A))
            {
                SelectAll();
                return true;
            }

            if (keyData == Keys.Tab && HasActiveSuggestion)
            {
                ValidateEntry();
                TabNavigation.FocusNext(this);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ValidateEntry();
            }
        }

        private void ValidateEntry()
        {
            Control host = Parent;
            var array = host.Controls.Find(this.Name + "_GossipStone", false);

            foreach (string hint in ListSometimesHints.ToArray())
            {
                if (Text.Equals(hint, StringComparison.OrdinalIgnoreCase))
                {
                    Text = hint;
                    break;
                }
            }

            if (array.Length > 0)
            {
                ((GossipStone)array[0]).Mouse_ClickUp(this, new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0));
            }

            SelectionStart = Text.Length;
            SelectionLength = 0;
        }

        private void TextBox_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;

                TabNavigation.FocusNext(this);
            }
        }
    }
}