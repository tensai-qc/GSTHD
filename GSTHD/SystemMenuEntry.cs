using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    class SystemMenuEntry
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetSystemMenu(IntPtr hWnd, bool bRevert);

        [DllImport("user32.dll", EntryPoint = "AppendMenuW", CharSet = CharSet.Unicode)]
        private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string lpNewItem);

        [DllImport("user32.dll")]
        private static extern uint CheckMenuItem(IntPtr hMenu, uint uIDCheckItem, uint uCheck);

        private const int WM_SYSCOMMAND = 0x0112;
        private const int WM_INITMENUPOPUP = 0x0117;

        private const uint MF_BYCOMMAND = 0x0000;
        private const uint MF_STRING = 0x0000;
        private const uint MF_UNCHECKED = 0x0000;
        private const uint MF_CHECKED = 0x0008;
        private const uint MF_SEPARATOR = 0x0800;

        private readonly int id;

        public SystemMenuEntry(Form form, int id, string text)
        {
            this.id = id;

            IntPtr menu = GetSystemMenu(form.Handle, false);
            AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
            AppendMenu(menu, MF_STRING, (UIntPtr)(uint)id, text);
        }

        public bool IsInvokedBy(Message m)
        {
            return m.Msg == WM_SYSCOMMAND && (m.WParam.ToInt64() & 0xFFF0) == id;
        }

        public void UpdateCheck(Message m, bool isChecked)
        {
            if (m.Msg != WM_INITMENUPOPUP) return;
            if (((m.LParam.ToInt64() >> 16) & 0xFFFF) == 0) return;

            CheckMenuItem(m.WParam, (uint)id, MF_BYCOMMAND | (isChecked ? MF_CHECKED : MF_UNCHECKED));
        }
    }
}