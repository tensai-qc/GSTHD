using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace GSTHD.Tests
{
    /// <summary>Menu → Layouts → Import Layout File…, after the file dialog: copied into Layouts, then loaded.</summary>
    [TestFixture]
    public class ImportLayoutTests
    {
        private const string StartLayout = "__test_import_start.json";
        private const string FileName = "__test_import.json";
        private const string Copied = "Layouts/" + FileName;

        static string Root => TestFolder.Root;
        static string Outside => Path.Combine(Root, "__test_import_source");
        static string Source => Path.Combine(Outside, FileName);
        static string CopiedPath => Path.Combine(Root, "Layouts", FileName);

        static string LayoutText(int width) =>
            new JObject { ["AppSize"] = new JObject { ["Width"] = width, ["Height"] = 200 } }.ToString();

        /// <summary>Starts on a small layout, imports Source, then removes the test files.</summary>
        static void Import(string sourceText, string existingText, bool answer, Action<AppSession, List<string>> check)
        {
            Directory.CreateDirectory(Outside);
            File.WriteAllText(Path.Combine(Root, StartLayout), LayoutText(300));
            File.WriteAllText(Source, sourceText);
            if (existingText != null) File.WriteAllText(CopiedPath, existingText);
            var problems = new List<string>();
            try
            {
                using (var session = new AppSession(StartLayout, 1.0) { Answer = answer })
                {
                    if (session.Layout == null)
                        Assert.Fail("The starting layout did not load: " + string.Join(" | ", session.Messages));
                    session.Form.ImportLayout(Source);
                    AppSession.Pump();
                    check(session, problems);
                }
            }
            finally
            {
                File.Delete(Path.Combine(Root, StartLayout));
                File.Delete(CopiedPath);
                Directory.Delete(Outside, true);
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        static void CheckLoaded(AppSession session, List<string> problems, int width)
        {
            if (session.Layout == null || session.Layout.Settings.Width != width)
                problems.Add($"The imported layout (width {width}) is not the one shown.");
            if (session.Form.LocalSettings.ActiveLayout != Copied)
                problems.Add($"The active layout should be \"{Copied}\", it is \"{session.Form.LocalSettings.ActiveLayout}\".");
            if (session.Messages.Count > 0)
                problems.Add("Unexpected message: " + string.Join(" | ", session.Messages));
        }

        static void CheckNotLoaded(AppSession session, List<string> problems)
        {
            if (session.Layout == null || session.Layout.Settings.Width != 300)
                problems.Add("The previous layout should still be shown.");
            if (session.Form.LocalSettings.ActiveLayout != StartLayout)
                problems.Add($"The active layout should still be \"{StartLayout}\", it is \"{session.Form.LocalSettings.ActiveLayout}\".");
        }

        [Test]
        public void NewLayout()
        {
            Import(LayoutText(320), null, false, (session, problems) =>
            {
                if (!File.Exists(CopiedPath) || File.ReadAllText(CopiedPath) != LayoutText(320))
                    problems.Add("The file was not copied into Layouts.");
                if (session.Questions.Count > 0)
                    problems.Add("No question expected, got: " + string.Join(" | ", session.Questions));
                CheckLoaded(session, problems, 320);
            });
        }

        [Test]
        public void ExistingLayoutReplaced()
        {
            Import(LayoutText(320), LayoutText(340), true, (session, problems) =>
            {
                if (session.Questions.Count != 1 || !session.Questions[0].Contains(FileName + " already exists in Layouts. Replace it?"))
                    problems.Add("Expected the question \"" + FileName + " already exists in Layouts. Replace it?\", got: " + string.Join(" | ", session.Questions));
                if (File.ReadAllText(CopiedPath) != LayoutText(320))
                    problems.Add("Answered Yes: the file in Layouts was not replaced.");
                CheckLoaded(session, problems, 320);
            });
        }

        [Test]
        public void ExistingLayoutKept()
        {
            Import(LayoutText(320), LayoutText(340), false, (session, problems) =>
            {
                if (session.Questions.Count != 1)
                    problems.Add("Expected one question, got: " + string.Join(" | ", session.Questions));
                if (File.ReadAllText(CopiedPath) != LayoutText(340))
                    problems.Add("Answered No: the file in Layouts was changed.");
                CheckNotLoaded(session, problems);
            });
        }

        [Test]
        public void ExistingLayoutWithOtherCase()
        {
            string upper = FileName.ToUpperInvariant();
            Directory.CreateDirectory(Outside);
            File.WriteAllText(Path.Combine(Root, "Layouts", upper), LayoutText(340));
            Import(LayoutText(320), null, true, (session, problems) =>
            {
                if (session.Questions.Count != 1 || !session.Questions[0].Contains(upper + " already exists in Layouts"))
                    problems.Add($"Expected the question to name the existing file, {upper}, got: " + string.Join(" | ", session.Questions));
                if (session.Form.LocalSettings.ActiveLayout != "Layouts/" + upper)
                    problems.Add($"The active layout should keep the existing file's name, \"Layouts/{upper}\", it is \"{session.Form.LocalSettings.ActiveLayout}\".");
            });
        }

        [Test]
        public void MissingFontsReportedOnce()
        {
            string layout = new JObject
            {
                ["AppSize"] = new JObject
                {
                    ["Width"] = 320, ["Height"] = 200,
                    ["DefaultLabels"] = new JObject { ["FontName"] = "GSTHD Test Font A" },
                },
            }.ToString();
            Import(layout, null, false, (session, problems) =>
            {
                if (session.Layout == null || session.Layout.Settings.Width != 320)
                    problems.Add("The imported layout should be shown anyway.");
                DownloadLayoutTests.CheckMissingFonts(session.Messages, problems, "GSTHD Test Font A");

                // Loaded again from the menu: already said
                session.Messages.Clear();
                session.Form.LoadLayout(Copied);
                AppSession.Pump();
                if (session.Messages.Count > 0)
                    problems.Add("Load Layout of a layout already imported: no warning expected, got: " + string.Join(" | ", session.Messages));
            });
        }

        [Test]
        public void InvalidLayoutNotCopied()
        {
            Import("{ oops", null, false, (session, problems) =>
            {
                if (File.Exists(CopiedPath))
                    problems.Add("An invalid layout was copied into Layouts.");
                if (session.Messages.Count != 1 || !session.Messages[0].Contains("Invalid layout"))
                    problems.Add("Expected one \"Invalid layout\" message, got: " + string.Join(" | ", session.Messages));
                CheckNotLoaded(session, problems);
            });
        }
    }
}
