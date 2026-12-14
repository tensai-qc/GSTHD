using System;
using System.Drawing;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>Shown without a layout: a way to download or import one.</summary>
    class NoLayoutPage : Panel
    {
        private readonly Label text, hint;
        private readonly Button download, import;

        public event EventHandler DownloadClicked, ImportClicked;

        public NoLayoutPage(Color background)
        {
            Dock = DockStyle.Fill;
            BackColor = background;
            Font = SystemFonts.MessageBoxFont;
            Color foreground = ThemedDialog.Foreground(background);

            text = new Label { Text = "Add a layout to get started", AutoSize = true, ForeColor = foreground };
            hint = new Label
            {
                Text = "Or choose one of yours in ··· → Layouts.",
                AutoSize = true,
                ForeColor = MenuTheme.Blend(foreground, background, 0.6f),
            };
            const string DownloadText = "Download a layout", ImportText = "Import a layout file";
            int width = System.Math.Max(TextRenderer.MeasureText(DownloadText, Font).Width, TextRenderer.MeasureText(ImportText, Font).Width);
            var size = new Size(System.Math.Max(Dpi.Px(160), width + Dpi.Px(24)), Dpi.Px(32));
            download = ThemedDialog.CreateButton(DownloadText, size, background);
            download.Click += (s, e) => DownloadClicked?.Invoke(this, EventArgs.Empty);
            import = ThemedDialog.CreateButton(ImportText, size, background);
            import.Click += (s, e) => ImportClicked?.Invoke(this, EventArgs.Empty);

            Controls.AddRange(new Control[] { text, download, import, hint });
        }

        // Not hint.Visible: false until the page is shown
        private bool showLoadHint = true;

        /// <summary>The line about the Layouts menu, only if there are layouts to load.</summary>
        public bool ShowLoadHint
        {
            get => showLoadHint;
            set
            {
                showLoadHint = hint.Visible = value;
                PerformLayout();
            }
        }

        // Centred, one under the other
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (hint == null) return;   // setting Font in the constructor lays out first
            var items = showLoadHint ? new Control[] { text, download, import, hint } : new Control[] { text, download, import };
            int[] gaps = { 0, Dpi.Px(16), Dpi.Px(8), Dpi.Px(14) };
            int height = 0;
            for (int i = 0; i < items.Length; i++)
                height += gaps[i] + items[i].Height;

            int y = (ClientSize.Height - height) / 2;
            for (int i = 0; i < items.Length; i++)
            {
                y += gaps[i];
                items[i].Location = new Point((ClientSize.Width - items[i].Width) / 2, y);
                y += items[i].Height;
            }
        }
    }
}
