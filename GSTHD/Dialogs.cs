using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>Message boxes go through here so that the tests can capture them.</summary>
    static class Dialogs
    {
        internal delegate void ShowHandler(IWin32Window owner, string text, string caption, MessageBoxIcon icon);

        internal static ShowHandler Handler = (owner, text, caption, icon) =>
        {
            if (owner != null)
                MessageBox.Show(owner, text, caption, MessageBoxButtons.OK, icon);
            else
                MessageBox.Show(text, caption, MessageBoxButtons.OK, icon);
        };

        public static void Show(IWin32Window owner, string text, string caption, MessageBoxIcon icon)
        {
            Handler(owner, text, caption, icon);
        }
    }
}
