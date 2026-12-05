using GSTHD.Util;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>
    /// The application's File and Settings menus, opened from the title bar's gear.
    /// </summary>
    public class AppMenu
    {
        public ToolStripMenuItem LayoutMenu { get; private set; }
        public ToolStripMenuItem SettingsMenu { get; private set; }

        private struct MenuItems
        {
            // File
            public ToolStripMenuItem Reset;
            public ToolStripMenuItem LoadLayout;

            // Settings
            // Layout Settings
            // BackgroundColor?
            // Default Woth Gossip Stone Count?
            // Default Path Goal Count?
            // Default Woth Color Index?

            // Scroll Wheel
            public ToolStripMenuItem InvertScrollWheel;
            public ToolStripMenuItem Wraparound;

            // Drag & Drop
            public ToolStripMenuItem DragButton;
            public ToolStripMenuItem AutocheckDragButton;

            // Song Markers
            public ToolStripMenuItem MoveLocation;
            // public ToolStripMenuItem Autocheck;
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
        readonly ContextMenuStrip GearMenu;
        MenuItems Items;
        Dictionary<Settings.DragButtonOption, ToolStripMenuItem> DragButtonOptions;
        Dictionary<Settings.DragButtonOption, ToolStripMenuItem> AutocheckDragButtonOptions;
        Dictionary<Settings.SongMarkerBehaviourOption, ToolStripMenuItem> SongMarkerBehaviourOptions;
        Dictionary<KnownColor, ToolStripMenuItem> LastWothColorOptions;

        // Layouts offered by File > Load Layout: the JSON files of this folder, next to the executable
        private const string LayoutsFolder = "Layouts";

        // The form's current settings: Reset replaces them with a fresh copy read from disk
        LocalSettings LocalSettings => Form.LocalSettings;

        public AppMenu(MainForm form)
        {
            Form = form;

            MakeMenu();

            GearMenu = new ContextMenuStrip();
            GearMenu.Items.AddRange(new ToolStripItem[] { LayoutMenu, SettingsMenu });

            ReadSettings();
        }

        private void MakeMenu()
        {
            Items = new MenuItems();

            var layoutMenu = new ToolStripMenuItem("File");
            LayoutMenu = layoutMenu;
            {
                Items.Reset = new ToolStripMenuItem("Reset", null, new EventHandler(Menu_Reset))
                {
                    ShortcutKeys = Keys.Control | Keys.R,
                    ShowShortcutKeys = true,
                };
                layoutMenu.DropDownItems.Add(Items.Reset);

                Items.LoadLayout = new ToolStripMenuItem("Load Layout");
                // Listed now so that the item has a submenu (and DropDownOpening fires); scanned again at each
                // opening so that a layout added meanwhile shows up
                FillLayoutList();
                Items.LoadLayout.DropDownOpening += (s, e) => FillLayoutList();
                layoutMenu.DropDownItems.Add(Items.LoadLayout);
            }

            var optionMenu = new ToolStripMenuItem("Settings");
            SettingsMenu = optionMenu;
            {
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

        /// <summary>Sets the check marks from the settings (again after Reset, which reloads them).</summary>
        public void ReadSettings()
        {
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

        public void ShowGearMenu(Point screenLocation)
        {
            GearMenu.Show(screenLocation);
        }

        /// <summary>
        /// Runs the item with this shortcut, if any. The menu is not on the form (it only shows from the gear),
        /// so WinForms does not route shortcut keys to it: the form passes them on.
        /// </summary>
        public bool ProcessShortcut(Keys keys)
        {
            ToolStripMenuItem item = FindShortcut(GearMenu.Items, keys);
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

        public void SetRenderer()
        {
            MenuTheme.Apply(GearMenu, Form.BackColor);
        }

        private void SaveSettings()
        {
            JsonIO.Write(LocalSettings, LocalSettings.LocalSettingsFileName);
            Form.UpdateSettings();
        }

        private void Menu_Reset(object sender, EventArgs e)
        {
            Form.Reset();
        }

        // The order of Windows Explorer: numbers compared by value (s6 before s10), case ignored
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        private static extern int StrCmpLogicalW(string a, string b);

        private void FillLayoutList()
        {
            Items.LoadLayout.DropDownItems.Clear();

            string[] files = Directory.Exists(LayoutsFolder) ? Directory.GetFiles(LayoutsFolder, "*.json") : new string[0];
            Array.Sort(files, (a, b) => StrCmpLogicalW(Path.GetFileName(a), Path.GetFileName(b)));

            foreach (string file in files)
            {
                string path = LayoutsFolder + "/" + Path.GetFileName(file);   // the form ActiveLayout is saved in
                string name = Path.GetFileNameWithoutExtension(file).Replace("&", "&&");
                Items.LoadLayout.DropDownItems.Add(new ToolStripMenuItem(name, null, Menu_LoadLayout) { Tag = path });
            }

            if (files.Length == 0)
                Items.LoadLayout.DropDownItems.Add(new ToolStripMenuItem("No layouts found") { Enabled = false });

            CheckActiveLayout();
        }

        private void CheckActiveLayout()
        {
            string active = FullPath(ActiveLayoutPath(LocalSettings.ActiveLayout));
            foreach (ToolStripMenuItem layout in Items.LoadLayout.DropDownItems)
                if (layout.Tag is string path)
                    layout.Checked = string.Equals(FullPath(path), active, StringComparison.OrdinalIgnoreCase);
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

        // One option of a list was clicked: check it alone, and return its value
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
