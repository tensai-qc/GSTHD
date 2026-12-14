using System;
using System.Drawing;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>A modal window in the app's colors, shaded like its menu (MenuTheme).</summary>
    class ThemedDialog : Form
    {
        protected readonly bool dark;
        protected readonly Color foreground, field, hover, pressed, border;

        protected ThemedDialog(Color background)
        {
            dark = background.GetBrightness() < 0.5f;
            int s = dark ? 1 : -1;
            foreground = Foreground(background);
            field = Shade(background, 10 * s);
            hover = Shade(background, 40 * s);
            pressed = Shade(background, 55 * s);
            border = Shade(background, 70 * s);

            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = background;
            ForeColor = foreground;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            CustomFrame.ApplyTheme(this, BackColor, caption: true);
        }

        protected Button CreateButton(string text, int width, int height)
        {
            return CreateButton(text, new Size(width, height), BackColor);
        }

        /// <summary>A button in the dialogs' style, on that background.</summary>
        internal static Button CreateButton(string text, Size size, Color background)
        {
            int s = background.GetBrightness() < 0.5f ? 1 : -1;
            var button = new Button
            {
                Text = text,
                Size = size,
                FlatStyle = FlatStyle.Flat,
                BackColor = Shade(background, 10 * s),
                ForeColor = Foreground(background),
                UseVisualStyleBackColor = false,
            };
            button.FlatAppearance.BorderColor = Shade(background, 70 * s);
            button.FlatAppearance.MouseOverBackColor = Shade(background, 40 * s);
            button.FlatAppearance.MouseDownBackColor = Shade(background, 55 * s);
            return button;
        }

        internal static Color Foreground(Color background) =>
            background.GetBrightness() < 0.5f ? Color.FromArgb(230, 230, 230) : Color.FromArgb(25, 25, 25);

        /// <summary>The control's own border is drawn in the system's color: a one-pixel frame around it instead.</summary>
        protected Panel Frame(Control borderless)
        {
            var frame = new Panel { Padding = new Padding(1), BackColor = border };
            frame.Controls.Add(borderless);
            return frame;
        }

        private static Color Shade(Color c, int delta)
        {
            return Color.FromArgb(
                System.Math.Max(0, System.Math.Min(255, c.R + delta)),
                System.Math.Max(0, System.Math.Min(255, c.G + delta)),
                System.Math.Max(0, System.Math.Min(255, c.B + delta)));
        }
    }
}
