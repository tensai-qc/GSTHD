using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GSTHD
{
    public class TransparentLabel : Label
    {
        public int BackdropOpacity { get; set; }

        public TransparentLabel()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            GoMode.PaintGlowBehind(this, e);
            PaintImagesBehind(e);
            PaintBackdrop(e);
        }

        private void PaintBackdrop(PaintEventArgs e)
        {
            if (BackdropOpacity <= 0 || Parent == null || string.IsNullOrEmpty(Text)) return;

            Color color = Color.FromArgb(System.Math.Min(255, BackdropOpacity), Parent.BackColor);
            Rectangle r = TextBounds(e.Graphics);
            int d = System.Math.Min(Dpi.Px(6), System.Math.Min(r.Width, r.Height));   // corner diameter

            using (var path = new GraphicsPath())
            using (var brush = new SolidBrush(color))
            {
                path.AddArc(r.Left, r.Top, d, d, 180, 90);
                path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure();

                var smoothing = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillPath(brush, path);
                e.Graphics.SmoothingMode = smoothing;
            }
        }

        // The area the text itself covers, plus a small margin: the label's own rectangle also holds the
        // line spacing and the inner padding, which would make the plate much larger than the text.
        private Rectangle TextBounds(Graphics g)
        {
            int margin = Dpi.Px(2);

            // The label draws its text left-aligned, after the padding GDI adds on both sides of a text
            // (the difference between the padded and unpadded widths, split in two)
            int width = TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width;
            int padded = TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.Default).Width;
            int left = Padding.Left + (padded - width) / 2 - margin;

            // Vertically: from the top of the capitals to the baseline (to the bottom of descenders if any)
            FontFamily family = Font.FontFamily;
            float em = Font.SizeInPoints * g.DpiY / 72f;
            float unit = em / family.GetEmHeight(Font.Style);
            float baseline = family.GetCellAscent(Font.Style) * unit;
            float capHeight = 0.7f * em;
            float descent = Text.IndexOfAny("gjpqy,;".ToCharArray()) >= 0 ? family.GetCellDescent(Font.Style) * unit : 0;

            int top = (int)System.Math.Floor(baseline - capHeight) - margin;
            int bottom = (int)System.Math.Ceiling(baseline + descent) + margin;

            return Rectangle.Intersect(new Rectangle(left, top, width + 2 * margin, bottom - top), ClientRectangle);
        }

        // A transparent background in WinForms only shows the parent, not the sibling controls underneath:
        // a label over a medallion would cut a notch in its image. Draw the images of the picture boxes
        // behind the label (lowest first), the way they draw themselves.
        private void PaintImagesBehind(PaintEventArgs e)
        {
            if (Parent == null) return;

            var siblings = Parent.Controls;
            int self = siblings.GetChildIndex(this);

            // Higher index = further back in the z-order
            for (int i = siblings.Count - 1; i > self; i--)
            {
                if (!(siblings[i] is PictureBox box) || !box.Visible || box.Image == null) continue;
                if (box.SizeMode != PictureBoxSizeMode.StretchImage) continue;
                if (!box.Bounds.IntersectsWith(Bounds)) continue;

                e.Graphics.DrawImage(box.Image, new Rectangle(box.Left - Left, box.Top - Top, box.Width, box.Height));
            }
        }
    }
}