using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace GSTHD
{
    /// <summary>
    /// The images of the Resources folder. Layouts and settings written for 0.9.0 name images since moved or renamed:
    /// Resources\compatibility.json gives their new names.
    /// </summary>
    public static class ResourceFiles
    {
        public const string Folder = "Resources";
        private const string RenamedFile = "compatibility.json";

        private static Dictionary<string, string> renamed;

        /// <summary>The file's path, or null if neither the name nor its new name is in the folder.</summary>
        public static string Find(string name)
        {
            string path = Path.Combine(Folder, name);
            if (File.Exists(path)) return path;

            if (Renamed.TryGetValue(name.Replace('\\', '/'), out string newName))
            {
                path = Path.Combine(Folder, newName);
                if (File.Exists(path)) return path;
            }
            return null;
        }

        private static Dictionary<string, string> Renamed
        {
            get
            {
                if (renamed != null) return renamed;
                renamed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (var entry in JObject.Parse(File.ReadAllText(Path.Combine(Folder, RenamedFile))))
                    {
                        if (entry.Value.Type == JTokenType.String)
                            renamed[entry.Key] = (string)entry.Value;
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is Newtonsoft.Json.JsonException)
                {
                    // Missing or invalid: no new names
                }
                return renamed;
            }
        }

        /// <summary>Read again at the next use (tests).</summary>
        internal static void Reset()
        {
            renamed = null;
        }
    }
}
