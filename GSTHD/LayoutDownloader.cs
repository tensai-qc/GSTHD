using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GSTHD
{
    /// <summary>A problem to show as it is (short, for the user).</summary>
    class DownloadException : Exception
    {
        public DownloadException(string message) : base(message) { }
    }

    /// <summary>
    /// Menu → Load Layout → Download…: the layouts listed in the repository's index.json; one is downloaded to the
    /// same path in the install, with its sometimes hints list, then loaded.
    /// </summary>
    class LayoutDownloader
    {
        internal static ILayoutRepository Repository = new WebLayoutRepository(WebLayoutRepository.MainBranch);

        // Format of index.json; a layout that needs a newer GSTHD says so in its own entry ("version"), not here
        private const int IndexVersion = 3;
        // Layouts this version reads (3: groups and templates)
        private const int LayoutVersion = 3;
        private const string Caption = "Download Layout";
        private const string LayoutsPrefix = "Layouts/";
        private const string TemplatesPrefix = "Templates/";

        private const string Unreachable = "Could not get the list of layouts. Check your connection.";
        private const string NoIndex = "The list of layouts was not found.";
        private const string NewerIndex = "This list of layouts needs a newer version of GSTHD.";
        private const string InvalidIndex = "The list of layouts is invalid.";

        private readonly MainForm form;

        public LayoutDownloader(MainForm form)
        {
            this.form = form;
        }

        public const string NeedsNewerVersion = "needs a newer GSTHD";

        /// <summary>A layout of the list: its path ("Layouts/Tensai/S10.json"), and whether this version can use it.</summary>
        public class Entry
        {
            public string Path;
            public bool TooNew;
        }

        /// <summary>The layouts, in the order of Windows Explorer; those for a newer version of GSTHD are marked.</summary>
        public static async Task<List<Entry>> ListAsync()
        {
            byte[] bytes;
            try
            {
                bytes = await Repository.GetAsync("index.json");
            }
            catch (Exception ex) when (IsConnectionProblem(ex))
            {
                throw new DownloadException(Unreachable);
            }
            if (bytes == null)
                throw new DownloadException(NoIndex);

            try
            {
                var index = JObject.Parse(Text(bytes));
                if ((int?)index["version"] > IndexVersion)
                    throw new DownloadException(NewerIndex);

                var entries = ((index["layouts"] as JArray) ?? new JArray()).OfType<JObject>()
                    .Select(layout => new Entry
                    {
                        Path = layout["path"]?.Type == JTokenType.String ? (string)layout["path"] : null,
                        TooNew = (int?)layout["version"] > LayoutVersion,
                    })
                    .Where(entry => IsLayoutPath(entry.Path))
                    .GroupBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase)
                    .Select(same => same.First())
                    .ToList();
                entries.Sort((a, b) => AppMenu.CompareNames(a.Path, b.Path));
                return entries;
            }
            catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is InvalidCastException || ex is FormatException)
            {
                throw new DownloadException(InvalidIndex);
            }
        }

        /// <summary>"Tensai/S10" for "Layouts/Tensai/S10.json".</summary>
        public static string DisplayName(string path)
        {
            return path.Substring(LayoutsPrefix.Length, path.Length - LayoutsPrefix.Length - ".json".Length);
        }

        /// <summary>
        /// The layout is checked before anything is written, with the templates it uses. A file that exists with other
        /// contents is replaced only if the user agrees: No for the layout or a template cancels, No for its sometimes
        /// hints keeps the user's list. False if not loaded.
        /// </summary>
        public async Task<bool> DownloadAsync(string path, IWin32Window owner)
        {
            string name = DisplayName(path);
            byte[] layout, hints = null;
            string hintsFile = null;
            var templates = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            try
            {
                layout = await Repository.GetAsync(path);
                if (layout == null)
                {
                    Show(owner, $"{name} is no longer available.");
                    return false;
                }
                hintsFile = SometimesFile(layout);
                if (hintsFile != null)
                    hints = await Repository.GetAsync(hintsFile);

                // Those a template uses too; one missing from the repository is reported by CheckLayout if needed
                var pending = new Queue<string>(TemplateFiles(layout));
                while (pending.Count > 0)
                {
                    string template = pending.Dequeue();
                    if (templates.ContainsKey(template)) continue;
                    byte[] bytes = await Repository.GetAsync(template);
                    templates[template] = bytes;
                    if (bytes != null)
                        foreach (string used in TemplateFiles(bytes)) pending.Enqueue(used);
                }
            }
            catch (Exception ex) when (IsConnectionProblem(ex))
            {
                Show(owner, $"Could not download {name}. Check your connection.");
                return false;
            }
            var downloaded = templates.Where(t => t.Value != null).ToList();

            var problem = form.CheckLayout(layout, path, file =>
                templates.TryGetValue(file, out byte[] bytes) && bytes != null ? Text(bytes) : Layout.ReadTemplateFile(file));
            if (problem != null)
            {
                form.ShowErrorMessage(problem);
                return false;
            }

            var local = Compare(path, layout);
            if (local == LocalFile.Different &&
                !Dialogs.Ask(owner, $"{Path.GetFileName(path)} already exists in {Folder(path)}. Replace it?", Caption))
                return false;

            var localTemplates = downloaded.ToDictionary(t => t.Key, t => Compare(t.Key, t.Value));
            foreach (var template in downloaded)
            {
                if (localTemplates[template.Key] == LocalFile.Different &&
                    !Dialogs.Ask(owner, $"Your template {template.Key} is different from the downloaded one. Replace it?", Caption))
                    return false;
            }

            var localHints = hints == null ? LocalFile.Same : Compare(hintsFile, hints);
            bool writeHints = localHints == LocalFile.Missing || (localHints == LocalFile.Different &&
                Dialogs.Ask(owner, $"Your sometimes hints list {hintsFile} is different from the downloaded one. Replace it?", Caption));

            try
            {
                if (local != LocalFile.Same) Write(path, layout);
                foreach (var template in downloaded)
                    if (localTemplates[template.Key] != LocalFile.Same) Write(template.Key, template.Value);
                if (writeHints) Write(hintsFile, hints);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Show(owner, $"Could not save {name}.\n\n{ex.Message}");
                return false;
            }

            form.LoadLayout(path, true);
            return string.Equals(form.LocalSettings.ActiveLayout, path, StringComparison.Ordinal);
        }

        private static void Show(IWin32Window owner, string text)
        {
            Dialogs.Show(owner, text, Config.ErrorMessageTitlePrefix, MessageBoxIcon.None);
        }

        private static bool IsConnectionProblem(Exception ex)
        {
            return ex is HttpRequestException || ex is TaskCanceledException || ex is WebException || ex is IOException;
        }

        private static string Text(byte[] bytes)
        {
            using (var reader = new StreamReader(new MemoryStream(bytes), true))
                return reader.ReadToEnd();
        }

        private static string Folder(string path)
        {
            return path.Substring(0, path.LastIndexOf('/'));
        }

        // The repository's paths are written as they are in the install: never outside it
        private static bool IsInside(string path)
        {
            return !string.IsNullOrEmpty(path) && !Path.IsPathRooted(path) &&
                path.IndexOfAny(new[] { '\\', ':' }) < 0 && path.IndexOfAny(Path.GetInvalidPathChars()) < 0 &&
                path.Split('/').All(part => part.Length > 0 && part != "." && part != "..");
        }

        private static bool IsLayoutPath(string path)
        {
            return IsInside(path) && path.StartsWith(LayoutsPrefix, StringComparison.Ordinal) &&
                path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && path.Length > LayoutsPrefix.Length + ".json".Length;
        }

        // The layout's "Sometimes" (without .json), only in Hints or the general list: never settings.json or another
        // file of the install
        private static string SometimesFile(byte[] layout)
        {
            JToken sometimes;
            try
            {
                sometimes = JObject.Parse(Text(layout))["Sometimes"];
            }
            catch (JsonException)
            {
                return null;   // invalid: reported by CheckLayout
            }
            if (sometimes?.Type != JTokenType.String) return null;

            string path = (string)sometimes;
            bool allowed = path == "sometimes_hints" || path.StartsWith("Hints/", StringComparison.Ordinal);
            return allowed && IsInside(path) ? path + ".json" : null;
        }

        // Every "Template" of the file (groups at any depth, a template's own base), only in Templates
        private static IEnumerable<string> TemplateFiles(byte[] file)
        {
            JContainer json;
            try
            {
                json = JToken.Parse(Text(file)) as JContainer;
            }
            catch (JsonException)
            {
                return Enumerable.Empty<string>();   // invalid: reported by CheckLayout
            }
            if (json == null) return Enumerable.Empty<string>();
            return json.DescendantsAndSelf().OfType<JProperty>()
                .Where(p => p.Name == LayoutGroups.TemplateKey && p.Value.Type == JTokenType.String)
                .Select(p => ((string)p.Value).Trim())
                .Where(p => IsInside(p) && p.StartsWith(TemplatesPrefix, StringComparison.Ordinal) &&
                    p.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private enum LocalFile { Missing, Same, Different }

        // Same JSON contents (line endings and formatting ignored)
        private static LocalFile Compare(string path, byte[] downloaded)
        {
            if (!File.Exists(path)) return LocalFile.Missing;
            try
            {
                return JToken.DeepEquals(JToken.Parse(File.ReadAllText(path)), JToken.Parse(Text(downloaded)))
                    ? LocalFile.Same : LocalFile.Different;
            }
            catch (Exception ex) when (ex is JsonException || ex is IOException || ex is UnauthorizedAccessException)
            {
                return LocalFile.Different;
            }
        }

        private static void Write(string path, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, bytes);
        }
    }
}
