using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    static class TitleBarTheme
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19;   // Windows 10 1809 - 1909
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;       // Windows 10 2004+ & Windows 11
        private const int DWMWA_BORDER_COLOR = 34;                  // Windows 11
        private const int DWMWA_CAPTION_COLOR = 35;                 // Windows 11
        private const int DWMWA_TEXT_COLOR = 36;                    // Windows 11

        public static void Apply(Form form, Color background)
        {
            if (!form.IsHandleCreated) return;

            try
            {
                bool dark = background.GetBrightness() < 0.5f;

                int useDark = dark ? 1 : 0;
                if (DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref useDark, sizeof(int));

                int caption = ToColorRef(background);
                int border = caption;
                int text = ToColorRef(dark ? Color.FromArgb(230, 230, 230) : Color.FromArgb(25, 25, 25));

                DwmSetWindowAttribute(form.Handle, DWMWA_CAPTION_COLOR, ref caption, sizeof(int));
                DwmSetWindowAttribute(form.Handle, DWMWA_BORDER_COLOR, ref border, sizeof(int));
                DwmSetWindowAttribute(form.Handle, DWMWA_TEXT_COLOR, ref text, sizeof(int));
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        // COLORREF = 0x00BBGGRR
        private static int ToColorRef(Color c)
        {
            return c.R | (c.G << 8) | (c.B << 16);
        }
    }
}