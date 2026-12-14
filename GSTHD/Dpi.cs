using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>System DPI-aware: the application scales its own pixel sizes; fonts in points follow the DPI.</summary>
    static class Dpi
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        private static double? scale;

        /// <summary>Call first in Main, before any window is created.</summary>
        public static void EnableAwareness()
        {
            SetProcessDPIAware();
        }

        /// <summary>System DPI / 96. Set only by the tests, to simulate other display scales.</summary>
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
        /// Rounded to whole pixels at 96 DPI, as layouts were tuned (8 pt: 11 px), then scaled (× 1.25: 14 px); rounded
        /// at 120 DPI, 8 pt would be 13 px, smaller than the layout expects.
        /// </summary>
        public static Font CreateFont(string familyName, TextSize size, FontStyle style)
        {
            return new Font(familyName, LayoutFontPixels(size), style, GraphicsUnit.Pixel);
        }

        /// <summary>
        /// The largest size, at most the scaled one, at which no text (place names) is wider than its 100 % width × the
        /// scale: letter widths are rounded, so a text can grow faster than its size (194 px at 15 px, 395 px at 30 px).
        /// </summary>
        public static Font CreateFittedFont(string familyName, TextSize size, FontStyle style, IEnumerable<string> texts)
        {
            double scale = size.Factor * Scale;
            if (scale == 1)
                return CreateFont(familyName, size, style);

            double pixelsAt96 = Math.Max(1, Math.Round(size.Unscaled.PixelsAt96));
            var designed = new List<KeyValuePair<string, int>>();
            using (var font = PixelFont(familyName, pixelsAt96, style))
            {
                foreach (string text in texts.Distinct())
                    designed.Add(new KeyValuePair<string, int>(text, TextWidth(text, font)));
            }
            if (designed.Count == 0)
                return CreateFont(familyName, size, style);

            // The widest texts at 100 % are the ones to check (rounding can swap close ones)
            var widest = designed.OrderByDescending(d => d.Value).Take(5).ToList();
            for (double pixels = Math.Max(1, Math.Round(size.PixelsAt96 * Scale)); pixels > 1; pixels--)
            {
                var font = PixelFont(familyName, pixels, style);
                if (widest.All(d => TextWidth(d.Key, font) <= d.Value * scale))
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

        private static float LayoutFontPixels(TextSize size)
        {
            double pixels = Math.Max(1, Math.Round(size.PixelsAt96 * Scale));

            // A hair under: TextRenderer converts pixels to points and back, rounding up; at 120 DPI the float error
            // made a third of the sizes a pixel larger, text wider than measured (cut).
            return (float)(pixels - 0.01);
        }

        /// <summary>A size in 96-DPI pixels, converted to actual pixels.</summary>
        public static int Px(int value)
        {
            return (int)Math.Round(value * Scale);
        }
    }
}
