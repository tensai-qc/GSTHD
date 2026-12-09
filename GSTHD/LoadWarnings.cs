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
        private static bool collecting;

        public static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg", ".gif", ".bmp" };

        public static void Begin()
        {
            missingImages.Clear();
            collecting = true;
        }

        /// <summary>Warnings dropped: the load failed (an error is shown instead), or they were already shown.</summary>
        public static void Discard()
        {
            collecting = false;
            missingImages.Clear();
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
                if (!File.Exists(Path.Combine("Resources", name))) MissingImage(name);
            }
        }

        public static void End(IWin32Window owner)
        {
            collecting = false;
            if (missingImages.Count == 0) return;

            var sb = new StringBuilder();
            sb.Append("Images not found:");
            foreach (var name in missingImages.Take(MaxListedImages))
            {
                sb.Append($"\r\n  •  {name}");
            }
            if (missingImages.Count > MaxListedImages)
            {
                sb.Append($"\r\n  …and {missingImages.Count - MaxListedImages} more");
            }

            missingImages.Clear();
            Dialogs.Show(owner, sb.ToString(), "GSTHD: missing images", MessageBoxIcon.Warning);
        }
    }
}
