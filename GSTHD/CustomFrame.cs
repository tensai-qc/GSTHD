using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>
    /// Borderless window (FormBorderStyle.None) with a title bar drawn by the application (CustomTitleBar).
    /// Windows no longer draws any frame, so there is no native frame that could reappear
    /// when the window is reactivated.
    /// This class asks DWM for rounded corners (Windows 11) and a drop shadow (Windows 10 and 11).
    /// </summary>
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

        private const int DWMNCRP_ENABLED = 2;
        private const int DWMWCP_ROUND = 2;

        /// <summary>
        /// Rounded corners and drop shadow. Call once the window handle is created (and again if it is recreated).
        /// </summary>
        public static void ApplyDecorations(Form form)
        {
            if (!form.IsHandleCreated) return;

            try
            {
                // A frameless window has no non-client rendering, so DWM draws no shadow for it.
                // Force it on, and extend the frame one pixel into the client area so DWM has a frame
                // to attach the shadow to. The client area is fully painted, so that pixel stays invisible.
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

        /// <summary>
        /// A cloaked window is not shown, but is still painted (and keeps its place, its taskbar button...).
        /// </summary>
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
        /// Gives the thin border Windows 11 draws around the window the background color, so it does not show.
        /// </summary>
        public static void ApplyTheme(Form form, Color background)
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