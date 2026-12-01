using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    class SystemMenuSubmenu
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetSystemMenu(IntPtr hWnd, bool bRevert);

        [DllImport("user32.dll")]
        private static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll", EntryPoint = "AppendMenuW", CharSet = CharSet.Unicode)]
        private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string lpNewItem);

        [DllImport("user32.dll")]
        private static extern uint CheckMenuItem(IntPtr hMenu, uint uIDCheckItem, uint uCheck);

        private const int WM_COMMAND = 0x0111;
        private const int WM_SYSCOMMAND = 0x0112;
        private const int WM_INITMENUPOPUP = 0x0117;

        private const uint MF_BYCOMMAND = 0x0000;
        private const uint MF_STRING = 0x0000;
        private const uint MF_UNCHECKED = 0x0000;
        private const uint MF_POPUP = 0x0010;
        private const uint MF_CHECKED = 0x0008;
        private const uint MF_SEPARATOR = 0x0800;

        private class Entry
        {
            public ToolStripMenuItem Item;
            public IntPtr Menu;
            public uint Id;
        }

        private readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();
        private static int nextId = 0x1000;

        public SystemMenuSubmenu(Form form, ToolStripMenuItem source)
        {
            IntPtr systemMenu = GetSystemMenu(form.Handle, false);
            IntPtr submenu = CreatePopupMenu();
            AddItems(submenu, source.DropDownItems);

            AppendMenu(systemMenu, MF_SEPARATOR, UIntPtr.Zero, null);
            AppendMenu(systemMenu, MF_POPUP | MF_STRING, (UIntPtr)(ulong)submenu.ToInt64(), source.Text);
        }

        private void AddItems(IntPtr menu, ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                if (item is ToolStripSeparator)
                {
                    AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
                    continue;
                }

                var menuItem = item as ToolStripMenuItem;
                if (menuItem == null) continue;

                if (menuItem.DropDownItems.Count > 0)
                {
                    IntPtr sub = CreatePopupMenu();
                    AddItems(sub, menuItem.DropDownItems);
                    AppendMenu(menu, MF_POPUP | MF_STRING, (UIntPtr)(ulong)sub.ToInt64(), menuItem.Text);
                }
                else
                {
                    int id = nextId;
                    nextId += 16;
                    entries[id] = new Entry { Item = menuItem, Menu = menu, Id = (uint)id };
                    AppendMenu(menu, MF_STRING, (UIntPtr)(uint)id, menuItem.Text + ShortcutText(menuItem));
                }
            }
        }

        private static string ShortcutText(ToolStripMenuItem item)
        {
            if (!item.ShowShortcutKeys) return "";

            string shortcut = item.ShortcutKeyDisplayString;
            if (string.IsNullOrEmpty(shortcut) && item.ShortcutKeys != Keys.None)
                shortcut = new KeysConverter().ConvertToInvariantString(item.ShortcutKeys);

            return string.IsNullOrEmpty(shortcut) ? "" : "\t" + shortcut;
        }

        public bool TryInvoke(Message m)
        {
            long id;

            if (m.Msg == WM_SYSCOMMAND)
            {
                id = m.WParam.ToInt64() & 0xFFF0;
            }
            else if (m.Msg == WM_COMMAND && m.LParam == IntPtr.Zero && (m.WParam.ToInt64() >> 16) == 0)
            {
                // commande de menu (et non notification d'un contrôle enfant)
                id = m.WParam.ToInt64() & 0xFFFF;
            }
            else
            {
                return false;
            }

            Entry entry;
            if (!entries.TryGetValue((int)id, out entry)) return false;

            entry.Item.PerformClick();
            return true;
        }

        public void RefreshChecks(Message m)
        {
            if (m.Msg != WM_INITMENUPOPUP) return;
            if (((m.LParam.ToInt64() >> 16) & 0xFFFF) == 0) return;

            foreach (var entry in entries.Values)
            {
                CheckMenuItem(entry.Menu, entry.Id, MF_BYCOMMAND | (entry.Item.Checked ? MF_CHECKED : MF_UNCHECKED));
            }
        }
    }
}