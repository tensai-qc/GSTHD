using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>
    /// The application is system DPI-aware: it scales its own pixel sizes. Fonts in points follow the DPI on
    /// their own.
    /// </summary>
    static class Dpi
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        private static double? scale;

        /// <summary>
        /// Call first in Main, before any window is created. In code rather than in a manifest: with the project's
        /// ClickOnce settings, a manifest is a separate file next to the exe, easily left out when copying it.
        /// </summary>
        public static void EnableAwareness()
        {
            SetProcessDPIAware();
        }

        /// <summary>
        /// System DPI / 96. Set only by the tests, to simulate other display scales.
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
        /// Layouts were tuned at 96 DPI, where a size in points is rounded to whole pixels (8 pt: 11 px). Rounded at
        /// the actual DPI (8 pt: 13 px at 120 DPI), small text is smaller than the layout expects: rounded at 96 DPI,
        /// then scaled (11 px × 1.25: 14 px).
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
        /// For a text that is one of known texts (place names): the largest size, at most the scaled one, at which
        /// none is wider than its 100 % width × the scale. Letter widths are rounded to whole pixels, so scaling the
        /// size alone makes a text wider than the scale (Gerudo Training Grounds: 194 px at 15 px, 395 px at 30 px).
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

            // A hair under the size: to draw text (TextRenderer), WinForms converts pixels to points and back at the
            // display's DPI, rounding up. At 120 DPI, the float error of that round trip makes a third of the sizes
            // a pixel larger (11 drawn as 12...): text wider than measured, cut.
            return (float)(pixels - 0.01);
        }

        /// <summary>A size in 96-DPI pixels, converted to actual pixels.</summary>
        public static int Px(int value)
        {
            return (int)Math.Round(value * Scale);
        }
    }
}
