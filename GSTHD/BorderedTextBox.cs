using System.Drawing;
using System.Windows.Forms;

namespace GSTHD
{
    class BorderedTextBox : Panel, IFocusEntry
    {
        public TextBox Input { get; }

        private Color borderColor = Color.GhostWhite;
        private int borderThickness;
        private int textPadding;

        public BorderedTextBox(TextBox input)
        {
            Input = input;
            Input.BorderStyle = BorderStyle.None;

            BackColor = input.BackColor;
            SetStyle(ControlStyles.ResizeRedraw, true);

            Controls.Add(Input);
        }

        public Color BorderColor
        {
            get => borderColor;
            set { borderColor = value; Invalidate(); }
        }

        public int BorderThickness
        {
            get => borderThickness;
            set { borderThickness = System.Math.Max(0, value); PerformLayout(); Invalidate(); }
        }

        public int TextPadding
        {
            get => textPadding;
            set { textPadding = System.Math.Max(0, value); PerformLayout(); }
        }

        public void FocusEntry()
        {
            Input.Focus();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);

            int t = borderThickness;
            int innerWidth = System.Math.Max(1, Width - 2 * t - 2 * textPadding);
            int innerHeight = System.Math.Max(1, Height - 2 * t);

            Input.Width = innerWidth;
            Input.Location = new Point(t + textPadding, t + (innerHeight - Input.Height) / 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            int t = borderThickness;
            if (t <= 0) return;

            using (var brush = new SolidBrush(borderColor))
            {
                e.Graphics.FillRectangle(brush, 0, 0, Width, t);
                e.Graphics.FillRectangle(brush, 0, Height - t, Width, t);
                e.Graphics.FillRectangle(brush, 0, t, t, Height - 2 * t);
                e.Graphics.FillRectangle(brush, Width - t, t, t, Height - 2 * t);
            }
        }
    }
}