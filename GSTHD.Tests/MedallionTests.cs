using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace GSTHD.Tests
{
    [TestFixture]
    public class MedallionTests
    {
        private const string LayoutFile = "__test_medallion.json";

        static string WriteLayout(JObject layoutSettings, JObject label)
        {
            var medallion = new JObject { ["Name"] = "Medallion", ["X"] = 10, ["Y"] = 10, ["Size"] = "32, 32", ["Visible"] = true };
            if (label != null) medallion["Label"] = label;

            layoutSettings["Width"] = 300;
            layoutSettings["Height"] = 200;
            var layout = new JObject { ["AppSize"] = layoutSettings, ["Medallions"] = new JArray(medallion) };
            File.WriteAllText(Path.Combine(TestFolder.Root, LayoutFile), layout.ToString());
            return LayoutFile;
        }

        static void WithSettings(Action<JObject> change, Action test)
        {
            string path = Path.Combine(TestFolder.Root, "settings.json");
            string original = File.ReadAllText(path);
            try
            {
                var settings = JObject.Parse(original);
                change(settings);
                File.WriteAllText(path, settings.ToString());
                test();
            }
            finally
            {
                File.WriteAllText(path, original);
                File.Delete(Path.Combine(TestFolder.Root, LayoutFile));
            }
        }

        static Medallion FindMedallion(AppSession session)
        {
            var medallion = session.Layout?.Controls.OfType<Medallion>().FirstOrDefault();
            Assert.That(medallion, Is.Not.Null, "The test layout did not load its medallion. Messages: " + string.Join(" | ", session.Messages));
            return medallion;
        }

        [TestCase(100)]
        [TestCase(50)]
        public void DefaultFontSizeFollowsLayoutScale(int layoutScale)
        {
            WithSettings(
                settings => settings["DefaultDungeonNames"] = new JObject
                {
                    ["TextCollection"] = new JArray("A", "B"),
                    ["DefaultValue"] = 0,
                    ["FontName"] = "Consolas",
                    ["FontSize"] = 8,
                    ["FontStyle"] = "Bold",
                },
                () =>
                {
                    string layout = WriteLayout(new JObject { ["Scale"] = layoutScale }, null);
                    using (var session = new AppSession(layout, 1.0))
                    {
                        var label = FindMedallion(session).SelectedDungeon;
                        int expectedSize = (int)System.Math.Round(8 * layoutScale / 100.0);
                        using (var expected = Dpi.CreateFont("Consolas", expectedSize, FontStyle.Bold))
                        {
                            Assert.That(label.Font.Size, Is.EqualTo(expected.Size).Within(0.01),
                                $"At Scale {layoutScale}, the dungeon name's font should be the size {expectedSize} font " +
                                $"(settings.json's size 8 × {layoutScale} %), it is {label.Font.Size} instead.");
                        }
                    }
                });
        }

        [TestCase(false, "A")]
        [TestCase(true, "C")]
        public void WraparoundComesFromTheMenu(bool menuWraparound, string expectedName)
        {
            WithSettings(
                settings =>
                {
                    settings["InvertScrollWheel"] = false;
                    var names = (JObject)settings["DefaultDungeonNames"] ?? new JObject();
                    names["Wraparound"] = menuWraparound;
                    settings["DefaultDungeonNames"] = names;
                },
                () =>
                {
                    var layoutNames = new JObject { ["Wraparound"] = (!menuWraparound).ToString().ToLower() };
                    var label = new JObject
                    {
                        ["TextCollection"] = new JArray("A", "B", "C"),
                        ["DefaultValue"] = 0,
                        ["Wraparound"] = !menuWraparound,
                    };
                    string layout = WriteLayout(new JObject { ["DefaultDungeonNames"] = layoutNames }, label);
                    using (var session = new AppSession(layout, 1.0))
                    {
                        var medallion = FindMedallion(session);
                        var screen = medallion.PointToScreen(new Point(medallion.Width / 2, medallion.Height / 2));
                        Input.Wheel(medallion, screen, 120);

                        Assert.That(medallion.SelectedDungeon.Text, Is.EqualTo(expectedName),
                            $"With the menu's Wraparound {(menuWraparound ? "on" : "off")} (the layout saying the opposite), " +
                            $"scrolling up from \"A\" should give \"{expectedName}\", it gives \"{medallion.SelectedDungeon.Text}\".");
                    }
                });
        }
    }
}
