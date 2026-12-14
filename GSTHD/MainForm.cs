using GSTHD.Util;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace GSTHD
{
    public partial class MainForm : Form
    {
        readonly Dictionary<string, string> ListPlacesWithTag = new Dictionary<string, string>();
        readonly SortedSet<string> ListSometimesHintsSuggestions = new SortedSet<string>();

        AppMenu appMenu;
        NoLayoutPage noLayoutPage;
        public LocalSettings LocalSettings { get; private set; }
        Layout ActiveLayout;
        internal Layout CurrentLayout => ActiveLayout;   // for the tests (GSTHD.Tests)
        internal Form ResizeFrame => edgeResize.Frame;
        internal Form ResizePreview => edgeResize.Preview;
        internal int? ResizePreviewPercent => edgeResize.PreviewPercent;
        Settings ActiveSettings;
        CustomTitleBar titleBar;
        EdgeResize edgeResize;

        // The designer's BackColor: the window's until a layout sets its own
        private static readonly Color DefaultBackground = Color.FromArgb(29, 29, 29);

        private const int LayoutChromeWidth = 20;
        private const int LayoutChromeHeight = 43;

        public MainForm()
        {
            InitializeComponent();

            titleBar = new CustomTitleBar(this);
            edgeResize = new EdgeResize(this, WindowSizeAt, SetScale, () => LocalSettings?.ResizeByEdges ?? false);

            int version = Text.LastIndexOf(" v", StringComparison.Ordinal);
            titleBar.ShortTitle = "GSTHD" + (version >= 0 ? Text.Substring(version) : "");
            titleBar.MenuClicked += (s, e) =>
            {
                if (appMenu == null) return;
                titleBar.MenuOpen = true;
                appMenu.ShowMenu(titleBar.MenuButtonBottomLeft, () => titleBar.MenuOpen = false);
            };

            this.FormClosing += MainForm_FormClosing;
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (this.WindowState == FormWindowState.Normal)
            {
                Properties.Settings.Default.WindowLocation = this.Location;
            }
            Properties.Settings.Default.Save();
        }

        private void Initialize(object sender, EventArgs e)
        {
            LoadSettings();
            LoadMenu();
            LoadActiveLayout();
        }

        private void LoadSettings()
        {
            var problems = new List<string>();
            LoadPlaces(problems);
            LocalSettings = ReadLocalSettings(problems);
            ActiveSettings = new Settings(LocalSettings);
            if (problems.Count > 0)
                Dialogs.Show(null, string.Join("\n\n", problems), Config.ErrorMessageTitlePrefix, MessageBoxIcon.None);
        }

        private void LoadMenu()
        {
            appMenu = new AppMenu(this);
            appMenu.SetRenderer();
        }

        /// <summary>A newer release on GitHub: a notice in the menu and a dot on its button, nothing else.</summary>
        internal async void CheckForUpdate()
        {
            checkLayoutUpdates = true;
            CheckLayoutUpdate();

            var release = await UpdateCheck.NewerReleaseAsync(typeof(MainForm).Assembly.GetName().Version);
            if (release == null || IsDisposed || appMenu == null) return;
            appMenu.ShowUpdate(release);
            appUpdateAvailable = true;
            titleBar.UpdateAvailable = true;
        }

        private bool checkLayoutUpdates, appUpdateAvailable;

        /// <summary>The active layout, downloaded and not customized, has a newer version: dots up to it, through Download.</summary>
        private async void CheckLayoutUpdate()
        {
            string path = LocalSettings?.ActiveLayout;
            ShowOutdatedLayout(null);
            if (!checkLayoutUpdates || ActiveLayout == null || path == null) return;

            bool outdated = await new LayoutDownloader(this).IsOutdatedAsync(path);
            if (outdated && !IsDisposed && LocalSettings.ActiveLayout == path)
                ShowOutdatedLayout(path);
        }

        /// <summary>The active layout, if it has a newer version in the repository ("Layouts/Tensai/S10.json").</summary>
        internal string OutdatedLayout { get; private set; }

        private void ShowOutdatedLayout(string path)
        {
            OutdatedLayout = path;
            appMenu?.ShowLayoutUpdate(path != null);
            titleBar.UpdateAvailable = appUpdateAvailable || path != null;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            CustomFrame.ApplyDecorations(this);
            CustomFrame.ApplyTheme(this, BackColor);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Style |= 0x00020000 | 0x00080000;   // WS_MINIMIZEBOX | WS_SYSMENU

                // No WS_MAXIMIZEBOX: the layout sets the size. Same bit as WS_TABSTOP, which WinForms sets
                // (MaximizeBox = false does not clear it).
                cp.Style &= ~0x00010000;
                return cp;
            }
        }

        // WinForms restores without the non-client bar: height put back here (OnResize is too late).
        // Only at the layout's size, give or take 2 px: Windows rounds it on a screen at another scale (647 → 648).
        private void KeepLayoutHeight(ref Message m)
        {
            if (layoutWindowSize.IsEmpty || WindowState != FormWindowState.Normal) return;

            int cxOffset = 2 * IntPtr.Size + 8;   // WINDOWPOS: hwnd, hwndInsertAfter, x, y, cx, cy, flags
            int flags = Marshal.ReadInt32(m.LParam, cxOffset + 8);
            if ((flags & 0x0001) != 0) return;   // SWP_NOSIZE

            const int Rounding = 2;
            int cy = Marshal.ReadInt32(m.LParam, cxOffset + 4);
            if (System.Math.Abs(Marshal.ReadInt32(m.LParam, cxOffset) - layoutWindowSize.Width) <= Rounding &&
                System.Math.Abs(cy - (layoutWindowSize.Height - CustomTitleBar.BarHeight)) <= Rounding)
                Marshal.WriteInt32(m.LParam, cxOffset + 4, cy + CustomTitleBar.BarHeight);
        }

        private Size layoutWindowSize;

        // A minimized window loses its contents: restored, it would show empty until repainted. Cloaked (hidden, still
        // painted) from the restore's first move, whatever restores it, until everything is painted.
        private void HideUntilPainted()
        {
            if (!minimized || IsIconic(Handle)) return;

            minimized = false;
            CustomFrame.SetCloaked(this, true);
            BeginInvoke((Action)(() =>
            {
                // After the restore and WinForms' handling of it
                RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_UPDATENOW | RDW_ALLCHILDREN | RDW_FRAME);
                CustomFrame.SetCloaked(this, false);
            }));
        }

        private bool minimized;

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hWnd, IntPtr rect, IntPtr region, int flags);

        private const int RDW_INVALIDATE = 0x0001;
        private const int RDW_ALLCHILDREN = 0x0080;
        private const int RDW_UPDATENOW = 0x0100;
        private const int RDW_FRAME = 0x0400;

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (appMenu != null && appMenu.ProcessShortcut(keyData))
                return true;

            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0046)   // WM_WINDOWPOSCHANGING
            {
                KeepLayoutHeight(ref m);
                HideUntilPainted();
            }
            else if (m.Msg == 0x0005)   // WM_SIZE
                minimized = m.WParam == (IntPtr)1;   // SIZE_MINIMIZED

            if (edgeResize != null && edgeResize.HandleMessage(ref m))
                return;

            if (titleBar != null && titleBar.HandleMessage(ref m, base.WndProc))
                return;

            base.WndProc(ref m);
        }

        private void LoadActiveLayout()
        {
            Layout layout;
            try
            {
                layout = PreloadLayout(LocalSettings.ActiveLayout);
            }
            catch (GSTHDException ex)
            {
                ShowWithoutLayout();
                if (!(ex is NoLayoutException)) ShowErrorMessage(ex);
                return;
            }

            ActiveLayout = layout;
            PostloadLayout();
            ShowLoadWarnings();
        }

        // Otherwise set up by PostloadLayout: the bar and its menu must be usable to load a layout
        private void ShowWithoutLayout()
        {
            layoutWindowSize = new Size(Dpi.Px(354), Dpi.Px(611));
            Size = layoutWindowSize;
            SetLocation();
            titleBar.ApplyTheme(BackColor);

            noLayoutPage?.Dispose();
            noLayoutPage = new NoLayoutPage(BackColor) { ShowLoadHint = AppMenu.HasLocalLayouts() };
            noLayoutPage.DownloadClicked += (s, e) => appMenu?.OpenDownload();
            noLayoutPage.ImportClicked += (s, e) => appMenu?.OpenImport();
            Controls.Add(noLayoutPage);
        }

        /// <param name="fromSomeoneElse">Downloaded or imported: fonts it names that are not installed are reported.</param>
        public void LoadLayout(string layoutPath, bool fromSomeoneElse = false)
        {
            LoadLayout(layoutPath, layoutPath, null, fromSomeoneElse);
        }

        /// <summary>
        /// Copied into Layouts, replacing a file of the same name if the user agrees, then loaded. Checked first: an
        /// invalid file is not copied.
        /// </summary>
        public void ImportLayout(string sourcePath)
        {
            string fileName = Path.GetFileName(sourcePath);
            // Names are compared ignoring case (s10.json replaces S10.json): the existing file's name, as shown
            string existing = Directory.Exists(AppMenu.LayoutsFolder)
                ? Directory.GetFiles(AppMenu.LayoutsFolder, fileName).Select(Path.GetFileName)
                    .FirstOrDefault(name => string.Equals(name, fileName, StringComparison.OrdinalIgnoreCase))
                : null;
            if (existing != null) fileName = existing;
            string destination = AppMenu.LayoutsFolder + "/" + fileName;

            if (string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
            {
                LoadLayout(destination, true);
                return;
            }
            if (File.Exists(destination) &&
                !Dialogs.Ask(this, $"{fileName} already exists in Layouts. Replace it?", "Import Layout"))
                return;

            LoadLayout(sourcePath, destination, () =>
            {
                Directory.CreateDirectory(AppMenu.LayoutsFolder);
                File.Copy(sourcePath, destination, true);
            }, true);
        }

        // readFrom: the file to load; activePath: saved as ActiveLayout. beforeShow: after the layout is checked, before
        // it replaces the current one (cancels the load if it fails).
        private void LoadLayout(string readFrom, string activePath, Action beforeShow, bool fromSomeoneElse)
        {
            Layout layout;
            try
            {
                layout = PreloadLayout(readFrom);
                // the layout resolved: its templates and their Default sections included
                if (fromSomeoneElse) LoadWarnings.CheckFonts(layout.Json);
            }
            catch (GSTHDException ex)
            {
                // keeps the previous layout
                ShowErrorMessage(ex);
                return;
            }

            try
            {
                beforeShow?.Invoke();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                layout.Dispose();
                LoadWarnings.Discard();
                Dialogs.Show(this, $"Could not copy the layout into Layouts.\n\n{ex.Message}", Config.ErrorMessageTitlePrefix, MessageBoxIcon.None);
                return;
            }

            var oldLayout = ActiveLayout;
            Controls.Clear();
            ActiveLayout = layout;
            oldLayout?.Dispose();

            LocalSettings.ActiveLayout = activePath;
            JsonIO.Write(LocalSettings, LocalSettings.LocalSettingsFileName);
            PostloadLayout();
            ShowLoadWarnings();
            CheckLayoutUpdate();
        }

        /// <param name="marks">The user's marks (Layout.SaveState) to put back, if the layout loads.</param>
        public void ReloadActiveLayout(Dictionary<string, object> marks = null)
        {
            Layout layout;
            try
            {
                layout = PreloadLayout(LocalSettings.ActiveLayout);
            }
            catch (GSTHDException ex)
            {
                // The settings were reloaded: the previous layout is not kept, as at startup
                RemoveLayout();
                ShowWithoutLayout();
                ShowOutdatedLayout(null);
                if (!(ex is NoLayoutException)) ShowErrorMessage(ex);
                return;
            }

            var oldLayout = ActiveLayout;
            Controls.Clear();
            ActiveLayout = layout;
            oldLayout?.Dispose();
            PostloadLayout();
            if (marks == null)
            {
                ShowLoadWarnings();
                CheckLayoutUpdate();
            }
            else
            {
                ActiveLayout.RestoreState(marks);
                // Same layout, other scale (Scale…, each drag of the edges): its warnings were shown when it was loaded
                LoadWarnings.Discard();
            }
        }

        private void RemoveLayout()
        {
            if (ActiveLayout == null) return;

            edgeResize.Detach();
            Controls.Clear();
            ActiveLayout.Dispose();
            ActiveLayout = null;

            var background = BackgroundImage;
            BackgroundImage = null;
            background?.Dispose();
        }

        private const string PlacesFile = "oot_places.json";

        // Without it, the WotH/Barren panels have no suggestions
        private void LoadPlaces(List<string> problems)
        {
            ListPlacesWithTag.Clear();
            try
            {
                foreach (var property in JObject.Parse(File.ReadAllText(PlacesFile)))
                    ListPlacesWithTag.Add(property.Key, property.Value.ToString());
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonReaderException)
            {
                ListPlacesWithTag.Clear();
                string problem = ex is FileNotFoundException ? "File not found" : "Invalid file";
                problems.Add($"{problem}: {PlacesFile}\nThe WotH and Barren panels won't suggest places.");
            }
        }

        // Missing: created. Not valid JSON: the defaults. A wrong value: that value's default. Saved over at the next
        // change of layout or setting.
        private static LocalSettings ReadLocalSettings(List<string> problems)
        {
            string file = LocalSettings.LocalSettingsFileName;
            if (!File.Exists(file))
                return JsonIO.Read<LocalSettings>(file);

            JToken json;
            try
            {
                json = JToken.Parse(File.ReadAllText(file));
            }
            catch (JsonReaderException ex)
            {
                string line = ex.LineNumber > 0 ? $" (line {ex.LineNumber})" : "";
                problems.Add($"Invalid file: {file}{line}\nDefault settings are used.");
                return new LocalSettings();
            }

            var serializer = JsonSerializer.CreateDefault();
            serializer.Error += (sender, e) =>
            {
                string path = e.ErrorContext.Path;
                JToken value = string.IsNullOrEmpty(path) ? null : json.SelectToken(path);
                problems.Add(value == null
                    ? $"Invalid file: {file}\nDefault settings are used."
                    : $"{file}: invalid {path} ({value.ToString(Formatting.None)})\nThe default value is used.");
                e.ErrorContext.Handled = true;
            };
            return json.ToObject<LocalSettings>(serializer) ?? new LocalSettings();
        }

        private string FixLayoutPath(string layoutPath)
        {
            if (string.IsNullOrWhiteSpace(layoutPath))
                throw new NoLayoutException();

            if (File.Exists(layoutPath))
            {
                return layoutPath;
            }

            var fixedPath = $@"Layouts\{layoutPath}.json";
            if (File.Exists(fixedPath))
            {
                return fixedPath;
            }
            else throw new LayoutNotFoundException(layoutPath);
        }

        /// <summary>Missing images are collected for ShowLoadWarnings; fatal errors throw.</summary>
        /// <param name="sometimesHints">Filled with the layout's list; by default the one of the layout shown.</param>
        private Layout PreloadLayout(string layoutPath, string shownPath = null, Func<string, string> readTemplate = null,
            int? scale = null, SortedSet<string> sometimesHints = null)
        {
            LoadWarnings.Begin();
            Layout layout = null;
            try
            {
                var path = FixLayoutPath(layoutPath);

                layout = new Layout(path, scale ?? LocalSettings.Scale, shownPath, readTemplate);
                LoadWarnings.CheckImages(JObject.FromObject(LocalSettings));
                layout.LoadContents(ActiveSettings, sometimesHints ?? ListSometimesHintsSuggestions, ListPlacesWithTag);
                return layout;
            }
            catch
            {
                layout?.Dispose();
                LoadWarnings.Discard();
                RestoreLayoutSettings();
                throw;
            }
        }

        // LoadContents gave the settings the preloaded layout's: back to those of the layout shown
        private void RestoreLayoutSettings()
        {
            if (ActiveLayout != null)
                ActiveSettings.SetLayoutSettings(ActiveLayout.Settings);
        }

        /// <summary>Loaded from a temporary copy, then dropped: the problem, or null if valid.</summary>
        /// <param name="shownPath">In messages.</param>
        /// <param name="readTemplate">Templates not written yet (downloaded), the files of the GSTHD folder otherwise.</param>
        internal GSTHDException CheckLayout(byte[] layout, string shownPath, Func<string, string> readTemplate = null)
        {
            string temp = Path.Combine(Path.GetTempPath(), "GSTHD-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllBytes(temp, layout);
                PreloadLayout(temp, shownPath, readTemplate, sometimesHints: new SortedSet<string>()).Dispose();
                LoadWarnings.Discard();
                RestoreLayoutSettings();
                return null;
            }
            catch (GSTHDException ex)
            {
                return ex;
            }
            finally
            {
                File.Delete(temp);
            }
        }

        /// <summary>The layout as the window shows it, at the largest scale (up to 100 %) fitting in area; null if invalid.</summary>
        /// <param name="visible">Its part shown in the window (the layout includes the margins of a former frame).</param>
        internal Layout LoadPreview(byte[] layout, string shownPath, Func<string, string> readTemplate, Size area, out Size visible)
        {
            visible = Size.Empty;
            string temp = Path.Combine(Path.GetTempPath(), "GSTHD-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllBytes(temp, layout);
                int scale;
                // Its size only (the elements are not created)
                using (var probe = new Layout(temp, 100, shownPath, readTemplate))
                {
                    Size full = VisibleSize(probe.SizeAt(1), 1);
                    double fit = System.Math.Min((double)area.Width / full.Width, (double)area.Height / full.Height);
                    scale = System.Math.Max(GSTHD.Layout.MinScale, System.Math.Min(100, (int)(fit * 100)));
                }

                var preview = PreloadLayout(temp, shownPath, readTemplate, scale, new SortedSet<string>());
                LoadWarnings.Discard();
                RestoreLayoutSettings();

                visible = VisibleSize(preview.Size, preview.UserScale);
                preview.BackColor = preview.Settings.BackgroundColor ?? DefaultBackground;
                if (preview.Settings.BackgroundImage != null)
                {
                    // Docked to the window's width, as in the window
                    var background = ScaledBackground(preview.Settings.BackgroundImage, new Size(visible.Width, preview.Height));
                    preview.BackgroundImageLayout = ImageLayout.None;
                    preview.BackgroundImage = background;
                    preview.Disposed += (s, e) => background.Dispose();
                }
                return preview;
            }
            catch (GSTHDException)
            {
                return null;
            }
            finally
            {
                File.Delete(temp);
            }
        }

        // Layout sizes include the margins of a native frame, which the window does not have
        private static Size VisibleSize(Size layout, double userScale)
        {
            double s = userScale * Dpi.Scale;
            return new Size(layout.Width - (int)System.Math.Round(LayoutChromeWidth * s),
                layout.Height - (int)System.Math.Round(LayoutChromeHeight * s));
        }

        private void ShowLoadWarnings()
        {
            // After the layout is shown, so the user sees what is missing
            BeginInvoke((Action)(() => LoadWarnings.End(this)));
        }

        private void SetSize()
        {
            layoutWindowSize = WindowSizeAt(ActiveLayout.UserScale);
            Size = layoutWindowSize;
        }

        /// <param name="userScale">1 = 100 %.</param>
        private Size WindowSizeAt(double userScale)
        {
            Size visible = VisibleSize(ActiveLayout.SizeAt(userScale), userScale);
            return new Size(visible.Width, CustomTitleBar.BarHeight + visible.Height);
        }

        private bool IsOnScreen(Point location, Size size)
        {
            Rectangle rect = new Rectangle(location, size);
            return Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(rect));
        }

        private void SetLocation()
        {
            Point savedLocation = Properties.Settings.Default.WindowLocation;
            if (savedLocation != Point.Empty && IsOnScreen(savedLocation, this.Size))
            {
                this.Location = savedLocation;
            }
        }

        private void SetBackColor()
        {
            if (ActiveLayout.Settings.BackgroundColor.HasValue)
                BackColor = ActiveLayout.Settings.BackgroundColor.Value;
            ActiveLayout.BackColor = BackColor;

            titleBar.ApplyTheme(BackColor);
            CustomFrame.ApplyTheme(this, BackColor);
            NativeMenuTheme.Apply(BackColor.GetBrightness() < 0.5f);
            appMenu?.SetRenderer();
        }

        private void SetBackImage()
        {
            var oldBackground = BackgroundImage;

            if (ActiveLayout.Settings.BackgroundImage != null)
            {
                PerformLayout();
                var scaled = ScaledBackground(ActiveLayout.Settings.BackgroundImage, ActiveLayout.ClientSize);
                BackgroundImage = scaled;
                ActiveLayout.BackgroundImageLayout = ImageLayout.None;
                ActiveLayout.BackgroundImage = scaled;
            }
            else
            {
                BackgroundImage = null;
            }

            if (oldBackground != null && oldBackground != BackgroundImage)
            {
                oldBackground.Dispose();
            }
        }

        private static Bitmap ScaledBackground(string image, Size size)
        {
            var scaled = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(scaled))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(ImageCache.Get(image), new Rectangle(Point.Empty, size));
            }
            return scaled;
        }

        private void PostloadLayout()
        {
            if (noLayoutPage != null)
            {
                // Later: its button may still be handling the click that loaded the layout
                var page = noLayoutPage;
                noLayoutPage = null;
                Controls.Remove(page);
                BeginInvoke((Action)page.Dispose);
            }
            ActiveLayout.Dock = DockStyle.Top;
            SetSize();
            SetLocation();
            SetBackColor();

            ActiveSettings.SetLayoutSettings(ActiveLayout.Settings);

            edgeResize.Attach((int)System.Math.Round(ActiveLayout.UserScale * 100));
            Controls.Add(ActiveLayout);
            SetBackImage();
        }

        public void UpdateSettings()
        {
            ActiveLayout?.UpdateFromSettings();
            edgeResize.UpdateFrame();
        }

        /// <summary>
        /// Saved in settings.json, then the layout is loaded again at that scale, where the window is, with the user's
        /// marks.
        /// </summary>
        public void SetScale(int percent)
        {
            LocalSettings.Scale = GSTHD.Layout.ClampScale(percent);
            JsonIO.Write(LocalSettings, LocalSettings.LocalSettingsFileName);
            if (ActiveLayout == null) return;

            // Otherwise SetLocation puts it back where it was when the application last closed
            if (WindowState == FormWindowState.Normal)
                Properties.Settings.Default.WindowLocation = Location;
            Rectangle work = EdgeResize.WorkAreaOf(Bounds);
            bool onScreen = work.Contains(Bounds);
            ReloadActiveLayout(ActiveLayout.SaveState());

            if (onScreen && WindowState == FormWindowState.Normal && !work.Contains(Bounds)
                && Width <= work.Width && Height <= work.Height)
            {
                Location = new Point(System.Math.Min(Left, work.Right - Width), System.Math.Min(Top, work.Bottom - Height));
                Properties.Settings.Default.WindowLocation = Location;
            }
        }

        /// <summary>The largest scale (%) at which the window fits on its screen (Windows limits a window's height to it).</summary>
        internal int SmallestScale() => ActiveLayout == null ? EdgeResize.MinDragScale : edgeResize.SmallestScale();

        internal int MaxScaleOnScreen()
        {
            if (ActiveLayout == null) return GSTHD.Layout.MaxScale;
            Size work = EdgeResize.WorkAreaOf(Bounds).Size;
            int max = GSTHD.Layout.MaxScale;
            while (max > GSTHD.Layout.MinScale)
            {
                Size size = WindowSizeAt(max / 100.0);
                if (size.Width <= work.Width && size.Height <= work.Height) break;
                max--;
            }
            return max;
        }

        public void Reload()
        {
            LoadSettings();
            appMenu.ReadSettings();
            ReloadActiveLayout();
            Process.GetCurrentProcess().Refresh();
        }

        public void ShowErrorMessage(GSTHDException ex)
        {
            Dialogs.Show(null, ex.Message, $"{Config.ErrorMessageTitlePrefix}: {ex.Title}", MessageBoxIcon.None);
        }
    }

    public class NoLayoutException : GSTHDException
    {
        public NoLayoutException()
            : base("No Layout", "Choose a layout with Menu → Layouts") { }
    }

    public class LayoutNotFoundException : GSTHDException
    {
        public LayoutNotFoundException(string layoutPath)
            : base("Layout Not Found", $"Layout not found: {layoutPath}\n\nChoose another one with Menu → Layouts") { }
    }
}
