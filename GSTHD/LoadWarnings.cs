using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>
    /// Images missing while loading a layout: the layout loads anyway (empty images) and they are listed
    /// in one short warning at the end.
    /// </summary>
    public static class LoadWarnings
    {
        private const int MaxListedImages = 15;

        private static readonly SortedSet<string> missingImages = new SortedSet<string>(System.StringComparer.OrdinalIgnoreCase);
        private static readonly SortedSet<string> missingFonts = new SortedSet<string>(System.StringComparer.OrdinalIgnoreCase);
        private static bool collecting;

        public static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg", ".gif", ".bmp" };

        public static void Begin()
        {
            missingImages.Clear();
            missingFonts.Clear();
            collecting = true;
        }

        /// <summary>Warnings dropped: the load failed (an error is shown instead), or they were already shown.</summary>
        public static void Discard()
        {
            collecting = false;
            missingImages.Clear();
            missingFonts.Clear();
        }

        public static void MissingImage(string fileName)
        {
            if (collecting) missingImages.Add(fileName);
        }

        /// <summary>Every image named in a JSON tree (layout, settings) that is not in the Resources folder.</summary>
        public static void CheckImages(Newtonsoft.Json.Linq.JToken json)
        {
            if (json == null) return;
            foreach (var value in json.SelectTokens("$..*").OfType<Newtonsoft.Json.Linq.JValue>())
            {
                if (!(value.Value is string name)) continue;
                if (!ImageExtensions.Any(ext => name.EndsWith(ext, System.StringComparison.OrdinalIgnoreCase))) continue;
                if (ResourceFiles.Find(name) == null) MissingImage(name);
            }
        }

        /// <summary>
        /// Every font a layout names (FontName, LabelFontName...) that Windows does not have: its texts are drawn in
        /// the default font, often wider. Only for a layout from someone else (Download, Import), shown once.
        /// </summary>
        public static void CheckFonts(Newtonsoft.Json.Linq.JToken json)
        {
            if (!(json is Newtonsoft.Json.Linq.JContainer container) || !collecting) return;
            var names = container.Descendants().OfType<Newtonsoft.Json.Linq.JProperty>()
                .Where(p => p.Name.EndsWith("FontName", System.StringComparison.OrdinalIgnoreCase) &&
                    p.Value.Type == Newtonsoft.Json.Linq.JTokenType.String)
                .Select(p => ((string)p.Value).Trim())
                .Where(name => name.Length > 0)
                .Distinct(System.StringComparer.OrdinalIgnoreCase);
            foreach (string name in names)
                if (!IsInstalled(name)) missingFonts.Add(name);
        }

        private static bool IsInstalled(string fontName)
        {
            try
            {
                using (new System.Drawing.FontFamily(fontName)) return true;
            }
            catch (System.ArgumentException)
            {
                return false;
            }
        }

        public static void End(IWin32Window owner)
        {
            collecting = false;
            if (missingImages.Count == 0 && missingFonts.Count == 0) return;

            var sb = new StringBuilder();
            if (missingImages.Count > 0)
            {
                sb.Append("Images not found:");
                foreach (var name in missingImages.Take(MaxListedImages))
                {
                    sb.Append($"\r\n  •  {name}");
                }
                if (missingImages.Count > MaxListedImages)
                {
                    sb.Append($"\r\n  …and {missingImages.Count - MaxListedImages} more");
                }
            }
            if (missingFonts.Count > 0)
            {
                if (sb.Length > 0) sb.Append("\r\n\r\n");
                sb.Append("Fonts not installed:");
                foreach (var name in missingFonts)
                {
                    sb.Append($"\r\n  •  {name}");
                }
                sb.Append("\r\n\r\nDefault font will be used. Texts may be cut.");
            }

            string caption = missingFonts.Count == 0 ? "GSTHD: missing images"
                : missingImages.Count == 0 ? "GSTHD: missing fonts" : "GSTHD: missing images and fonts";
            missingImages.Clear();
            missingFonts.Clear();
            Dialogs.Show(owner, sb.ToString(), caption, MessageBoxIcon.Warning);
        }
    }
}
