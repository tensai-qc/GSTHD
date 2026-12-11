using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>Menu → Load Layout → Download…: the repository's layouts, one downloaded and loaded.</summary>
    class DownloadLayoutForm : ThemedDialog
    {
        private readonly LayoutDownloader downloader;
        private readonly NoteTreeView tree;

        private const string DownloadText = "Download", DownloadingText = "Downloading…";
        private readonly Label message;   // in place of the tree: loading, no layouts, problem
        private readonly Button download;
        private readonly Button cancel;

        public DownloadLayoutForm(MainForm form) : base(form.BackColor)
        {
            downloader = new LayoutDownloader(form);

            Text = "Download Layout";
            ClientSize = new Size(Dpi.Px(320), Dpi.Px(360));

            int margin = Dpi.Px(12), buttonHeight = Dpi.Px(28);
            int buttonWidth = System.Math.Max(Dpi.Px(88), TextRenderer.MeasureText(DownloadingText, Font).Width + Dpi.Px(16));

            tree = new NoteTreeView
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
                NoteColor = Dimmed,
                Note = node => node.Tag is LayoutDownloader.Entry ? LayoutDownloader.NeedsNewerVersion : null,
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
            var frame = Frame(tree);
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

        private string SelectedPath => tree.SelectedNode?.Tag as string;

        private Color Dimmed => MenuTheme.Blend(foreground, field, 0.5f);

        /// <summary>
        /// A note at the right of some rows, drawn after Windows paints the tree (owner drawing would leave Windows'
        /// own text and selection to redo), only where it repainted: drawn twice, antialiased text thickens.
        /// </summary>
        private class NoteTreeView : TreeView
        {
            public Func<TreeNode, string> Note = node => null;
            public Color NoteColor;

            private static int NoteMargin => Dpi.Px(8);   // from the right edge
            private static int NoteGap => Dpi.Px(12);     // between the node's text and its note

            /// <summary>The text of a node with a note, cut with an ellipsis so that the note fits (full text in Name).</summary>
            public void FitNotes()
            {
                if (!IsHandleCreated) return;
                for (var node = Nodes.Count > 0 ? Nodes[0] : null; node != null; node = node.NextVisibleNode)
                {
                    string note = Note(node);
                    if (note == null) continue;
                    if (node.Name.Length == 0) node.Name = node.Text;
                    int available = ClientSize.Width - NoteMargin - Measure(note) - NoteGap - node.Bounds.Left;
                    string text = node.Name;
                    for (int n = text.Length; n > 0 && Measure(text) > available; n--)
                        text = node.Name.Substring(0, n - 1).TrimEnd() + "…";
                    if (node.Text != text) node.Text = text;
                }
            }

            private int Measure(string text) =>
                TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;

            protected override void OnAfterExpand(TreeViewEventArgs e)
            {
                base.OnAfterExpand(e);
                FitNotes();
            }

            protected override void OnClientSizeChanged(EventArgs e)
            {
                base.OnClientSizeChanged(e);
                FitNotes();
            }

            private const int WM_PAINT = 0x000F;

            [DllImport("user32.dll")] private static extern int GetUpdateRgn(IntPtr hWnd, IntPtr hRgn, bool erase);
            [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
            [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);

            protected override void WndProc(ref Message m)
            {
                if (m.Msg != WM_PAINT || m.WParam != IntPtr.Zero)
                {
                    base.WndProc(ref m);
                    return;
                }
                IntPtr updated = CreateRectRgn(0, 0, 0, 0);
                try
                {
                    GetUpdateRgn(Handle, updated, false);
                    base.WndProc(ref m);
                    using (var clip = Region.FromHrgn(updated))
                    using (var g = CreateGraphics())
                    {
                        g.Clip = clip;
                        for (var node = TopNode; node != null && node.Bounds.Top < ClientSize.Height; node = node.NextVisibleNode)
                        {
                            string note = Note(node);
                            if (note == null) continue;
                            var bounds = node.Bounds;
                            var row = Rectangle.FromLTRB(bounds.Right, bounds.Top, ClientSize.Width - NoteMargin, bounds.Bottom);
                            TextRenderer.DrawText(g, note, Font, row, NoteColor,
                                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                        }
                    }
                }
                finally
                {
                    DeleteObject(updated);
                }
            }
        }

        /// <summary>
        /// A node per folder (collapsed), a node per layout (its path as Tag), as in Menu → Load Layout. A layout for a
        /// newer version of GSTHD is greyed out, with the reason on its right, and its Tag is not a path: never downloaded.
        /// </summary>
        private void AddLayouts(IEnumerable<LayoutDownloader.Entry> entries)
        {
            foreach (var entry in entries)
            {
                string[] parts = LayoutDownloader.DisplayName(entry.Path).Split('/');
                var nodes = tree.Nodes;
                for (int i = 0; i < parts.Length - 1; i++)
                {
                    var folder = nodes.Cast<TreeNode>().FirstOrDefault(n => n.Tag == null &&
                        string.Equals(n.Text, parts[i], StringComparison.OrdinalIgnoreCase)) ?? nodes.Add(parts[i]);
                    nodes = folder.Nodes;
                }
                var node = new TreeNode(parts[parts.Length - 1]) { Tag = entry.TooNew ? (object)entry : entry.Path };
                if (entry.TooNew) node.ForeColor = Dimmed;
                nodes.Add(node);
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
                var entries = await LayoutDownloader.ListAsync();
                if (IsDisposed) return;
                AddLayouts(entries);
                if (entries.Count == 0)
                {
                    message.Text = "No layouts available.";
                    return;
                }
                message.Hide();
                tree.Show();
                tree.FitNotes();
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
