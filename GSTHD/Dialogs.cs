using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>
    /// The application's message boxes go through here, so that automated tests (GSTHD.Tests) can capture
    /// them instead of being blocked by a modal dialog.
    /// </summary>
    static class Dialogs
    {
        internal delegate void ShowHandler(IWin32Window owner, string text, string caption, MessageBoxIcon icon);

        /// <summary>Replaced by the tests; shows a message box otherwise.</summary>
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
