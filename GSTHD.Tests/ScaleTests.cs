using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace GSTHD.Tests
{
    /// <summary>The layouts' scale: settings.json's Scale (Menu → Scale…), no longer the layout's.</summary>
    [TestFixture]
    public class ScaleTests
    {
        private const string LayoutFile = "__test_scale.json";

        static string WriteLayout(JObject layoutSettings)
        {
            var label = new JObject
            {
                ["Name"] = "Title", ["Text"] = "Title", ["X"] = 10, ["Y"] = 10, ["Visible"] = true,
                ["FontName"] = "Segoe UI", ["FontSize"] = "20px", ["FontStyle"] = "Regular", ["FontColor"] = "White",
            };
            layoutSettings["Width"] = 300;
            layoutSettings["Height"] = 200;
            var layout = new JObject { ["AppSize"] = layoutSettings, ["Labels"] = new JArray(label) };
            File.WriteAllText(Path.Combine(TestFolder.Root, LayoutFile), layout.ToString());
            return LayoutFile;
        }

        static TransparentLabel FindLabel(AppSession session)
        {
            var label = session.Layout?.Controls.OfType<TransparentLabel>().FirstOrDefault(l => l.Text == "Title");
            Assert.That(label, Is.Not.Null, "The test layout did not load its label. Messages: " + string.Join(" | ", session.Messages));
            return label;
        }

        [TearDown]
        public void DeleteLayout()
        {
            File.Delete(Path.Combine(TestFolder.Root, LayoutFile));
        }

        [Test]
        public void LayoutScaleIsIgnored()
        {
            string layout = WriteLayout(new JObject { ["Scale"] = "50" });
            using (var session = new AppSession(layout, 1.0, layoutScale: 150))
            {
                var problems = new List<string>();
                if (session.Messages.Count > 0)
                    problems.Add("Messages: " + string.Join(" | ", session.Messages));
                float size = FindLabel(session).Font.Size;
                if (System.Math.Abs(size - 30) > 0.02)
                    problems.Add($"With settings.json's Scale at 150 and the layout's at 50, a 20px font should be 30 px (the layout's Scale ignored), it is {size} px.");
                if (session.Layout.Width != 420)   // without the 20 px of the former native frame (MainForm.SetSize)
                    problems.Add($"The 300 px wide layout should show 420 px at 150 % ((300 - 20) × 1.5), it shows {session.Layout.Width} px.");
                Assert.That(problems, Is.Empty, string.Join("\n", problems));
            }
        }

        [Test]
        public void SetScaleSavesAndReloads()
        {
            string layout = WriteLayout(new JObject());
            using (var session = new AppSession(layout, 1.0))
            {
                var problems = new List<string>();
                Point location = session.Form.Location;
                int width = session.Form.Width;

                session.Form.SetScale(200);
                AppSession.Pump();

                var settings = JObject.Parse(File.ReadAllText(Path.Combine(TestFolder.Root, "settings.json")));
                if ((int?)settings["Scale"] != 200)
                    problems.Add($"After choosing 200 %, settings.json's Scale should be 200, it is {settings["Scale"]}.");
                float size = FindLabel(session).Font.Size;
                if (System.Math.Abs(size - 40) > 0.02)
                    problems.Add($"After choosing 200 %, a 20px font should be 40 px, it is {size} px.");
                if (session.Layout.Width != 560)
                    problems.Add($"After choosing 200 %, the 300 px wide layout should show 560 px ((300 - 20) × 2), it shows {session.Layout.Width} px.");
                if (session.Form.Width <= width)
                    problems.Add($"After choosing 200 %, the window should be wider than {width} px, it is {session.Form.Width} px.");
                if (session.Form.Location != location)
                    problems.Add($"The window should stay at {location}, it moved to {session.Form.Location}.");
                if (session.Messages.Count > 0)
                    problems.Add("Messages: " + string.Join(" | ", session.Messages));
                Assert.That(problems, Is.Empty, string.Join("\n", problems));
            }
        }

        [TestCase("1", true)]
        [TestCase("85", true)]
        [TestCase("200", true)]
        [TestCase("0", false)]
        [TestCase("201", false)]
        [TestCase("", false)]
        [TestCase("abc", false)]
        public void DialogAcceptsOneTo200(string typed, bool accepted)
        {
            Assert.That(ScaleForm.TryParse(typed, out _), Is.EqualTo(accepted),
                $"The Scale window should {(accepted ? "accept" : "refuse")} \"{typed}\".");
        }
    }
}
