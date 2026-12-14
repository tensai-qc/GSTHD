using GSTHD.Util;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>Opened from the title bar's menu button.</summary>
    public class AppMenu
    {
        private struct MenuItems
        {
            public ToolStripMenuItem LoadLayout;
            public ToolStripMenuItem Settings;
            public ToolStripMenuItem Scale;
            public ToolStripMenuItem ResizeByEdges;
            public ToolStripMenuItem Reload;

            // Scroll Wheel
            public ToolStripMenuItem InvertScrollWheel;
            public ToolStripMenuItem Wraparound;

            // Drag & Drop
            public ToolStripMenuItem DragButton;
            public ToolStripMenuItem AutocheckDragButton;

            // Song Markers
            public ToolStripMenuItem MoveLocation;
            public ToolStripMenuItem Behaviour;

            // WotH
            public ToolStripMenuItem EnableLastWoth;
            public ToolStripMenuItem LastWothColor;
            public ToolStripMenuItem EnableDuplicateWoth;

            // Barren
            public ToolStripMenuItem EnableBarrenColors;
        }

        private readonly Dictionary<Settings.DragButtonOption, string> DragButtonNames = new Dictionary<Settings.DragButtonOption, string>
        {
            { Settings.DragButtonOption.None, "None" },
            { Settings.DragButtonOption.Left, "Left Click" },
            { Settings.DragButtonOption.Middle, "Middle Click" },
            { Settings.DragButtonOption.Right, "Right Click" },
            { Settings.DragButtonOption.LeftAndRight, "Left + Right Click" },
        };

        private readonly Dictionary<Settings.SongMarkerBehaviourOption, string> SongMarkerBehaviourNames = new Dictionary<Settings.SongMarkerBehaviourOption, string>
        {
            { Settings.SongMarkerBehaviourOption.None, "None" },
            { Settings.SongMarkerBehaviourOption.CheckOnly, "Click to Check" },
            { Settings.SongMarkerBehaviourOption.DropOnly, "Drop Items/Songs onto" },
            { Settings.SongMarkerBehaviourOption.DragAndDrop, "Full Drag && Drop" },
            { Settings.SongMarkerBehaviourOption.DropAndCheck, "Drop Items/Songs onto, Click to Check" },
            { Settings.SongMarkerBehaviourOption.Full, "Full Drag && Drop, Click to Check" },
        };

        readonly MainForm Form;
        readonly ContextMenuStrip PopupMenu;
        MenuItems Items;
        Dictionary<Settings.DragButtonOption, ToolStripMenuItem> DragButtonOptions;
        Dictionary<Settings.DragButtonOption, ToolStripMenuItem> AutocheckDragButtonOptions;
        Dictionary<Settings.SongMarkerBehaviourOption, ToolStripMenuItem> SongMarkerBehaviourOptions;
        Dictionary<KnownColor, ToolStripMenuItem> LastWothColorOptions;

        // Relative: the current directory is the executable's (Program.Main)
        internal const string LayoutsFolder = "Layouts";

        // Not kept: Reload replaces the form's settings
        LocalSettings LocalSettings => Form.LocalSettings;

        public AppMenu(MainForm form)
        {
            Form = form;

            MakeMenu();

            PopupMenu = new ContextMenuStrip();
            Version version = typeof(AppMenu).Assembly.GetName().Version;
            PopupMenu.Items.AddRange(new ToolStripItem[]
            {
                Items.LoadLayout, Items.Settings, Items.Reload,
                new ToolStripSeparator(),
                new ToolStripMenuItem($"Version {version.Major}.{version.Minor}.{version.Build}") { Enabled = false },
            });

            ReadSettings();
        }

        private void MakeMenu()
        {
            Items = new MenuItems();

            Items.LoadLayout = new ToolStripMenuItem("Layouts");
            // Filled now so that the item has a submenu (and DropDownOpening fires), again at each opening for
            // layouts added meanwhile
            FillLayoutList();
            Items.LoadLayout.DropDownOpening += (s, e) => FillLayoutList();

            Items.Reload = new ToolStripMenuItem("Reload", null, new EventHandler(Menu_Reload))
            {
                ShortcutKeys = Keys.Control | Keys.R,
                ShowShortcutKeys = true,
            };

            var optionMenu = new ToolStripMenuItem("Settings");
            Items.Settings = optionMenu;
            {
                var sizeSubMenu = new ToolStripMenuItem("Size");
                {
                    Items.Scale = new ToolStripMenuItem("Scale…", null, Menu_Scale);
                    sizeSubMenu.DropDownItems.Add(Items.Scale);

                    Items.ResizeByEdges = new ToolStripMenuItem("Resizable Window", null, Menu_ToggleResizeByEdges)
                    {
                        CheckOnClick = true,
                    };
                    sizeSubMenu.DropDownItems.Add(Items.ResizeByEdges);
                }
                optionMenu.DropDownItems.Add(sizeSubMenu);

                var scrollWheelSubMenu = new ToolStripMenuItem("Scroll Wheel");
                {
                    Items.InvertScrollWheel = new ToolStripMenuItem("Invert Scroll Wheel", null, new EventHandler(Menu_ToggleInvertScrollWheel))
                    {
                        CheckOnClick = true,
                    };
                    scrollWheelSubMenu.DropDownItems.Add(Items.InvertScrollWheel);

                    Items.Wraparound = new ToolStripMenuItem("Wraparound Dungeon Names", null, new EventHandler(Menu_ToggleWraparound))
                    {
                        CheckOnClick = true,
                    };
                    scrollWheelSubMenu.DropDownItems.Add(Items.Wraparound);
                }
                optionMenu.DropDownItems.Add(scrollWheelSubMenu);

                var dragDropSubMenu = new ToolStripMenuItem("Drag && Drop");
                {
                    DragButtonOptions = new Dictionary<Settings.DragButtonOption, ToolStripMenuItem>();
                    AutocheckDragButtonOptions = new Dictionary<Settings.DragButtonOption, ToolStripMenuItem>();

                    foreach (var button in DragButtonNames)
                    {
                        DragButtonOptions.Add(button.Key, new ToolStripMenuItem(button.Value, null, new EventHandler(Menu_SetDragButton)));
                        AutocheckDragButtonOptions.Add(button.Key, new ToolStripMenuItem(button.Value, null, new EventHandler(Menu_SetAutocheckDragButton)));
                    }

                    Items.DragButton = new ToolStripMenuItem("Drag Button", null, DragButtonOptions.Values.ToArray());
                    dragDropSubMenu.DropDownItems.Add(Items.DragButton);

                    Items.AutocheckDragButton = new ToolStripMenuItem("Autocheck Drag Button", null, AutocheckDragButtonOptions.Values.ToArray());
                    dragDropSubMenu.DropDownItems.Add(Items.AutocheckDragButton);
                }
                optionMenu.DropDownItems.Add(dragDropSubMenu);

                var songMarkersSubMenu = new ToolStripMenuItem("Song Markers");
                {
                    Items.MoveLocation = new ToolStripMenuItem("Move Location to Song", null, new EventHandler(Menu_ToggleMoveLocation))
                    {
                        CheckOnClick = true,
                    };
                    songMarkersSubMenu.DropDownItems.Add(Items.MoveLocation);

                    SongMarkerBehaviourOptions = new Dictionary<Settings.SongMarkerBehaviourOption, ToolStripMenuItem>();

                    foreach (var behaviour in SongMarkerBehaviourNames)
                    {
                        SongMarkerBehaviourOptions.Add(behaviour.Key, new ToolStripMenuItem(behaviour.Value, null, new EventHandler(Menu_SetSongMarkerBehaviour)));
                    }

                    Items.Behaviour = new ToolStripMenuItem("Default Song Marker Behaviour", null, SongMarkerBehaviourOptions.Values.ToArray());
                    songMarkersSubMenu.DropDownItems.Add(Items.Behaviour);
                }
                optionMenu.DropDownItems.Add(songMarkersSubMenu);

                ToolStripMenuItem wothSubMenu = new ToolStripMenuItem("WotH");
                {
                    Items.EnableLastWoth = new ToolStripMenuItem("Enable Last WotH", null, new EventHandler(Menu_ToggleEnableLastWotH))
                    {
                        CheckOnClick = true,
                    };
                    wothSubMenu.DropDownItems.Add(Items.EnableLastWoth);


                    LastWothColorOptions = new Dictionary<KnownColor, ToolStripMenuItem>();

                    var firstColorId = 28;
                    var lastColorId = 167;

                    for (int i = firstColorId; i <= lastColorId; i++)
                    {
                        var color = (KnownColor)i;
                        LastWothColorOptions.Add(color, new ToolStripMenuItem(color.ToString(), null, new EventHandler(Menu_SetLastWothColor)));
                        i++;
                    }

                    Items.LastWothColor = new ToolStripMenuItem("Last WotH Color", null, LastWothColorOptions.Values.ToArray());
                    wothSubMenu.DropDownItems.Add(Items.LastWothColor);

                    Items.EnableDuplicateWoth = new ToolStripMenuItem("Allow Duplicate WotH Entries", null, new EventHandler(Menu_ToggleEnableDuplicateWotH))
                    {
                        CheckOnClick = true,
                    };
                    wothSubMenu.DropDownItems.Add(Items.EnableDuplicateWoth);
                }
                optionMenu.DropDownItems.Add(wothSubMenu);

                ToolStripMenuItem barrenSubMenu = new ToolStripMenuItem("Barren");
                {
                    Items.EnableBarrenColors = new ToolStripMenuItem("Enable Barren Colors", null, new EventHandler(Menu_ToggleEnableBarrenColors))
                    {
                        CheckOnClick = true,
                    };
                    barrenSubMenu.DropDownItems.Add(Items.EnableBarrenColors);
                }
                optionMenu.DropDownItems.Add(barrenSubMenu);
            }
        }

        /// <summary>Sets the check marks from the settings (again after Reload, which reads them from disk).</summary>
        public void ReadSettings()
        {
            Items.ResizeByEdges.Checked = LocalSettings.ResizeByEdges;
            Items.InvertScrollWheel.Checked = LocalSettings.InvertScrollWheel;
            Items.Wraparound.Checked = LocalSettings.DefaultDungeonNames.Wraparound.Value;

            CheckOnly(DragButtonOptions, LocalSettings.DragButton);
            CheckOnly(AutocheckDragButtonOptions, LocalSettings.AutocheckDragButton);

            Items.MoveLocation.Checked = LocalSettings.MoveLocationToSong;
            CheckOnly(SongMarkerBehaviourOptions, LocalSettings.SongMarkerBehaviour);

            Items.EnableDuplicateWoth.Checked = LocalSettings.EnableDuplicateWoth;
            Items.EnableLastWoth.Checked = LocalSettings.EnableLastWoth;
            CheckOnly(LastWothColorOptions, LocalSettings.LastWothColor);

            Items.EnableBarrenColors.Checked = LocalSettings.EnableBarrenColors;

            CheckActiveLayout();
        }

        private static void CheckOnly<T>(Dictionary<T, ToolStripMenuItem> options, T selected)
        {
            foreach (var option in options)
                option.Value.Checked = EqualityComparer<T>.Default.Equals(option.Key, selected);
        }

        /// <summary>Opens the menu; closed is called once it closes.</summary>
        public void ShowMenu(Point screenLocation, Action closed)
        {
            ToolStripDropDownClosedEventHandler onClosed = null;
            onClosed = (s, e) =>
            {
                PopupMenu.Closed -= onClosed;
                closed?.Invoke();
            };
            PopupMenu.Closed += onClosed;
            PopupMenu.Show(screenLocation);
        }

        /// <summary>
        /// Runs the item with this shortcut, if any. The menu is not on the form (it only shows from the menu button),
        /// so WinForms does not route shortcut keys to it: the form passes them on.
        /// </summary>
        public bool ProcessShortcut(Keys keys)
        {
            ToolStripMenuItem item = FindShortcut(PopupMenu.Items, keys);
            if (item == null) return false;

            item.PerformClick();
            return true;
        }

        private static ToolStripMenuItem FindShortcut(ToolStripItemCollection items, Keys keys)
        {
            foreach (var item in items.OfType<ToolStripMenuItem>())
            {
                if (item.Enabled && item.ShortcutKeys == keys) return item;

                var found = FindShortcut(item.DropDownItems, keys);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>Below the version: opens the release's page (the user downloads and runs the installer).</summary>
        internal void ShowUpdate(UpdateCheck.Release release)
        {
            PopupMenu.Items.Add(new ToolStripMenuItem($"Update Available: {UpdateCheck.Display(release.Version)}…", null,
                (s, e) => OpenPage(release.Page)) { ForeColor = PopupMenu.ForeColor });
        }

        private void OpenPage(string url)
        {
            try
            {
                Process.Start(url);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException)
            {
                Dialogs.Show(Form, $"Could not open {url}", Config.ErrorMessageTitlePrefix, MessageBoxIcon.None);
            }
        }

        public void SetRenderer()
        {
            MenuTheme.Apply(PopupMenu, Form.BackColor);
        }

        private void SaveSettings()
        {
            JsonIO.Write(LocalSettings, LocalSettings.LocalSettingsFileName);
            Form.UpdateSettings();
        }

        private void Menu_Scale(object sender, EventArgs e)
        {
            int max = Form.MaxScaleOnScreen();
            using (var dialog = new ScaleForm(Form.BackColor, LocalSettings.Scale, System.Math.Min(Form.SmallestScale(), max), max))
            {
                if (dialog.ShowDialog(Form) != DialogResult.OK || dialog.Percent == LocalSettings.Scale) return;
                Form.SetScale(dialog.Percent);
            }
        }

        private void Menu_Reload(object sender, EventArgs e)
        {
            Form.Reload();
        }

        // The order of Windows Explorer: numbers compared by value (s6 before s10), case ignored
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        private static extern int StrCmpLogicalW(string a, string b);

        internal static int CompareNames(string a, string b) => StrCmpLogicalW(a, b);

        private void FillLayoutList()
        {
            Items.LoadLayout.DropDownItems.Clear();

            if (!Directory.Exists(LayoutsFolder) || !AddLayouts(Items.LoadLayout, LayoutsFolder))
                Items.LoadLayout.DropDownItems.Add(new ToolStripMenuItem("No layouts found") { Enabled = false });

            Items.LoadLayout.DropDownItems.Add(new ToolStripSeparator());
            downloadItem = new ToolStripMenuItem("Download…", null, Menu_DownloadLayout) { ForeColor = Items.LoadLayout.DropDown.ForeColor };
            Items.LoadLayout.DropDownItems.Add(downloadItem);
            MenuTheme.SetDot(downloadItem, layoutUpdate);
            Items.LoadLayout.DropDownItems.Add(new ToolStripMenuItem("Import Layout File…", null, Menu_ImportLayout) { ForeColor = Items.LoadLayout.DropDown.ForeColor });

            CheckActiveLayout();
        }

        private void Menu_ImportLayout(object sender, EventArgs e) => OpenImport();

        internal void OpenImport()
        {
            string file;
            // RestoreDirectory: files are read relative to the current directory, the executable's
            using (var dialog = new OpenFileDialog { Title = "Import Layout", Filter = "Layouts (*.json)|*.json", RestoreDirectory = true })
            {
                if (dialog.ShowDialog(Form) != DialogResult.OK) return;
                file = dialog.FileName;
            }
            Form.ImportLayout(file);
            CheckActiveLayout();
        }

        private void Menu_DownloadLayout(object sender, EventArgs e) => OpenDownload();

        internal void OpenDownload()
        {
            using (var dialog = new DownloadLayoutForm(Form))
                dialog.ShowDialog(Form);
            CheckActiveLayout();
        }

        internal static bool HasLocalLayouts() =>
            Directory.Exists(LayoutsFolder) && Directory.EnumerateFiles(LayoutsFolder, "*.json", SearchOption.AllDirectories).Any();

        /// <summary>
        /// Sub-folders holding layouts become submenus, first (as in Windows Explorer). False if no layout, sub-folders
        /// included.
        /// </summary>
        /// <param name="folder">Relative to the executable, with "/": the form ActiveLayout is saved in.</param>
        private bool AddLayouts(ToolStripMenuItem menu, string folder)
        {
            var colors = menu.DropDown;   // themed (MenuTheme) once the menu is shown: its submenus are created later

            string[] folders = Directory.GetDirectories(folder);
            Array.Sort(folders, (a, b) => StrCmpLogicalW(Path.GetFileName(a), Path.GetFileName(b)));
            foreach (string sub in folders)
            {
                var subMenu = new ToolStripMenuItem(Path.GetFileName(sub).Replace("&", "&&")) { ForeColor = colors.ForeColor };
                subMenu.DropDown.ForeColor = colors.ForeColor;
                subMenu.DropDown.Renderer = colors.Renderer;
                if (AddLayouts(subMenu, folder + "/" + Path.GetFileName(sub)))
                    menu.DropDownItems.Add(subMenu);
            }

            string[] files = Directory.GetFiles(folder, "*.json");
            Array.Sort(files, (a, b) => StrCmpLogicalW(Path.GetFileName(a), Path.GetFileName(b)));
            foreach (string file in files)
            {
                string path = folder + "/" + Path.GetFileName(file);
                string name = Path.GetFileNameWithoutExtension(file).Replace("&", "&&");
                menu.DropDownItems.Add(new ToolStripMenuItem(name, null, Menu_LoadLayout) { Tag = path, ForeColor = colors.ForeColor });
            }

            return menu.DropDownItems.Count > 0;
        }

        private void CheckActiveLayout()
        {
            CheckActiveLayout(Items.LoadLayout.DropDownItems, FullPath(ActiveLayoutPath(LocalSettings.ActiveLayout)));
        }

        private bool layoutUpdate;
        private ToolStripMenuItem downloadItem;

        /// <summary>The active layout has a newer version: a dot on Layouts and on Download, where it is updated.</summary>
        internal void ShowLayoutUpdate(bool available)
        {
            layoutUpdate = available;
            MenuTheme.SetDot(Items.LoadLayout, available);
            MenuTheme.SetDot(downloadItem, available);
        }
        // Submenus leading to the active layout are checked too. True if found here.
        private static bool CheckActiveLayout(ToolStripItemCollection items, string active)
        {
            bool found = false;
            foreach (ToolStripMenuItem item in items.OfType<ToolStripMenuItem>())
            {
                if (item.Tag is string path)
                    item.Checked = string.Equals(FullPath(path), active, StringComparison.OrdinalIgnoreCase);
                else if (item.HasDropDownItems)
                    item.Checked = CheckActiveLayout(item.DropDownItems, active);
                found |= item.Checked;
            }
            return found;
        }

        // ActiveLayout can also be a bare layout name (see MainForm.FixLayoutPath)
        private static string ActiveLayoutPath(string activeLayout)
        {
            if (string.IsNullOrEmpty(activeLayout) || File.Exists(activeLayout)) return activeLayout;
            return Path.Combine(LayoutsFolder, activeLayout + ".json");
        }

        private static string FullPath(string path)
        {
            try
            {
                return string.IsNullOrEmpty(path) ? null : Path.GetFullPath(path);
            }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
        }

        private void Menu_LoadLayout(object sender, EventArgs e)
        {
            Form.LoadLayout((string)((ToolStripMenuItem)sender).Tag);
            CheckActiveLayout();
        }

        private void Menu_ToggleResizeByEdges(object sender, EventArgs e)
        {
            LocalSettings.ResizeByEdges = Items.ResizeByEdges.Checked;
            SaveSettings();
        }

        private void Menu_ToggleInvertScrollWheel(object sender, EventArgs e)
        {
            LocalSettings.InvertScrollWheel = Items.InvertScrollWheel.Checked;
            SaveSettings();
        }

        private void Menu_ToggleWraparound(object sender, EventArgs e)
        {
            LocalSettings.DefaultDungeonNames.Wraparound = Items.Wraparound.Checked;
            SaveSettings();
        }

        private void Menu_SetDragButton(object sender, EventArgs e)
        {
            LocalSettings.DragButton = Choose(DragButtonOptions, sender);
            SaveSettings();
        }

        private void Menu_SetAutocheckDragButton(object sender, EventArgs e)
        {
            LocalSettings.AutocheckDragButton = Choose(AutocheckDragButtonOptions, sender);
            SaveSettings();
        }

        private void Menu_ToggleMoveLocation(object sender, EventArgs e)
        {
            LocalSettings.MoveLocationToSong = Items.MoveLocation.Checked;
            SaveSettings();
        }

        private void Menu_SetSongMarkerBehaviour(object sender, EventArgs e)
        {
            LocalSettings.SongMarkerBehaviour = Choose(SongMarkerBehaviourOptions, sender);
            SaveSettings();
        }

        private void Menu_ToggleEnableDuplicateWotH(object sender, EventArgs e)
        {
            LocalSettings.EnableDuplicateWoth = Items.EnableDuplicateWoth.Checked;
            SaveSettings();
        }

        private void Menu_ToggleEnableLastWotH(object sender, EventArgs e)
        {
            LocalSettings.EnableLastWoth = Items.EnableLastWoth.Checked;
            SaveSettings();
        }

        private void Menu_ToggleEnableBarrenColors(object sender, EventArgs e)
        {
            LocalSettings.EnableBarrenColors = Items.EnableBarrenColors.Checked;
            SaveSettings();
        }

        private void Menu_SetLastWothColor(object sender, EventArgs e)
        {
            LocalSettings.LastWothColor = Choose(LastWothColorOptions, sender);
            SaveSettings();
        }

        private static T Choose<T>(Dictionary<T, ToolStripMenuItem> options, object sender)
        {
            var choice = (ToolStripMenuItem)sender;
            var option = options.FirstOrDefault(x => x.Value == choice);
            if (option.Value == null) throw new NotImplementedException();

            CheckOnly(options, option.Key);
            return option.Key;
        }
    }
}
