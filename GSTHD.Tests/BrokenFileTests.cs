using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace GSTHD.Tests
{
    /// <summary>Files written by hand with a mistake: one short message, never a crash.</summary>
    [TestFixture]
    public class BrokenFileTests
    {
        private const string LayoutFile = "__test_broken.json";

        static string Root => TestFolder.Root;

        static void WriteLayout(string text)
        {
            File.WriteAllText(Path.Combine(Root, LayoutFile), text);
        }

        static string ValidLayout => new JObject { ["AppSize"] = new JObject { ["Width"] = 300, ["Height"] = 200 } }.ToString();

        /// <summary>The files are put back afterwards; the expected texts must each be in one of the messages.</summary>
        static void Check(string activeLayout, Action beforeStart, bool layoutLoads, params string[] expected)
        {
            string settingsPath = Path.Combine(Root, "settings.json");
            string placesPath = Path.Combine(Root, "oot_places.json");
            string settings = File.ReadAllText(settingsPath);
            string places = File.ReadAllText(placesPath);
            var problems = new List<string>();
            try
            {
                using (var session = new AppSession(activeLayout, 1.0, beforeStart))
                {
                    string messages = string.Join(" | ", session.Messages);
                    foreach (string text in expected)
                    {
                        if (!session.Messages.Exists(m => m.Contains(text)))
                            problems.Add($"Expected a message with \"{text}\", got: {(messages == "" ? "none" : messages)}");
                    }
                    if (layoutLoads && session.Layout == null)
                        problems.Add("The layout should still load, it did not. Messages: " + messages);
                    if (!layoutLoads && session.Layout != null)
                        problems.Add("A layout was loaded, the window should be empty.");
                }
            }
            finally
            {
                File.WriteAllText(settingsPath, settings);
                File.WriteAllText(placesPath, places);
                File.Delete(Path.Combine(Root, LayoutFile));
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void LayoutValueOfTheWrongType()
        {
            var item = new JObject { ["Name"] = "Sticks", ["X"] = "abc", ["Y"] = 0, ["Size"] = "32, 32", ["Visible"] = true };
            var layout = JObject.Parse(ValidLayout);
            layout["Items"] = new JArray(item);
            WriteLayout(layout.ToString());
            Check(LayoutFile, null, false, "Invalid layout: " + LayoutFile, "Sticks: invalid X (\"abc\")");
        }

        [Test]
        public void LayoutValueOfTheWrongTypeInDefaults()
        {
            var layout = JObject.Parse(ValidLayout);
            layout["AppSize"]["DefaultItems"] = new JObject { ["FontStyle"] = "Bolder" };
            layout["Items"] = new JArray(new JObject { ["Name"] = "Sticks", ["X"] = 0, ["Y"] = 0, ["Size"] = "32, 32", ["Visible"] = true });
            WriteLayout(layout.ToString());
            Check(LayoutFile, null, false, "Sticks: invalid FontStyle (\"Bolder\"), from a Default section");
        }

        [Test]
        public void LayoutSectionNotAList()
        {
            var layout = JObject.Parse(ValidLayout);
            layout["Items"] = new JObject { ["Name"] = "Sticks" };
            WriteLayout(layout.ToString());
            Check(LayoutFile, null, false, "Items: invalid format");
        }

        [Test]
        public void LayoutNotJson()
        {
            WriteLayout("{ \"AppSize\": oops");
            Check(LayoutFile, null, false, "Invalid layout: " + LayoutFile, "Not valid JSON (line 1)");
        }

        [Test]
        public void LabelFontNotInstalled()
        {
            var layout = JObject.Parse(ValidLayout);
            layout["Labels"] = new JArray(new JObject
            {
                ["Text"] = "Label", ["X"] = 0, ["Y"] = 0, ["Visible"] = true,
                ["FontName"] = "No Such Font", ["FontSize"] = 10, ["FontStyle"] = "Bold", ["FontColor"] = "White",
            });
            WriteLayout(layout.ToString());
            Check(LayoutFile, null, true);
        }

        [Test]
        public void NoLayoutChosen()
        {
            // No message: the window shows how to get a layout
            var problems = new List<string>();
            using (var session = new AppSession("", 1.0))
            {
                if (session.Messages.Count > 0)
                    problems.Add("No message expected, got: " + string.Join(" | ", session.Messages));
                if (session.Layout != null)
                    problems.Add("A layout was loaded, the window should show the download page.");
                if (!session.Form.Controls.OfType<NoLayoutPage>().Any())
                    problems.Add("The window should show the download page.");
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void SettingsValueOfTheWrongType()
        {
            WriteLayout(ValidLayout);
            Check(LayoutFile, () =>
            {
                string path = Path.Combine(Root, "settings.json");
                var settings = JObject.Parse(File.ReadAllText(path));
                settings["DefaultWothGossipStoneCount"] = "five";
                File.WriteAllText(path, settings.ToString());
            }, true, "settings.json: invalid DefaultWothGossipStoneCount (\"five\")");
        }

        [Test]
        public void SettingsNotJson()
        {
            Check(LayoutFile, () => File.WriteAllText(Path.Combine(Root, "settings.json"), "{ \"ActiveLayout\": oops"),
                false, "Invalid file: settings.json (line 1)");
        }

        [Test]
        public void PlacesMissing()
        {
            WriteLayout(ValidLayout);
            Check(LayoutFile, () => File.Delete(Path.Combine(Root, "oot_places.json")), true, "File not found: oot_places.json");
        }
    }
}
