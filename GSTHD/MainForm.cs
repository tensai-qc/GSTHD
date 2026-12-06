using GSTHD.Util;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace GSTHD
{
    public partial class MainForm : Form
    {
        readonly Dictionary<string, string> ListPlacesWithTag = new Dictionary<string, string>();
        readonly SortedSet<string> ListPlaces = new SortedSet<string>();
        readonly SortedSet<string> ListSometimesHintsSuggestions = new SortedSet<string>();

        AppMenu appMenu;
        public LocalSettings LocalSettings { get; private set; }
        Layout ActiveLayout;
        internal Layout CurrentLayout => ActiveLayout;   // for the tests (GSTHD.Tests)
        Settings ActiveSettings;
        CustomTitleBar titleBar;

        private const int LayoutChromeWidth = 20;
        private const int LayoutChromeHeight = 43;

        public MainForm()
        {
            InitializeComponent();

            // Before the handle exists: Windows computes the client area (without the bar) when creating it
            titleBar = new CustomTitleBar(this);

            // "Gossip Stones Tracker HD v0.9" -> "GSTHD v0.9" when the window is too narrow for the full title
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
            LocalSettings = LoadLocalSettings();
            ActiveSettings = new Settings(LocalSettings);
        }

        private void LoadMenu()
        {
            appMenu = new AppMenu(this);
            appMenu.SetRenderer();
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

                // No WS_MAXIMIZEBOX: the layout sets the window's size, so no maximizing (system menu, double
                // click on the title bar, Win+Up), consistent with the title bar's disabled Maximize button.
                // Same bit as WS_TABSTOP, which WinForms sets (MaximizeBox = false does not clear it here).
                cp.Style &= ~0x00010000;
                return cp;
            }
        }

        // WinForms restores a minimized window to its size minus the title bar (Form.RestoreWindowBoundsIfNecessary
        // converts a size it takes for the client area's, ignoring our non-client bar): the window lost the bar's
        // height at each restore. Too late in OnResize (the restore's own move ends last): fixed in WM_WINDOWPOSCHANGING,
        // only for this exact size (a size limited by Windows, larger than the screen, is left alone).
        private void KeepLayoutHeight(ref Message m)
        {
            if (layoutWindowSize.IsEmpty || WindowState != FormWindowState.Normal) return;

            int cxOffset = 2 * IntPtr.Size + 8;   // WINDOWPOS: hwnd, hwndInsertAfter, x, y, cx, cy, flags
            int flags = Marshal.ReadInt32(m.LParam, cxOffset + 8);
            if ((flags & 0x0001) != 0) return;   // SWP_NOSIZE

            if (Marshal.ReadInt32(m.LParam, cxOffset) == layoutWindowSize.Width &&
                Marshal.ReadInt32(m.LParam, cxOffset + 4) == layoutWindowSize.Height - CustomTitleBar.BarHeight)
                Marshal.WriteInt32(m.LParam, cxOffset + 4, layoutWindowSize.Height);
        }

        private Size layoutWindowSize;   // window size set by SetSize for the active layout

        // Minimized, the window is shrunk to a small caption and loses what it showed: restored, it appeared empty
        // (black, then the background) until the layout was painted again, a flash. Kept hidden from the screen
        // (cloaked, still painted) from the restore's first move until everything is painted. Whatever restores
        // the window (taskbar, Alt+Tab, system menu): the restore's moves are the first ones not minimized.
        private void HideUntilPainted()
        {
            if (!minimized || IsIconic(Handle)) return;

            minimized = false;
            CustomFrame.SetCloaked(this, true);
            BeginInvoke((Action)(() =>
            {
                // After the restore (and WinForms' own handling of it): paint the window and its controls now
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
            catch (GSTHDException ex) when (
                ex is FilesNotFoundException ||
                ex is InvalidLayoutFileException)
            {
                // do nothing, application will open in an empty no-layout state
                ShowErrorMessage(ex);
                return;
            }

            ActiveLayout = layout;
            PostloadLayout();
            ShowLoadWarnings();
        }

        public void LoadLayout(string layoutPath)
        {
            Layout layout;
            try
            {
                layout = PreloadLayout(layoutPath);
            }
            catch (GSTHDException ex) when (
                ex is FilesNotFoundException ||
                ex is InvalidLayoutFileException)
            {
                // do nothing, stay on previous layout state
                ShowErrorMessage(ex);
                return;
            }

            var oldLayout = ActiveLayout;
            Controls.Clear();
            ActiveLayout = layout;
            oldLayout?.Dispose();

            LocalSettings.ActiveLayout = layoutPath;
            JsonIO.Write(LocalSettings, LocalSettings.LocalSettingsFileName);
            PostloadLayout();
            ShowLoadWarnings();
        }

        public void ReloadActiveLayout()
        {
            Layout layout;
            try
            {
                layout = PreloadLayout(LocalSettings.ActiveLayout);
            }
            catch (GSTHDException ex) when (
                ex is FilesNotFoundException ||
                ex is InvalidLayoutFileException)
            {
                // do nothing, stay on previous layout state
                ShowErrorMessage(ex);
                return;
            }

            var oldLayout = ActiveLayout;
            Controls.Clear();
            ActiveLayout = layout;
            oldLayout?.Dispose();
            PostloadLayout();
            ShowLoadWarnings();
        }

        private LocalSettings LoadLocalSettings()
        {
            ListPlaces.Clear();
            ListPlaces.Add("");
            ListPlacesWithTag.Clear();
            JObject json_places = JObject.Parse(File.ReadAllText(@"oot_places.json"));
            foreach (var property in json_places)
            {
                ListPlaces.Add(property.Key.ToString());
                ListPlacesWithTag.Add(property.Key, property.Value.ToString());
            }

            // Sometimes hints (layout's file or sometimes_hints.json): read with each layout, see Layout.LoadSometimesHints
            return JsonIO.Read<LocalSettings>(LocalSettings.LocalSettingsFileName);
        }

        private string FixLayoutPath(string layoutPath)
        {
            if (File.Exists(layoutPath))
            {
                return layoutPath;
            }

            var fixedPath = $@"Layouts\{layoutPath}.json";
            if (File.Exists(fixedPath))
            {
                return fixedPath;
            }
            else throw new FilesNotFoundException(layoutPath, fixedPath);
        }

        /// <summary>
        /// Loads the layout; missing images are collected (LoadWarnings) and
        /// shown by ShowLoadWarnings once the layout is displayed. Fatal errors throw.
        /// </summary>
        private Layout PreloadLayout(string layoutPath)
        {
            LoadWarnings.Begin();
            try
            {
                var path = FixLayoutPath(layoutPath);

                var layout = new Layout(path);
                LoadWarnings.CheckImages(JObject.FromObject(LocalSettings));
                layout.LoadContents(ActiveSettings, ListSometimesHintsSuggestions, ListPlacesWithTag);
                return layout;
            }
            catch
            {
                LoadWarnings.Discard();
                throw;
            }
        }

        private void ShowLoadWarnings()
        {
            // After the layout is shown, so the user sees what is missing
            BeginInvoke((Action)(() => LoadWarnings.End(this)));
        }

        private void SetSize()
        {
            double s = ActiveLayout.ScaleFactor;

            // Layout sizes include the margins of the old native frame: remove them to get the visible part...
            int visibleWidth = ActiveLayout.Size.Width - (int)System.Math.Round(LayoutChromeWidth * s);
            int visibleHeight = ActiveLayout.Size.Height - (int)System.Math.Round(LayoutChromeHeight * s);

            // ...and the window has no native frame anymore: its size is the client area plus the title strip.
            layoutWindowSize = new Size(visibleWidth, CustomTitleBar.BarHeight + visibleHeight);
            Size = layoutWindowSize;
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
                var size = ActiveLayout.ClientSize;

                var src = ImageCache.Get(ActiveLayout.Settings.BackgroundImage);

                var scaled = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(scaled))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(src, new Rectangle(Point.Empty, size));
                }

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

        private void PostloadLayout()
        {
            ActiveLayout.Dock = DockStyle.Top;
            SetSize();
            SetLocation();
            SetBackColor();

            ActiveSettings.SetLayoutSettings(ActiveLayout.Settings);

            Controls.Add(ActiveLayout);
            SetBackImage();
        }

        public void UpdateSettings()
        {
            ActiveSettings.Update();
            ActiveLayout.UpdateFromSettings();
        }

        public void Reload()
        {
            ActiveLayout.BackgroundImage = null;
            ControlExtensions.ClearAndDispose(ActiveLayout);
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

    public class FilesNotFoundException : GSTHDException
    {
        private static string GetMessage(string[] filePaths)
        {
            if (filePaths.Length == 0)
                return GenericMessage;

            var sb = new StringBuilder();
            foreach (var filePath in filePaths)
            {
                sb.Append($"File \"{filePath}\" not found. ");
            }

            return sb.ToString();
        }

        private static readonly string GenericMessage = $"File(s) not found.";

        public FilesNotFoundException(params string[] fileNames)
            : base(Config.LayoutFileExceptionTitle, GetMessage(fileNames)) { }
        public FilesNotFoundException(string[] fileNames, Exception inner)
            : base(Config.LayoutFileExceptionTitle, GetMessage(fileNames), inner) { }
    }
}
