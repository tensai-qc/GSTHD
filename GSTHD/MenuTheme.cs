using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace GSTHD
{
    static class MenuTheme
    {
        public static void Apply(ToolStripDropDown menu, Color background)
        {
            bool dark = background.GetBrightness() < 0.5f;
            Color foreground = dark ? Color.FromArgb(230, 230, 230) : Color.FromArgb(25, 25, 25);

            var colors = new ThemedColorTable(background, dark);

            // A popup menu is painted with its BackColor once set: the window's would look see-through
            menu.BackColor = colors.ToolStripDropDownBackground;
            menu.ForeColor = foreground;
            menu.Renderer = new ThemedRenderer(colors, dark);

            foreach (ToolStripItem item in menu.Items)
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

        private static readonly ConditionalWeakTable<ToolStripItem, object> dotted = new ConditionalWeakTable<ToolStripItem, object>();

        /// <summary>An orange dot after the item's text, as on the menu button: an update.</summary>
        public static void SetDot(ToolStripItem item, bool dot)
        {
            if (HasDot(item) == dot) return;
            if (dot) dotted.Add(item, null);
            else dotted.Remove(item);
            item.Invalidate();
        }

        public static bool HasDot(ToolStripItem item) => dotted.TryGetValue(item, out _);
        /// <summary>The color with a share (0 to 1) of the background mixed in.</summary>
        public static Color Blend(Color color, Color background, float amount)
        {
            return Color.FromArgb(
                (int)System.Math.Round(color.R + (background.R - color.R) * amount),
                (int)System.Math.Round(color.G + (background.G - color.G) * amount),
                (int)System.Math.Round(color.B + (background.B - color.B) * amount));
        }

        private class ThemedRenderer : ToolStripProfessionalRenderer
        {
            private readonly bool isDark;

            public ThemedRenderer(ProfessionalColorTable table, bool dark) : base(table)
            {
                isDark = dark;
                RoundedEdges = false;
            }

            // Space right of the submenu arrows, as last painted (the menu's items are painted in order)
            private int arrowRightMargin = -1;

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = e.Item.Enabled ? e.Item.ForeColor : SystemColors.GrayText;
                if (e.Item != null)
                    arrowRightMargin = e.Item.Width - e.ArrowRectangle.Right;
                base.OnRenderArrow(e);
            }

            // Shortcuts right-aligned with the submenu arrows, rather than right after their item's text
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                var item = e.Item as ToolStripMenuItem;
                bool shortcut = item != null && item.ShortcutKeys != Keys.None && e.Text != item.Text;
                if (shortcut && arrowRightMargin >= 0)
                {
                    Rectangle r = e.TextRectangle;
                    int right = item.Width - arrowRightMargin;
                    if (right > r.Right)
                    {
                        e.TextRectangle = new Rectangle(r.X, r.Y, right - r.X, r.Height);
                        e.TextFormat = (e.TextFormat & ~TextFormatFlags.HorizontalCenter) | TextFormatFlags.Right;
                    }
                }
                if (shortcut && item.Enabled)
                    e.TextColor = Blend(e.TextColor, ColorTable.ToolStripDropDownBackground, ShortcutDimming);
                base.OnRenderItemText(e);

                // Not for the shortcut column, painted for each item even without a shortcut
                if (e.Text == e.Item.Text && HasDot(e.Item))
                {
                    Size text = TextRenderer.MeasureText(e.Graphics, e.Text, e.TextFont, e.TextRectangle.Size, e.TextFormat);
                    float r = CustomTitleBar.UpdateDotRadius;
                    float x = e.TextRectangle.X + text.Width + 2 * r, y = e.TextRectangle.Y + e.TextRectangle.Height / 2f;
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var brush = new SolidBrush(CustomTitleBar.UpdateAccent(isDark)))
                        e.Graphics.FillEllipse(brush, x - r, y - r, 2 * r, 2 * r);
                }
            }

            private const float ShortcutDimming = 0.35f;   // share of the background mixed into a shortcut's color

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
            private readonly Color popup;
            private readonly Color hover;
            private readonly Color pressed;
            private readonly Color border;
            private readonly Color separator;

            public ThemedColorTable(Color background, bool dark)
            {
                int s = dark ? 1 : -1;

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