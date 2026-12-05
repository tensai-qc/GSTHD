using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace GSTHD
{
    /// <summary>
    /// The application is system DPI-aware: Windows no longer stretches it, so it must scale its own
    /// pixel sizes. Fonts are in points and already follow the DPI on their own.
    /// </summary>
    static class Dpi
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        private static double? scale;

        /// <summary>
        /// Extra size for layout text on displays scaled above 100 % (0.1 = 10 %). When Windows stretched the
        /// window, the blur spread every stroke by about a pixel and text looked bigger and bolder than its
        /// exact size: this brings that apparent size back. No effect at 100 %, where nothing was stretched.
        /// </summary>
        public static double FontBoost { get; set; }

        /// <summary>
        /// Declares the process system DPI-aware. Call first in Main, before any window is created.
        /// Done in code rather than in an application manifest, which the ClickOnce settings of the project
        /// would leave as a separate file next to the exe, easily left out when copying the application.
        /// </summary>
        public static void EnableAwareness()
        {
            SetProcessDPIAware();
        }

        /// <summary>
        /// Ratio of the system DPI to 96 (1.25 at 125 % display scaling). Set only by the tests (GSTHD.Tests),
        /// to simulate other display scales.
        /// </summary>
        public static double Scale
        {
            get
            {
                if (!scale.HasValue)
                {
                    using (var g = Graphics.FromHwnd(IntPtr.Zero))
                        scale = g.DpiX / 96.0;
                }
                return scale.Value;
            }
            internal set { scale = value; }
        }

        /// <summary>
        /// Font for layout content. Layouts were tuned on the 96-DPI rendering, where Windows rounds a size in
        /// points to whole pixels (8 pt gives 11 px) before the old bitmap stretching enlarged it. Rounding at
        /// the actual DPI instead (8 pt gives 13 px at 120 DPI) makes small text visibly smaller than the
        /// layout expects. So the size is rounded at 96 DPI first, then scaled: 11 px x 1.25 gives 14 px.
        /// </summary>
        /// <param name="boostPercent">
        /// The element's own HighDpiFontBoost setting, a percentage; FontBoost (from settings.json) if not set.
        /// </param>
        public static Font CreateFont(string familyName, float points, FontStyle style, float? boostPercent = null)
        {
            return new Font(familyName, LayoutFontPixels(points, Boost(boostPercent)), style, GraphicsUnit.Pixel);
        }

        /// <summary>Same as CreateFont(string, ...), but throws if the font family is not installed.</summary>
        public static Font CreateFont(FontFamily family, float points, FontStyle style, float? boostPercent = null)
        {
            return new Font(family, LayoutFontPixels(points, Boost(boostPercent)), style, GraphicsUnit.Pixel);
        }

        private static double Boost(float? percent)
        {
            return percent.HasValue ? percent.Value / 100.0 : FontBoost;
        }

        private static float LayoutFontPixels(float points, double extra)
        {
            double pixelsAt96 = Math.Round(points * 96 / 72);
            double boost = Scale > 1 ? 1 + extra : 1;
            return (float)Math.Max(1, Math.Round(pixelsAt96 * Scale * boost));
        }

        /// <summary>A size in 96-DPI pixels, converted to actual pixels.</summary>
        public static int Px(int value)
        {
            return (int)Math.Round(value * Scale);
        }
    }
}
