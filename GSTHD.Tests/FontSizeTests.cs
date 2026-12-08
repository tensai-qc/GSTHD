using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace GSTHD.Tests
{
    /// <summary>Font sizes: 13 or "13" (points, as always), "13pt", "13.5pt", "18px" (pixels at 100 %).</summary>
    [TestFixture]
    public class FontSizeTests
    {
        private const string LayoutFile = "__test_fontsize.json";

        static string WriteLayout(int layoutScale, JToken fontSize)
        {
            var label = new JObject
            {
                ["Name"] = "Title", ["Text"] = "Title", ["X"] = 10, ["Y"] = 10, ["Visible"] = true,
                ["FontName"] = "Segoe UI", ["FontSize"] = fontSize, ["FontStyle"] = "Regular", ["FontColor"] = "White",
            };
            var layout = new JObject
            {
                ["AppSize"] = new JObject { ["Width"] = 300, ["Height"] = 200, ["Scale"] = layoutScale },
                ["Labels"] = new JArray(label),
            };
            File.WriteAllText(Path.Combine(TestFolder.Root, LayoutFile), layout.ToString());
            return LayoutFile;
        }

        // Points: rounded to whole pixels at 100 % (13 pt: 17 px, 13.5 pt: 18 px, 12 pt: 16 px), then scaled
        [TestCase(13, 100, 1.0, 17)]
        [TestCase("13", 100, 1.0, 17)]
        [TestCase("13pt", 100, 1.0, 17)]
        [TestCase("13.5pt", 100, 1.0, 18)]
        [TestCase("13.5 PT", 100, 1.0, 18)]
        [TestCase("18px", 100, 1.0, 18)]
        [TestCase("13pt", 100, 1.25, 21)]
        [TestCase("20px", 100, 1.25, 25)]
        [TestCase("12pt", 50, 1.0, 8)]
        [TestCase("18px", 50, 1.0, 9)]
        [TestCase("18px", 50, 1.5, 14)]
        public void SizeInPointsOrPixels(object fontSize, int layoutScale, double displayScale, int expectedPixels)
        {
            string layout = WriteLayout(layoutScale, JToken.FromObject(fontSize));
            try
            {
                using (var session = new AppSession(layout, displayScale))
                {
                    var label = session.Layout?.Controls.OfType<TransparentLabel>().FirstOrDefault(l => l.Text == "Title");
                    Assert.That(label, Is.Not.Null, "The test layout did not load its label. Messages: " + string.Join(" | ", session.Messages));
                    Assert.That(label.Font.Size, Is.EqualTo(expectedPixels).Within(0.02),
                        $"\"FontSize\": {JToken.FromObject(fontSize).ToString(Formatting.None)} at Scale {layoutScale} and display " +
                        $"{displayScale * 100} % should give a {expectedPixels} px font, got {label.Font.Size} px.");
                }
            }
            finally
            {
                File.Delete(Path.Combine(TestFolder.Root, LayoutFile));
            }
        }

        [TestCase("17pz")]
        [TestCase("big")]
        [TestCase("-3")]
        [TestCase(-3)]
        public void InvalidSizeShortMessage(object fontSize)
        {
            string layout = WriteLayout(100, JToken.FromObject(fontSize));
            try
            {
                using (var session = new AppSession(layout, 1.0))
                {
                    string expected = $"Title: invalid FontSize ({JToken.FromObject(fontSize).ToString(Formatting.None)})";
                    Assert.That(session.Messages.Count == 1 && session.Messages[0].Contains(expected),
                        $"Expected one message with \"{expected}\", got: " + string.Join(" | ", session.Messages));
                }
            }
            finally
            {
                File.Delete(Path.Combine(TestFolder.Root, LayoutFile));
            }
        }

        [Test]
        public void SettingsKeepTheirFormat()
        {
            var problems = new System.Collections.Generic.List<string>();
            void Check(string written, string expected)
            {
                var label = JsonConvert.DeserializeObject<MedallionLabel>("{ \"FontSize\": " + written + " }");
                string saved = JObject.FromObject(label)["FontSize"].ToString(Formatting.None);
                if (saved != expected)
                    problems.Add($"settings.json's \"FontSize\": {written} should be saved as {expected}, it is saved as {saved}.");
            }
            Check("8", "8");
            Check("\"8\"", "8");
            Check("\"9.5pt\"", "\"9.5pt\"");
            Check("\"12px\"", "\"12px\"");
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }
    }
}
