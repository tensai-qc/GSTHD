using System.Drawing;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>Menu → Scale…: the layouts' scale, in % (settings.json).</summary>
    class ScaleForm : ThemedDialog
    {
        private readonly TextBox input;
        private readonly Button ok;

        public int Percent { get; private set; }

        /// <param name="min">The smallest offered (title bar's buttons).</param>
        /// <param name="max">At most Layout.MaxScale: the largest that fits on the screen.</param>
        public ScaleForm(Color background, int scale, int min, int max) : base(background)
        {
            Text = "Scale";

            int margin = Dpi.Px(12), buttonHeight = Dpi.Px(28), buttonWidth = Dpi.Px(88), gap = Dpi.Px(8);
            ClientSize = new Size(2 * margin + 2 * buttonWidth + gap, 0);

            var hint = new Label
            {
                AutoSize = true,
                Location = new Point(margin, margin),
                Text = $"Layout size, from {min} to {max} %.",
            };
            Controls.Add(hint);

            input = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                BackColor = field,
                ForeColor = foreground,
                MaxLength = 3,
                TextAlign = HorizontalAlignment.Right,
                Font = Font,
                Text = scale.ToString(),
            };
            var percent = new Label { AutoSize = true, Text = "%", Font = Font };
            int inputHeight = input.PreferredHeight;
            var frame = Frame(input);
            frame.Padding = new Padding(Dpi.Px(4), Dpi.Px(3), Dpi.Px(4), Dpi.Px(3));
            frame.BackColor = field;
            frame.Paint += (s, e) =>
            {
                using (var pen = new Pen(border))
                    e.Graphics.DrawRectangle(pen, 0, 0, frame.Width - 1, frame.Height - 1);
            };
            ClientSize = new Size(System.Math.Max(ClientSize.Width, hint.Right + margin), 0);
            int percentGap = Dpi.Px(4), frameWidth = Dpi.Px(60);
            int inputLeft = (ClientSize.Width - (frameWidth + percentGap + percent.PreferredWidth)) / 2;
            frame.Bounds = new Rectangle(inputLeft, hint.Bottom + margin, frameWidth, inputHeight + Dpi.Px(6));
            percent.Location = new Point(frame.Right + percentGap, frame.Top + (frame.Height - percent.PreferredHeight) / 2);
            Controls.Add(frame);
            Controls.Add(percent);

            var cancel = CreateButton("Cancel", buttonWidth, buttonHeight);
            cancel.DialogResult = DialogResult.Cancel;
            ok = CreateButton("OK", buttonWidth, buttonHeight);
            ok.DialogResult = DialogResult.OK;
            int buttonsTop = frame.Bottom + margin + Dpi.Px(4);
            ClientSize = new Size(ClientSize.Width, buttonsTop + buttonHeight + margin);
            cancel.Location = new Point(ClientSize.Width - margin - buttonWidth, buttonsTop);
            ok.Location = new Point(cancel.Left - gap - buttonWidth, buttonsTop);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;

            input.KeyPress += (s, e) => e.Handled = !char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar);
            input.TextChanged += (s, e) => ok.Enabled = TryParse(input.Text, min, max, out _);
            ok.Enabled = TryParse(input.Text, min, max, out _);
            input.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down) return;
                TryParse(input.Text, min, max, out int value);
                input.Text = System.Math.Max(min, System.Math.Min(max, value + (e.KeyCode == Keys.Up ? 5 : -5))).ToString();
                input.SelectAll();
                e.Handled = true;
            };
            Shown += (s, e) => { input.Focus(); input.SelectAll(); };
            FormClosing += (s, e) =>
            {
                if (DialogResult == DialogResult.OK) Percent = int.Parse(input.Text);
            };
        }

        /// <summary>A whole number from min to max.</summary>
        internal static bool TryParse(string text, int min, int max, out int scale)
        {
            return int.TryParse(text?.Trim(), out scale) && scale >= min && scale <= max;
        }
    }
}
