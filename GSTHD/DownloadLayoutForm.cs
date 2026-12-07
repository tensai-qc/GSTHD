using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>Menu → Load Layout → Download…: the repository's layouts, one downloaded and loaded.</summary>
    class DownloadLayoutForm : Form
    {
        private readonly LayoutDownloader downloader;
        private readonly TreeView tree;

        private const string DownloadText = "Download", DownloadingText = "Downloading…";
        private readonly Label message;   // in place of the tree: loading, no layouts, problem
        private readonly Button download;
        private readonly Button cancel;

        // The app's colors, shaded like its menu (MenuTheme)
        private readonly bool dark;
        private readonly Color foreground, field, hover, pressed, border;

        public DownloadLayoutForm(MainForm form)
        {
            downloader = new LayoutDownloader(form);

            Color background = form.BackColor;
            dark = background.GetBrightness() < 0.5f;
            int s = dark ? 1 : -1;
            foreground = dark ? Color.FromArgb(230, 230, 230) : Color.FromArgb(25, 25, 25);
            field = Shade(background, 10 * s);
            hover = Shade(background, 40 * s);
            pressed = Shade(background, 55 * s);
            border = Shade(background, 70 * s);

            Text = "Download Layout";
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Dpi.Px(320), Dpi.Px(360));
            BackColor = background;
            ForeColor = foreground;

            int margin = Dpi.Px(12), buttonHeight = Dpi.Px(28);
            int buttonWidth = System.Math.Max(Dpi.Px(88), TextRenderer.MeasureText(DownloadingText, Font).Width + Dpi.Px(16));

            // The tree's own border is drawn in the system's color: a one-pixel frame around a borderless tree instead
            var frame = new Panel
            {
                Padding = new Padding(1),
                BackColor = border,
            };
            tree = new TreeView
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                Visible = false,
                ShowLines = false,
                FullRowSelect = true,
                HideSelection = false,
                ItemHeight = Font.Height + Dpi.Px(6),
                BackColor = field,
                ForeColor = foreground,
                TreeViewNodeSorter = new FoldersFirst(),
            };
            message = new Label
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(margin),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = field,
                ForeColor = foreground,
                Text = "Loading…",
            };
            frame.Controls.Add(tree);
            frame.Controls.Add(message);
            cancel = CreateButton("Cancel", buttonWidth, buttonHeight);
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Location = new Point(ClientSize.Width - margin - buttonWidth, ClientSize.Height - margin - buttonHeight);
            download = CreateButton(DownloadText, buttonWidth, buttonHeight);
            download.Enabled = false;
            download.Location = new Point(cancel.Left - Dpi.Px(8) - buttonWidth, cancel.Top);

            frame.Bounds = Rectangle.FromLTRB(margin, margin, ClientSize.Width - margin, cancel.Top - margin);
            Controls.AddRange(new Control[] { frame, download, cancel });
            AcceptButton = download;
            CancelButton = cancel;

            // Explorer's carets and selection (dark ones, with a dark scroll bar)
            tree.HandleCreated += (s2, e) => SetWindowTheme(tree.Handle, dark ? "DarkMode_Explorer" : "Explorer", null);
            tree.AfterSelect += (s2, e) => download.Enabled = SelectedPath != null;
            tree.NodeMouseDoubleClick += (s2, e) => { if (e.Node.Tag is string) Download(); };   // a folder opens or closes
            download.Click += (s2, e) => Download();
            Shown += (s2, e) => LoadList();
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            CustomFrame.ApplyTheme(this, BackColor, caption: true);
        }

        private Button CreateButton(string text, int width, int height)
        {
            var button = new Button
            {
                Text = text,
                Size = new Size(width, height),
                FlatStyle = FlatStyle.Flat,
                BackColor = field,
                ForeColor = foreground,
                UseVisualStyleBackColor = false,
            };
            button.FlatAppearance.BorderColor = border;
            button.FlatAppearance.MouseOverBackColor = hover;
            button.FlatAppearance.MouseDownBackColor = pressed;
            return button;
        }

        private static Color Shade(Color c, int delta)
        {
            return Color.FromArgb(
                System.Math.Max(0, System.Math.Min(255, c.R + delta)),
                System.Math.Max(0, System.Math.Min(255, c.G + delta)),
                System.Math.Max(0, System.Math.Min(255, c.B + delta)));
        }

        private string SelectedPath => tree.SelectedNode?.Tag as string;

        /// <summary>A node per folder (collapsed), a node per layout (its path as Tag), as in Menu → Load Layout.</summary>
        private void AddLayouts(IEnumerable<string> paths)
        {
            foreach (string path in paths)
            {
                string[] parts = LayoutDownloader.DisplayName(path).Split('/');
                var nodes = tree.Nodes;
                for (int i = 0; i < parts.Length - 1; i++)
                {
                    var folder = nodes.Cast<TreeNode>().FirstOrDefault(n => n.Tag == null &&
                        string.Equals(n.Text, parts[i], StringComparison.OrdinalIgnoreCase)) ?? nodes.Add(parts[i]);
                    nodes = folder.Nodes;
                }
                nodes.Add(new TreeNode(parts[parts.Length - 1]) { Tag = path });
            }
            tree.Sort();
        }

        private class FoldersFirst : System.Collections.IComparer
        {
            public int Compare(object x, object y)
            {
                TreeNode a = (TreeNode)x, b = (TreeNode)y;
                if ((a.Tag == null) != (b.Tag == null)) return a.Tag == null ? -1 : 1;
                return AppMenu.CompareNames(a.Text, b.Text);
            }
        }

        private async void LoadList()
        {
            try
            {
                var paths = await LayoutDownloader.ListAsync();
                if (IsDisposed) return;
                AddLayouts(paths);
                if (paths.Count == 0)
                {
                    message.Text = "No layouts available.";
                    return;
                }
                message.Hide();
                tree.Show();
                tree.Focus();
            }
            catch (DownloadException ex)
            {
                if (!IsDisposed) message.Text = ex.Message;
            }
        }

        private async void Download()
        {
            string path = SelectedPath;
            if (path == null) return;

            tree.Enabled = download.Enabled = cancel.Enabled = false;
            download.Text = DownloadingText;
            bool loaded = await downloader.DownloadAsync(path, this);
            if (IsDisposed) return;
            if (loaded)
            {
                DialogResult = DialogResult.OK;
                return;
            }
            download.Text = DownloadText;
            tree.Enabled = cancel.Enabled = true;
            download.Enabled = SelectedPath != null;
            tree.Focus();
        }
    }
}
