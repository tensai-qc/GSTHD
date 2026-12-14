using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>Menu → Layouts → Download…: the repository's layouts, one downloaded and loaded.</summary>
    class DownloadLayoutForm : ThemedDialog
    {
        private readonly LayoutDownloader downloader;
        private readonly NoteTreeView tree;

        private const string DownloadText = "Download", DownloadingText = "Downloading…";
        private readonly Label message;   // in place of the tree: loading, no layouts, problem
        private readonly Button download;
        private readonly Button cancel;
        private readonly PreviewBox preview;
        // Loaded once each, disposed with the window
        private readonly Dictionary<string, Preview> previews = new Dictionary<string, Preview>(StringComparer.OrdinalIgnoreCase);

        public DownloadLayoutForm(MainForm form) : base(form.BackColor)
        {
            downloader = new LayoutDownloader(form);
            outdated = form.OutdatedLayout;

            Text = "Download Layout";
            ClientSize = new Size(Dpi.Px(620), Dpi.Px(460));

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
                UpdateColor = CustomTitleBar.UpdateAccent(dark),
                Note = node => node.Tag is LayoutDownloader.Entry ? LayoutDownloader.NeedsNewerVersion
                    : IsOutdated(node) ? UpdateAvailable : null,
                IsUpdate = IsOutdated,
                Dot = LeadsToOutdated,
            };
            message = new Label
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(margin),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = field,
                ForeColor = foreground,
            };
            var frame = Frame(tree);
            frame.Controls.Add(message);
            cancel = CreateButton("Cancel", buttonWidth, buttonHeight);
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Location = new Point(ClientSize.Width - margin - buttonWidth, ClientSize.Height - margin - buttonHeight);
            download = CreateButton(DownloadText, buttonWidth, buttonHeight);
            download.Enabled = false;
            download.Location = new Point(cancel.Left - Dpi.Px(8) - buttonWidth, cancel.Top);

            frame.Bounds = Rectangle.FromLTRB(margin, margin, margin + Dpi.Px(260), cancel.Top - margin);
            preview = new PreviewBox { Dock = DockStyle.Fill, BackColor = field, ForeColor = Dimmed, Padding = new Padding(margin) };
            preview.Display(null, Size.Empty, NoSelection);
            var previewFrame = Frame(preview);
            previewFrame.Bounds = Rectangle.FromLTRB(frame.Right + margin, margin, ClientSize.Width - margin, frame.Bottom);
            Controls.AddRange(new Control[] { frame, previewFrame, download, cancel });
            AcceptButton = download;
            CancelButton = cancel;

            // Explorer's carets and selection (dark ones, with a dark scroll bar)
            tree.HandleCreated += (s2, e) => SetWindowTheme(tree.Handle, dark ? "DarkMode_Explorer" : "Explorer", null);
            tree.AfterSelect += (s2, e) =>
            {
                download.Enabled = SelectedPath != null;
                ShowPreview();
            };
            tree.NodeMouseDoubleClick += (s2, e) => { if (e.Node.Tag is string) Download(); };   // a folder opens or closes
            download.Click += (s2, e) => Download();
            Shown += (s2, e) => LoadList();
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        private string SelectedPath => tree.SelectedNode?.Tag as string;

        private const string NoSelection = "Select a layout to see a preview.";

        /// <summary>The selected layout, downloaded with its templates (kept for Download), shown with the local images.</summary>
        private async void ShowPreview()
        {
            string path = SelectedPath;
            if (path == null)
            {
                preview.Display(null, Size.Empty,
                    tree.SelectedNode?.Tag is LayoutDownloader.Entry ? "Needs a newer version of GSTHD." : NoSelection);
                return;
            }
            if (!previews.ContainsKey(path))
            {
                preview.Display(null, Size.Empty, null);
                LayoutDownloader.Files files;
                try
                {
                    files = await downloader.FetchAsync(path);
                }
                catch (Exception ex) when (LayoutDownloader.IsConnectionProblem(ex))
                {
                    if (!IsDisposed && SelectedPath == path) preview.Display(null, Size.Empty, "Could not download the preview.");
                    return;
                }
                if (IsDisposed || SelectedPath != path) return;

                // Not for a layout passed over with the arrow keys
                await Task.Delay(50);
                if (IsDisposed || SelectedPath != path) return;
                if (!previews.ContainsKey(path))
                {
                    var layout = downloader.LoadPreview(path, files, preview.Area, out Size visible);
                    previews[path] = new Preview { Layout = layout, Visible = visible };
                }
            }
            var shown = previews[path];
            preview.Display(shown.Layout, shown.Visible, "No preview.");
        }

        private class Preview
        {
            public Layout Layout;   // null if it cannot be loaded
            public Size Visible;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var shown in previews.Values) shown.Layout?.Dispose();
                previews.Clear();
            }
            base.Dispose(disposing);
        }

        /// <summary>A layout's visible part, centred, out of reach of mouse and keyboard; otherwise a message.</summary>
        private class PreviewBox : Panel, IMessageFilter
        {
            private readonly Panel holder = new Panel { Visible = false };
            private Layout layout;
            private string message;

            public PreviewBox()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                    ControlStyles.UserPaint, true);
                Controls.Add(holder);
            }

            // Painted with its children off screen, shown at once: no empty background before the elements
            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.ExStyle |= 0x02000000;   // WS_EX_COMPOSITED
                    return cp;
                }
            }

            /// <summary>Where a layout fits.</summary>
            public Size Area => new Size(ClientSize.Width - Padding.Horizontal, ClientSize.Height - Padding.Vertical);

            /// <param name="message">Shown without a layout.</param>
            public void Display(Layout layout, Size visible, string message)
            {
                this.message = message;
                if (layout != this.layout)
                {
                    // Hidden while its windows are created: otherwise each shows as it is created, empty first
                    holder.Visible = false;
                    holder.SuspendLayout();
                    if (this.layout != null) holder.Controls.Remove(this.layout);
                    this.layout = layout;
                    if (layout != null)
                    {
                        holder.Size = visible;
                        holder.BackColor = layout.BackColor;
                        layout.Dock = DockStyle.Top;
                        Untouchable(layout);
                        holder.Controls.Add(layout);
                    }
                    holder.ResumeLayout();
                    Center();
                    if (layout != null)
                    {
                        layout.CreateControl();
                        holder.Visible = true;
                    }
                }
                Invalidate();
            }

            // Not in the dialog's Tab order, the usual cursor
            private static void Untouchable(Control control)
            {
                control.TabStop = false;
                control.Cursor = Cursors.Default;
                foreach (Control child in control.Controls) Untouchable(child);
            }

            private void Center()
            {
                holder.Location = new Point((ClientSize.Width - holder.Width) / 2, (ClientSize.Height - holder.Height) / 2);
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                Center();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(BackColor);
                if (layout == null && !string.IsNullOrEmpty(message))
                    TextRenderer.DrawText(e.Graphics, message, Font, new Rectangle(Padding.Left, Padding.Top, Area.Width, Area.Height),
                        ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                Application.AddMessageFilter(this);
            }

            protected override void OnHandleDestroyed(EventArgs e)
            {
                Application.RemoveMessageFilter(this);
                base.OnHandleDestroyed(e);
            }

            [DllImport("user32.dll")]
            private static extern bool IsChild(IntPtr parent, IntPtr window);

            // The layout's mouse and keyboard messages (a text box could otherwise be typed in, an item marked)
            public bool PreFilterMessage(ref Message m)
            {
                bool input = (m.Msg >= 0x0100 && m.Msg <= 0x0109)       // WM_KEYDOWN … WM_UNICHAR
                    || (m.Msg >= 0x0200 && m.Msg <= 0x020E)             // WM_MOUSEMOVE … WM_MOUSEHWHEEL
                    || (m.Msg >= 0x00A0 && m.Msg <= 0x00AD);            // non-client mouse messages
                return input && holder.IsHandleCreated && (m.HWnd == holder.Handle || IsChild(holder.Handle, m.HWnd));
            }
        }

        private Color Dimmed => MenuTheme.Blend(foreground, field, 0.5f);

        /// <summary>
        /// A note at the right of some rows, drawn after Windows paints the tree (owner drawing would leave Windows'
        /// own text and selection to redo), only where it repainted: drawn twice, antialiased text thickens.
        /// </summary>
        // The active layout, if the repository has a newer version: shown on it and on the folders leading to it
        private readonly string outdated;
        private const string UpdateAvailable = "update available";

        private bool IsOutdated(TreeNode node) =>
            outdated != null && node.Tag is string path && string.Equals(path, outdated, StringComparison.OrdinalIgnoreCase);

        private bool LeadsToOutdated(TreeNode node) =>
            node.Tag == null && node.Nodes.Cast<TreeNode>().Any(child => IsOutdated(child) || LeadsToOutdated(child));

        private class NoteTreeView : TreeView
        {
            public Func<TreeNode, string> Note = node => null;
            public Color NoteColor, UpdateColor;
            public Func<TreeNode, bool> IsUpdate = node => false;
            // An update-colored dot after the text
            public Func<TreeNode, bool> Dot = node => false;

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
                            var bounds = node.Bounds;
                            if (Dot(node))
                            {
                                float r = CustomTitleBar.UpdateDotRadius, x = bounds.Right + 2 * r, y = bounds.Top + bounds.Height / 2f;
                                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                                using (var brush = new SolidBrush(UpdateColor))
                                    g.FillEllipse(brush, x - r, y - r, 2 * r, 2 * r);
                            }
                            string note = Note(node);
                            if (note == null) continue;
                            var row = Rectangle.FromLTRB(bounds.Right, bounds.Top, ClientSize.Width - NoteMargin, bounds.Bottom);
                            TextRenderer.DrawText(g, note, Font, row, IsUpdate(node) ? UpdateColor : NoteColor,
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
        /// A node per folder (collapsed), a node per layout (its path as Tag), as in Menu → Layouts. A layout for a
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
                downloader.Prefetch(entries.Where(entry => !entry.TooNew).Select(entry => entry.Path));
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
