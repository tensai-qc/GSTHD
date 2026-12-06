using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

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
        public static Font CreateFont(string familyName, float points, FontStyle style)
        {
            return new Font(familyName, LayoutFontPixels(points), style, GraphicsUnit.Pixel);
        }

        /// <summary>Same as CreateFont(string, ...), but throws if the font family is not installed.</summary>
        public static Font CreateFont(FontFamily family, float points, FontStyle style)
        {
            return new Font(family, LayoutFontPixels(points), style, GraphicsUnit.Pixel);
        }

        /// <summary>
        /// Font for a text that can only be one of known texts (place names): on a scaled display, its size keeps
        /// the widest of them as wide, relative to the layout, as at 100 % (as the old bitmap stretching did).
        /// Scaling the size alone is not enough: letter widths are rounded to whole pixels, so a text gets wider
        /// than the scale (Gerudo Training Grounds: 194 px at 15 px, 395 px at 30 px) and no longer fits where
        /// the layout's author made it fit. So: the largest size, at most the scaled size, at which no text is
        /// wider than its 100 % width times the scale.
        /// </summary>
        public static Font CreateFittedFont(string familyName, float points, FontStyle style, IEnumerable<string> texts)
        {
            if (Scale <= 1)
                return CreateFont(familyName, points, style);

            double pixelsAt96 = Math.Round(points * 96 / 72);
            var designed = new List<KeyValuePair<string, int>>();
            using (var font = PixelFont(familyName, pixelsAt96, style))
            {
                foreach (string text in texts.Distinct())
                    designed.Add(new KeyValuePair<string, int>(text, TextWidth(text, font)));
            }
            if (designed.Count == 0)
                return CreateFont(familyName, points, style);

            // The widest texts at 100 % are the ones to check (rounding can swap close ones)
            var widest = designed.OrderByDescending(d => d.Value).Take(5).ToList();
            for (double pixels = Math.Max(1, Math.Round(pixelsAt96 * Scale)); pixels > 1; pixels--)
            {
                var font = PixelFont(familyName, pixels, style);
                if (widest.All(d => TextWidth(d.Key, font) <= d.Value * Scale))
                    return font;
                font.Dispose();
            }
            return PixelFont(familyName, 1, style);
        }

        private static int TextWidth(string text, Font font)
        {
            // As the labels and text boxes measure and draw it (TextRenderer, with its padding)
            return TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine).Width;
        }

        private static Font PixelFont(string familyName, double pixels, FontStyle style)
        {
            // Same hair under the size as LayoutFontPixels
            return new Font(familyName, (float)(pixels - 0.01), style, GraphicsUnit.Pixel);
        }

        private static float LayoutFontPixels(float points)
        {
            double pixelsAt96 = Math.Round(points * 96 / 72);
            double pixels = Math.Max(1, Math.Round(pixelsAt96 * Scale));

            // A hair under the size: to draw text (TextRenderer: labels, text boxes), WinForms converts the size
            // in pixels to points and back at the display's DPI, rounding up. In a DPI-aware process at 120 DPI,
            // the float error of that round trip made a third of the sizes a whole pixel larger (11, 12, 14,
            // 19, 22... drawn as 12, 13, 15, 20, 23), so text got wider than measured and was cut ("...").
            return (float)(pixels - 0.01);
        }

        /// <summary>A size in 96-DPI pixels, converted to actual pixels.</summary>
        public static int Px(int value)
        {
            return (int)Math.Round(value * Scale);
        }
    }
}
