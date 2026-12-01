using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GSTHD
{
    static class MenuTheme
    {
        public static void Apply(MenuStrip strip, Color background)
        {
            bool dark = background.GetBrightness() < 0.5f;
            Color foreground = dark ? Color.FromArgb(230, 230, 230) : Color.FromArgb(25, 25, 25);

            strip.BackColor = background;
            strip.ForeColor = foreground;
            strip.Renderer = new ThemedRenderer(new ThemedColorTable(background, dark), dark);

            foreach (ToolStripItem item in strip.Items)
                ApplyForeColor(item, foreground);
        }

        private static void ApplyForeColor(ToolStripItem item, Color foreground)
        {
            item.ForeColor = foreground;

            var dropDownItem = item as ToolStripDropDownItem;
            if (dropDownItem == null) return;

            dropDownItem.DropDown.ForeColor = foreground;
            foreach (ToolStripItem child in dropDownItem.DropDownItems)
                ApplyForeColor(child, foreground);
        }

        private class ThemedRenderer : ToolStripProfessionalRenderer
        {
            private readonly bool isDark;

            public ThemedRenderer(ProfessionalColorTable table, bool dark) : base(table)
            {
                isDark = dark;
                RoundedEdges = false;
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = e.Item.Enabled ? e.Item.ForeColor : SystemColors.GrayText;
                base.OnRenderArrow(e);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                if (!e.Item.Enabled)
                {
                    base.OnRenderItemCheck(e);
                    return;
                }

                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color checkColor = isDark
                    ? Color.FromArgb(225, 225, 225)
                    : Color.FromArgb(30, 30, 30);

                if (e.Item.Selected)
                {
                    Color boxFill = isDark
                        ? Color.FromArgb(65, 65, 65)
                        : Color.FromArgb(215, 215, 215);

                    using (var brush = new SolidBrush(boxFill))
                        g.FillRectangle(brush, e.ImageRectangle);
                }

                Rectangle r = e.ImageRectangle;
                float cx = r.X + r.Width / 2f;
                float cy = r.Y + r.Height / 2f;

                PointF p1 = new PointF(cx - 4.5f, cy + 0.2f);
                PointF p2 = new PointF(cx - 1.2f, cy + 3.5f);
                PointF p3 = new PointF(cx + 4.8f, cy - 3.5f);

                using (var pen = new Pen(checkColor, 1.8f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new[] { p1, p2, p3 });
                }
            }
        }

        private class ThemedColorTable : ProfessionalColorTable
        {
            private readonly Color surface;
            private readonly Color popup;
            private readonly Color hover;
            private readonly Color pressed;
            private readonly Color border;
            private readonly Color separator;

            public ThemedColorTable(Color background, bool dark)
            {
                int s = dark ? 1 : -1;

                surface = background;
                popup = Shade(background, 10 * s);
                hover = Shade(background, 40 * s);
                pressed = Shade(background, 55 * s);
                border = Shade(background, 70 * s);
                separator = Shade(background, 45 * s);
            }

            private static Color Shade(Color c, int delta)
            {
                return Color.FromArgb(c.A,
                    Math.Max(0, Math.Min(255, c.R + delta)),
                    Math.Max(0, Math.Min(255, c.G + delta)),
                    Math.Max(0, Math.Min(255, c.B + delta)));
            }

            public override Color MenuStripGradientBegin { get { return surface; } }
            public override Color MenuStripGradientEnd { get { return surface; } }
            public override Color ToolStripDropDownBackground { get { return popup; } }
            public override Color ImageMarginGradientBegin { get { return popup; } }
            public override Color ImageMarginGradientMiddle { get { return popup; } }
            public override Color ImageMarginGradientEnd { get { return popup; } }
            public override Color MenuBorder { get { return border; } }
            public override Color SeparatorDark { get { return separator; } }
            public override Color SeparatorLight { get { return popup; } }
            public override Color MenuItemBorder { get { return border; } }
            public override Color MenuItemSelected { get { return hover; } }
            public override Color MenuItemSelectedGradientBegin { get { return hover; } }
            public override Color MenuItemSelectedGradientEnd { get { return hover; } }
            public override Color MenuItemPressedGradientBegin { get { return pressed; } }
            public override Color MenuItemPressedGradientMiddle { get { return pressed; } }
            public override Color MenuItemPressedGradientEnd { get { return pressed; } }
            public override Color CheckBackground { get { return popup; } }
            public override Color CheckSelectedBackground { get { return hover; } }
            public override Color CheckPressedBackground { get { return pressed; } }
        }
    }
}