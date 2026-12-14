using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace GSTHD.Tests
{
    /// <summary>The repository as a folder, as GitHub serves it: no network in the tests.</summary>
    class FolderLayoutRepository : ILayoutRepository
    {
        private readonly string folder;
        public bool Unreachable;

        public FolderLayoutRepository(string folder)
        {
            this.folder = folder;
        }

        public Task<byte[]> GetAsync(string path)
        {
            if (Unreachable) throw new WebException("No connection");
            string file = Path.Combine(folder, path.Replace('/', '\\'));
            return Task.FromResult(File.Exists(file) ? File.ReadAllBytes(file) : null);
        }
    }

    /// <summary>Menu → Layouts → Download…, without the window: the list, then one layout and its sometimes hints.</summary>
    [TestFixture]
    public class DownloadLayoutTests
    {
        private const string StartLayout = "__test_download_start.json";
        private const string LayoutPath = "Layouts/__test_download/Test.json";
        private const string HintsName = "Hints/__test_download";

        static string Root => TestFolder.Root;
        static string RepoFolder => Path.Combine(Root, "__test_download_repo");
        static string Local(string path) => Path.Combine(Root, path.Replace('/', '\\'));

        static string LayoutText(int width, string sometimes = HintsName) =>
            new JObject { ["Sometimes"] = sometimes, ["AppSize"] = new JObject { ["Width"] = width, ["Height"] = 200 } }.ToString();

        static string HintsText(string hint) => new JObject { ["Hints"] = new JArray(hint) }.ToString();

        private const string TemplatesFolder = "Templates/__test_download";
        private const string OuterTemplate = TemplatesFolder + "/outer.json";
        private const string InnerTemplate = TemplatesFolder + "/inner.json";

        // Its width comes from a template used by a template
        static string LayoutWithTemplates() => new JObject
        {
            ["AppSize"] = new JObject { ["Height"] = 200 },
            ["Groups"] = new JArray(new JObject { ["Name"] = "Outer", ["Template"] = OuterTemplate }),
        }.ToString();

        static string OuterTemplateText() =>
            new JObject { ["Groups"] = new JArray(new JObject { ["Name"] = "Inner", ["Template"] = InnerTemplate }) }.ToString();

        static string InnerTemplateText(int width) => new JObject { ["AppSize"] = new JObject { ["Width"] = width } }.ToString();

        static void WriteRepo(string path, string text)
        {
            string file = Path.Combine(RepoFolder, path.Replace('/', '\\'));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, text);
        }

        static void WriteIndex(params string[] paths)
        {
            WriteRepo("index.json", new JObject { ["version"] = 1, ["layouts"] = new JArray(paths.Select(p => new JObject { ["path"] = p })) }.ToString());
        }

        static void WriteLocal(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Local(path)));
            File.WriteAllText(Local(path), text);
        }

        /// <summary>Starts on a small layout, the repository being RepoFolder; the test files are removed afterwards.</summary>
        static void WithSession(bool answer, Action<AppSession, FolderLayoutRepository, List<string>> test)
        {
            var previous = LayoutDownloader.Repository;
            var repository = new FolderLayoutRepository(RepoFolder);
            File.WriteAllText(Path.Combine(Root, StartLayout), new JObject { ["AppSize"] = new JObject { ["Width"] = 300, ["Height"] = 200 } }.ToString());
            var problems = new List<string>();
            try
            {
                LayoutDownloader.Repository = repository;
                using (var session = new AppSession(StartLayout, 1.0) { Answer = answer })
                {
                    if (session.Layout == null)
                        Assert.Fail("The starting layout did not load: " + string.Join(" | ", session.Messages));
                    test(session, repository, problems);
                }
            }
            finally
            {
                LayoutDownloader.Repository = previous;
                File.Delete(Path.Combine(Root, StartLayout));
                if (Directory.Exists(RepoFolder)) Directory.Delete(RepoFolder, true);
                if (Directory.Exists(Local("Layouts/__test_download"))) Directory.Delete(Local("Layouts/__test_download"), true);
                if (Directory.Exists(Local(TemplatesFolder))) Directory.Delete(Local(TemplatesFolder), true);
                File.Delete(Local(HintsName + ".json"));
                File.Delete(Local(LayoutDownloader.DownloadedFile));
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        static bool Download(AppSession session)
        {
            bool loaded = new LayoutDownloader(session.Form).DownloadAsync(LayoutPath, session.Form).GetAwaiter().GetResult();
            AppSession.Pump();
            return loaded;
        }

        static void CheckLoaded(AppSession session, bool loaded, List<string> problems, int width)
        {
            if (!loaded || session.Layout == null || session.Layout.Settings.Width != width)
                problems.Add($"The downloaded layout (width {width}) should be shown. Messages: " + string.Join(" | ", session.Messages));
            if (session.Form.LocalSettings.ActiveLayout != LayoutPath)
                problems.Add($"The active layout should be \"{LayoutPath}\", it is \"{session.Form.LocalSettings.ActiveLayout}\".");
        }

        static void CheckFile(string path, string expected, string what, List<string> problems)
        {
            if (!File.Exists(Local(path)))
                problems.Add($"{what}: {path} is missing.");
            else if (File.ReadAllText(Local(path)) != expected)
                problems.Add($"{what}: {path} does not have the expected contents.");
        }

        [Test]
        public void ListKeepsOnlyLayoutsInsideTheInstall()
        {
            WithSession(false, (session, repository, problems) =>
            {
                WriteIndex("Layouts/Tensai/S9.json", "Layouts/Tensai/S10.json", "Layouts/A.json",
                    "../evil.json", "Layouts/../settings.json", "C:/evil.json", "Hints/x.json", "Layouts/x.txt", "Layouts\\x.json");
                var list = LayoutDownloader.ListAsync().GetAwaiter().GetResult().Select(entry => entry.Path);
                var expected = new[] { "Layouts/A.json", "Layouts/Tensai/S9.json", "Layouts/Tensai/S10.json" };
                if (!list.SequenceEqual(expected))
                    problems.Add($"Expected {string.Join(", ", expected)}, got {string.Join(", ", list)}.");
                if (LayoutDownloader.DisplayName("Layouts/Tensai/S10.json") != "Tensai/S10")
                    problems.Add("The name shown for Layouts/Tensai/S10.json should be Tensai/S10.");
            });
        }

        [Test]
        public void ListMarksLayoutsForANewerVersion()
        {
            WithSession(false, (session, repository, problems) =>
            {
                WriteRepo("index.json", @"{ ""version"": 3, ""layouts"": [
                    { ""path"": ""Layouts/Old.json"" },
                    { ""path"": ""Layouts/Groups.json"", ""version"": 3 },
                    { ""path"": ""Layouts/Future.json"", ""version"": 4 } ] }");
                var list = LayoutDownloader.ListAsync().GetAwaiter().GetResult()
                    .Select(entry => entry.Path + (entry.TooNew ? " (needs a newer version)" : ""));
                var expected = new[] { "Layouts/Future.json (needs a newer version)", "Layouts/Groups.json", "Layouts/Old.json" };
                if (!list.SequenceEqual(expected))
                    problems.Add($"Expected {string.Join(", ", expected)}, got {string.Join(", ", list)}.");
            });
        }

        [TestCase(false, "{ \"version\": 4, \"layouts\": [] }", "This list of layouts needs a newer version of GSTHD.")]
        [TestCase(true, null, "Could not get the list of layouts. Check your connection.")]
        [TestCase(false, null, "The list of layouts was not found.")]
        [TestCase(false, "oops", "The list of layouts is invalid.")]
        public void ListProblems(bool unreachable, string index, string expected)
        {
            WithSession(false, (session, repository, problems) =>
            {
                Directory.CreateDirectory(RepoFolder);
                if (index != null) WriteRepo("index.json", index);
                repository.Unreachable = unreachable;
                try
                {
                    LayoutDownloader.ListAsync().GetAwaiter().GetResult();
                    problems.Add($"Expected \"{expected}\", the list was read.");
                }
                catch (DownloadException ex)
                {
                    if (ex.Message != expected) problems.Add($"Expected \"{expected}\", got \"{ex.Message}\".");
                }
            });
        }

        [Test]
        public void NewLayoutWithItsHints()
        {
            WithSession(false, (session, repository, problems) =>
            {
                WriteRepo(LayoutPath, LayoutText(320));
                WriteRepo(HintsName + ".json", HintsText("A"));
                bool loaded = Download(session);
                CheckLoaded(session, loaded, problems, 320);
                CheckFile(LayoutPath, LayoutText(320), "Layout", problems);
                CheckFile(HintsName + ".json", HintsText("A"), "Sometimes hints", problems);
                if (session.Questions.Count > 0) problems.Add("No question expected, got: " + string.Join(" | ", session.Questions));
            });
        }

        [Test]
        public void TemplatesDownloadedWithTheLayout()
        {
            WithSession(false, (session, repository, problems) =>
            {
                WriteRepo(LayoutPath, LayoutWithTemplates());
                WriteRepo(OuterTemplate, OuterTemplateText());
                WriteRepo(InnerTemplate, InnerTemplateText(330));
                bool loaded = Download(session);
                CheckLoaded(session, loaded, problems, 330);
                CheckFile(OuterTemplate, OuterTemplateText(), "Template", problems);
                CheckFile(InnerTemplate, InnerTemplateText(330), "Template used by a template", problems);
                if (session.Questions.Count > 0) problems.Add("No question expected, got: " + string.Join(" | ", session.Questions));
            });
        }

        [Test]
        public void MissingFontsReported()
        {
            WithSession(false, (session, repository, problems) =>
            {
                // One missing font in the layout, one in its template, one installed (not listed)
                WriteRepo(LayoutPath, new JObject
                {
                    ["AppSize"] = new JObject
                    {
                        ["Height"] = 200,
                        ["DefaultLabels"] = new JObject { ["FontName"] = "GSTHD Test Font A" },
                        ["DefaultItems"] = new JObject { ["FontName"] = "Arial" },
                    },
                    ["Groups"] = new JArray(new JObject { ["Name"] = "Inner", ["Template"] = InnerTemplate }),
                }.ToString());
                WriteRepo(InnerTemplate, new JObject
                {
                    ["AppSize"] = new JObject
                    {
                        ["Width"] = 330,
                        ["DefaultPanelWoth"] = new JObject { ["LabelFontName"] = "GSTHD Test Font B" },
                    },
                }.ToString());
                bool loaded = Download(session);
                CheckLoaded(session, loaded, problems, 330);
                CheckMissingFonts(session.Messages, problems, "GSTHD Test Font A", "GSTHD Test Font B");
            });
        }

        /// <summary>One warning listing exactly these fonts.</summary>
        internal static void CheckMissingFonts(List<string> messages, List<string> problems, params string[] fonts)
        {
            string expected = "GSTHD: missing fonts: Fonts not installed:" + string.Concat(fonts.Select(f => $"\r\n  •  {f}")) +
                "\r\n\r\nDefault font will be used. Texts may be cut.";
            if (messages.Count != 1 || messages[0] != expected)
                problems.Add($"Expected one warning \"{expected}\", got: " + string.Join(" | ", messages));
        }

        [Test]
        public void DifferentTemplateKept()
        {
            WithSession(false, (session, repository, problems) =>
            {
                WriteRepo(LayoutPath, LayoutWithTemplates());
                WriteRepo(OuterTemplate, OuterTemplateText());
                WriteRepo(InnerTemplate, InnerTemplateText(330));
                WriteLocal(InnerTemplate, InnerTemplateText(340));
                bool loaded = Download(session);
                if (loaded || session.Layout.Settings.Width != 300)
                    problems.Add("Answered No to replacing a template: the previous layout should stay.");
                string question = $"Your template {InnerTemplate} is different from the downloaded one. Replace it?";
                if (session.Questions.Count != 1 || !session.Questions[0].Contains(question))
                    problems.Add($"Expected the question \"{question}\", got: " + string.Join(" | ", session.Questions));
                CheckFile(InnerTemplate, InnerTemplateText(340), "Answered No", problems);
                if (File.Exists(Local(LayoutPath)))
                    problems.Add("Answered No: the layout should not be written.");
            });
        }

        [Test]
        public void SameFilesNoQuestion()
        {
            WithSession(false, (session, repository, problems) =>
            {
                WriteRepo(LayoutPath, LayoutText(320));
                WriteRepo(HintsName + ".json", HintsText("A"));
                // Same contents, other formatting
                WriteLocal(LayoutPath, JObject.Parse(LayoutText(320)).ToString(Newtonsoft.Json.Formatting.None));
                WriteLocal(HintsName + ".json", JObject.Parse(HintsText("A")).ToString(Newtonsoft.Json.Formatting.None));
                bool loaded = Download(session);
                CheckLoaded(session, loaded, problems, 320);
                if (session.Questions.Count > 0) problems.Add("Same contents: no question expected, got: " + string.Join(" | ", session.Questions));
            });
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DifferentHintsAsked(bool replace)
        {
            WithSession(replace, (session, repository, problems) =>
            {
                WriteRepo(LayoutPath, LayoutText(320));
                WriteRepo(HintsName + ".json", HintsText("A"));
                WriteLocal(HintsName + ".json", HintsText("Mine"));
                bool loaded = Download(session);
                CheckLoaded(session, loaded, problems, 320);
                string question = $"Your sometimes hints list {HintsName}.json is different from the downloaded one. Replace it?";
                if (session.Questions.Count != 1 || !session.Questions[0].Contains(question))
                    problems.Add($"Expected the question \"{question}\", got: " + string.Join(" | ", session.Questions));
                CheckFile(HintsName + ".json", replace ? HintsText("A") : HintsText("Mine"),
                    replace ? "Answered Yes" : "Answered No", problems);
            });
        }

        [Test]
        public void DifferentLayoutKept()
        {
            WithSession(false, (session, repository, problems) =>
            {
                WriteRepo(LayoutPath, LayoutText(320));
                WriteLocal(LayoutPath, LayoutText(340));
                bool loaded = Download(session);
                if (loaded || session.Layout.Settings.Width != 300)
                    problems.Add("Answered No to replacing the layout: the previous layout should stay.");
                if (session.Questions.Count != 1 || !session.Questions[0].Contains("Test.json already exists in Layouts/__test_download. Replace it?"))
                    problems.Add("Expected the question \"Test.json already exists in Layouts/__test_download. Replace it?\", got: " + string.Join(" | ", session.Questions));
                CheckFile(LayoutPath, LayoutText(340), "Answered No", problems);
            });
        }

        [Test]
        public void InvalidLayoutNotWritten()
        {
            WithSession(true, (session, repository, problems) =>
            {
                WriteRepo(LayoutPath, "{ oops");
                bool loaded = Download(session);
                if (loaded || session.Layout.Settings.Width != 300)
                    problems.Add("An invalid layout was loaded.");
                if (File.Exists(Local(LayoutPath)))
                    problems.Add("An invalid layout was written into the install.");
                if (session.Messages.Count != 1 || !session.Messages[0].Contains("Invalid layout: " + LayoutPath))
                    problems.Add($"Expected one \"Invalid layout: {LayoutPath}\" message, got: " + string.Join(" | ", session.Messages));
            });
        }

        [Test]
        public void SometimesOutsideHintsIgnored()
        {
            WithSession(true, (session, repository, problems) =>
            {
                string settings = File.ReadAllText(Local("settings.json"));
                WriteRepo(LayoutPath, LayoutText(320, "settings"));
                WriteRepo("settings.json", "{ \"ActiveLayout\": \"evil\" }");
                bool loaded = Download(session);
                CheckLoaded(session, loaded, problems, 320);
                if (File.ReadAllText(Local("settings.json")).Contains("evil"))
                    problems.Add("A layout's \"Sometimes\" made the download overwrite settings.json.");
            });
        }

        [Test]
        public void Unreachable()
        {
            WithSession(true, (session, repository, problems) =>
            {
                repository.Unreachable = true;
                bool loaded = Download(session);
                if (loaded || session.Layout.Settings.Width != 300)
                    problems.Add("Nothing should be loaded without a connection.");
                if (session.Messages.Count != 1 || !session.Messages[0].Contains("Could not download __test_download/Test. Check your connection."))
                    problems.Add("Expected \"Could not download __test_download/Test. Check your connection.\", got: " + string.Join(" | ", session.Messages));
            });
        }

        // ---- Layout updates: noticed only for a layout downloaded here and left unchanged ----

        static bool IsOutdated(AppSession session) =>
            new LayoutDownloader(session.Form).IsOutdatedAsync(LayoutPath).GetAwaiter().GetResult();

        /// <summary>The layout, then the template it uses, changes in the repository.</summary>
        [Test]
        public void UpdateNoticedWhenUnchanged()
        {
            WithSession(true, (session, repository, problems) =>
            {
                WriteIndex(LayoutPath);
                WriteRepo(LayoutPath, LayoutWithTemplates());
                WriteRepo(OuterTemplate, OuterTemplateText());
                WriteRepo(InnerTemplate, InnerTemplateText(320));
                CheckLoaded(session, Download(session), problems, 320);
                if (IsOutdated(session))
                    problems.Add("Just downloaded: no update should be noticed.");

                WriteRepo(InnerTemplate, InnerTemplateText(330));
                if (!IsOutdated(session))
                    problems.Add("A template of the layout changed in the repository: the update should be noticed.");

                WriteRepo(InnerTemplate, InnerTemplateText(320));
                WriteRepo(LayoutPath, LayoutWithTemplates().Replace("200", "210"));
                if (!IsOutdated(session))
                    problems.Add("The layout changed in the repository: the update should be noticed.");

                // Formatting only: not a customization
                WriteLocal(LayoutPath, JToken.Parse(File.ReadAllText(Local(LayoutPath))).ToString(Newtonsoft.Json.Formatting.None));
                if (!IsOutdated(session))
                    problems.Add("The local layout was only reformatted: the update should still be noticed.");
            });
        }

        [Test]
        public void UpdateNotNoticedWhenCustomized()
        {
            WithSession(true, (session, repository, problems) =>
            {
                WriteIndex(LayoutPath);
                WriteRepo(LayoutPath, LayoutWithTemplates());
                WriteRepo(OuterTemplate, OuterTemplateText());
                WriteRepo(InnerTemplate, InnerTemplateText(320));
                CheckLoaded(session, Download(session), problems, 320);
                WriteRepo(LayoutPath, LayoutWithTemplates().Replace("200", "210"));

                WriteLocal(InnerTemplate, InnerTemplateText(325));
                if (IsOutdated(session))
                    problems.Add("The user changed a template of the layout: no update should be noticed.");

                WriteLocal(InnerTemplate, InnerTemplateText(320));
                WriteLocal(LayoutPath, LayoutWithTemplates().Replace("200", "205"));
                if (IsOutdated(session))
                    problems.Add("The user changed the layout: no update should be noticed.");
            });
        }

        [Test]
        public void UpdateNotNoticedWhenUnknown()
        {
            WithSession(true, (session, repository, problems) =>
            {
                WriteIndex(LayoutPath);
                WriteRepo(LayoutPath, LayoutText(320));
                WriteLocal(LayoutPath, LayoutText(310));
                if (IsOutdated(session))
                    problems.Add("Not downloaded with GSTHD (no record): no update should be noticed.");

                CheckLoaded(session, Download(session), problems, 320);
                WriteRepo(LayoutPath, LayoutText(330));
                repository.Unreachable = true;
                if (IsOutdated(session))
                    problems.Add("Offline: no update should be noticed.");

                repository.Unreachable = false;
                WriteRepo("index.json", new JObject
                {
                    ["version"] = 3,
                    ["layouts"] = new JArray(new JObject { ["path"] = LayoutPath, ["version"] = 99 }),
                }.ToString());
                if (IsOutdated(session))
                    problems.Add("The new version needs a newer GSTHD: no update should be noticed.");

                WriteIndex();
                if (IsOutdated(session))
                    problems.Add("No longer in the repository's list: no update should be noticed.");
            });
        }

        /// <summary>Through the window, as at startup: the active layout is marked, until it is downloaded again.</summary>
        [Test]
        public void UpdateShownThenCleared()
        {
            var previousFetch = UpdateCheck.Fetch;
            UpdateCheck.Fetch = () => Task.FromResult<string>(null);
            try
            {
                WithSession(true, (session, repository, problems) =>
                {
                    WriteIndex(LayoutPath);
                    WriteRepo(LayoutPath, LayoutText(320));
                    CheckLoaded(session, Download(session), problems, 320);
                    WriteRepo(LayoutPath, LayoutText(330));

                    session.Form.CheckForUpdate();
                    AppSession.Pump();
                    if (session.Form.OutdatedLayout != LayoutPath)
                        problems.Add($"The active layout should be shown as having an update, got \"{session.Form.OutdatedLayout}\".");

                    CheckLoaded(session, Download(session), problems, 330);
                    if (session.Form.OutdatedLayout != null)
                        problems.Add("Downloaded again: the update should no longer be shown.");
                });
            }
            finally
            {
                UpdateCheck.Fetch = previousFetch;
            }
        }
    }
}
