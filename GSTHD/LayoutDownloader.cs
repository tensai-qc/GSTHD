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
    /// Menu → Layouts → Download…: the layouts listed in the repository's index.json; one is downloaded to the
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
            Files files;
            try
            {
                files = await FetchAsync(path);
            }
            catch (Exception ex) when (IsConnectionProblem(ex))
            {
                Show(owner, $"Could not download {name}. Check your connection.");
                return false;
            }
            if (files.Layout == null)
            {
                Show(owner, $"{name} is no longer available.");
                return false;
            }
            byte[] layout = files.Layout, hints = files.Hints;
            string hintsFile = files.HintsFile;
            var templates = files.Templates;
            var downloaded = templates.Where(t => t.Value != null).ToList();

            var problem = form.CheckLayout(layout, path, files.ReadTemplate);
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
            Record(downloaded.Prepend(new KeyValuePair<string, byte[]>(path, layout)));

            form.LoadLayout(path, true);
            return string.Equals(form.LocalSettings.ActiveLayout, path, StringComparison.Ordinal);
        }

        /// <summary>A layout of the repository with what it uses there; Layout is null if no longer available.</summary>
        public class Files
        {
            public byte[] Layout, Hints;
            public string HintsFile;
            public Dictionary<string, byte[]> Templates = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

            /// <summary>Templates not written yet: the downloaded ones, the files of the GSTHD folder otherwise.</summary>
            public string ReadTemplate(string file) =>
                Templates.TryGetValue(file, out byte[] bytes) && bytes != null ? Text(bytes) : GSTHD.Layout.ReadTemplateFile(file);
        }

        // Each file downloaded once per window: shared templates, preview files reused by Download
        private readonly Dictionary<string, Task<byte[]>> downloads = new Dictionary<string, Task<byte[]>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>A connection problem is thrown, and the file downloaded again next time.</summary>
        private Task<byte[]> GetAsync(string path)
        {
            if (!downloads.TryGetValue(path, out var task) || task.IsFaulted || task.IsCanceled)
                downloads[path] = task = Repository.GetAsync(path);
            return task;
        }

        /// <summary>The layout and what it uses, at the same time; a connection problem is thrown.</summary>
        public async Task<Files> FetchAsync(string path)
        {
            var files = new Files { Layout = await GetAsync(path) };
            if (files.Layout == null) return files;

            files.HintsFile = SometimesFile(files.Layout) ?? GSTHD.Layout.RootSometimesHintsFile;
            var hints = GetAsync(files.HintsFile);

            // Templates' own templates too, a level at a time (a missing one is reported by CheckLayout)
            var level = TemplateFiles(files.Layout).ToList();
            while (level.Count > 0)
            {
                var downloaded = await Task.WhenAll(level.Select(GetAsync));
                for (int i = 0; i < level.Count; i++) files.Templates[level[i]] = downloaded[i];
                level = downloaded.Where(bytes => bytes != null).SelectMany(TemplateFiles)
                    .Distinct(StringComparer.OrdinalIgnoreCase).Where(t => !files.Templates.ContainsKey(t)).ToList();
            }
            files.Hints = await hints;
            // The general list otherwise, as Layout.LoadSometimesHints
            if (files.Hints == null && files.HintsFile != GSTHD.Layout.RootSometimesHintsFile)
                files.Hints = await GetAsync(files.HintsFile = GSTHD.Layout.RootSometimesHintsFile);
            return files;
        }

        /// <summary>Downloaded in the background, for the previews; problems are left for when one is shown.</summary>
        public void Prefetch(IEnumerable<string> paths)
        {
            foreach (string path in paths)
                FetchAsync(path).ContinueWith(task => task.Exception, TaskContinuationOptions.OnlyOnFaulted);
        }

        /// <summary>The layout as it would be shown, fitting in area; null if it cannot be loaded.</summary>
        public Layout LoadPreview(string path, Files files, System.Drawing.Size area, out System.Drawing.Size visible)
        {
            visible = System.Drawing.Size.Empty;
            return files.Layout == null ? null : form.LoadPreview(files.Layout, path, files.ReadTemplate, area, out visible);
        }

        // Each downloaded layout and template, as downloaded: a file still matching it was not customized
        internal const string DownloadedFile = "downloaded_layouts.json";

        /// <summary>
        /// Downloaded here, unchanged since (its templates too), and the repository has another version that this GSTHD
        /// can use. False if anything is unknown (not downloaded here, offline...).
        /// </summary>
        public async Task<bool> IsOutdatedAsync(string path)
        {
            try
            {
                if (!IsLayoutPath(path)) return false;
                var downloaded = ReadDownloaded();
                var local = LocalFiles(path);
                if (local == null || local.Any(file => !downloaded.TryGetValue(file.Key, out string fp) || fp != file.Value))
                    return false;

                var entry = (await ListAsync()).FirstOrDefault(e => string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase));
                if (entry == null || entry.TooNew) return false;

                var files = await FetchAsync(entry.Path);
                if (files.Layout == null) return false;
                var remote = files.Templates.Where(t => t.Value != null).Prepend(new KeyValuePair<string, byte[]>(path, files.Layout));
                return remote.Any(file => !local.TryGetValue(file.Key, out string fp) || fp != Fingerprint(Text(file.Value)));
            }
            catch (Exception)
            {
                return false;   // offline, unreadable files...: checked again at the next load
            }
        }

        // The layout and the templates it uses, with their fingerprints; null if one is missing or invalid
        private static Dictionary<string, string> LocalFiles(string path)
        {
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var pending = new Queue<string>(new[] { path });
            while (pending.Count > 0)
            {
                string file = pending.Dequeue();
                if (files.ContainsKey(file)) continue;
                if (!File.Exists(file)) return null;
                byte[] bytes = File.ReadAllBytes(file);
                string fp = Fingerprint(Text(bytes));
                if (fp == null) return null;
                files[file] = fp;
                foreach (string template in TemplateFiles(bytes)) pending.Enqueue(template);
            }
            return files;
        }

        // The JSON's SHA-256, formatting and line endings ignored; null if not JSON
        private static string Fingerprint(string json)
        {
            try
            {
                string compact = JToken.Parse(json).ToString(Formatting.None);
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    return string.Concat(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(compact)).Select(b => b.ToString("x2")));
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static Dictionary<string, string> ReadDownloaded()
        {
            var downloaded = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(DownloadedFile)) return downloaded;
            try
            {
                foreach (var file in JObject.Parse(File.ReadAllText(DownloadedFile)).Properties())
                    if (file.Value.Type == JTokenType.String) downloaded[file.Name] = (string)file.Value;
            }
            catch (Exception ex) when (ex is JsonException || ex is IOException || ex is UnauthorizedAccessException) { }
            return downloaded;
        }

        private static void Record(IEnumerable<KeyValuePair<string, byte[]>> files)
        {
            var downloaded = ReadDownloaded();
            foreach (var file in files) downloaded[file.Key] = Fingerprint(Text(file.Value));
            var json = new JObject(downloaded.OrderBy(f => f.Key, StringComparer.OrdinalIgnoreCase).Select(f => new JProperty(f.Key, f.Value)));
            try
            {
                File.WriteAllText(DownloadedFile, json.ToString());
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }   // only no update notice
        }

        private static void Show(IWin32Window owner, string text)
        {
            Dialogs.Show(owner, text, Config.ErrorMessageTitlePrefix, MessageBoxIcon.None);
        }

        internal static bool IsConnectionProblem(Exception ex)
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
