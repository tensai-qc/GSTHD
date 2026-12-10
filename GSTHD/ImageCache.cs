using System;
using System.Collections.Generic;
using System.Drawing;

namespace GSTHD
{
    public static class ImageCache
    {
        private static readonly Dictionary<string, Image> Cache =
            new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);

        public static Image Get(string fileName)
        {
            if (Cache.TryGetValue(fileName, out var cached))
                return cached;

            Image copy;
            try
            {
                string path = ResourceFiles.Find(fileName) ?? throw new System.IO.FileNotFoundException(null, fileName);
                using (var fromFile = Image.FromFile(path))
                    copy = new Bitmap(fromFile);
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is OutOfMemoryException || ex is ArgumentException)
            {
                // Missing or unreadable (Image.FromFile throws OutOfMemoryException for invalid files):
                // an empty image, reported once in the load warning
                LoadWarnings.MissingImage(fileName);
                copy = new Bitmap(32, 32);
            }

            Cache[fileName] = copy;
            return copy;
        }

        public static void Clear()
        {
            Cache.Clear();
        }
    }
}
