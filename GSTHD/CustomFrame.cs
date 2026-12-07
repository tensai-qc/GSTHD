using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>DWM decorations of the borderless window: rounded corners (Windows 11) and drop shadow.</summary>
    static class CustomFrame
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Margins
        {
            public int Left, Right, Top, Bottom;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);

        private const int DWMWA_NCRENDERING_POLICY = 2;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19;   // Windows 10 1809 - 1909
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;       // Windows 10 2004+ and Windows 11
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;      // Windows 11
        private const int DWMWA_BORDER_COLOR = 34;                  // Windows 11
        private const int DWMWA_CAPTION_COLOR = 35;                 // Windows 11

        private const int DWMNCRP_ENABLED = 2;
        private const int DWMWCP_ROUND = 2;

        /// <summary>Call once the window handle is created (and again if it is recreated).</summary>
        public static void ApplyDecorations(Form form)
        {
            if (!form.IsHandleCreated) return;

            try
            {
                // DWM draws no shadow for a frameless window: non-client rendering forced on, and a one-pixel frame
                // in the client area to attach the shadow to (invisible: the client area is fully painted).
                int policy = DWMNCRP_ENABLED;
                DwmSetWindowAttribute(form.Handle, DWMWA_NCRENDERING_POLICY, ref policy, sizeof(int));

                var margins = new Margins { Left = 0, Right = 0, Top = 0, Bottom = 1 };
                DwmExtendFrameIntoClientArea(form.Handle, ref margins);

                // No effect (and no error) before Windows 11
                int corners = DWMWCP_ROUND;
                DwmSetWindowAttribute(form.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref corners, sizeof(int));
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        private const int DWMWA_CLOAK = 13;   // Windows 8+

        /// <summary>A cloaked window is not shown, but still painted.</summary>
        public static void SetCloaked(Form form, bool cloaked)
        {
            if (!form.IsHandleCreated) return;

            try
            {
                int value = cloaked ? 1 : 0;
                DwmSetWindowAttribute(form.Handle, DWMWA_CLOAK, ref value, sizeof(int));
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        /// <summary>
        /// Dark mode, and the background color for the thin border Windows 11 draws around the window (and for the
        /// native caption of a dialog).
        /// </summary>
        public static void ApplyTheme(Form form, Color background, bool caption = false)
        {
            if (!form.IsHandleCreated) return;

            try
            {
                int useDark = background.GetBrightness() < 0.5f ? 1 : 0;
                if (DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref useDark, sizeof(int));

                // No effect (and no error) before Windows 11
                int border = ToColorRef(background);
                DwmSetWindowAttribute(form.Handle, DWMWA_BORDER_COLOR, ref border, sizeof(int));
                if (caption)
                    DwmSetWindowAttribute(form.Handle, DWMWA_CAPTION_COLOR, ref border, sizeof(int));
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        // COLORREF = 0x00BBGGRR
        public static int ToColorRef(Color c)
        {
            return c.R | (c.G << 8) | (c.B << 16);
        }
    }
}