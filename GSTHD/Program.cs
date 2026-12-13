using System;
using System.IO;
using System.Windows.Forms;

namespace GSTHD
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Dpi.EnableAwareness();

            // Settings, layouts and images are read next to the exe, whatever the folder it was started from
            Directory.SetCurrentDirectory(Application.StartupPath);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var form = new MainForm();
            // Here rather than in MainForm: the tests create the form without reaching GitHub
            form.Shown += (s, e) => form.CheckForUpdate();
            Application.Run(form);
        }
    }
}
