using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace GSTHD.Tests
{
    /// <summary>"Groups": elements placed relative to their group, the group placed in the layout.</summary>
    [TestFixture]
    public class LayoutGroupTests
    {
        private const string LayoutFile = "__test_groups.json";

        static string Root => TestFolder.Root;

        static string AnyImage
        {
            get
            {
                string resources = Path.Combine(Root, "Resources");
                return Directory.GetFiles(resources, "*.png", SearchOption.AllDirectories)
                    .Select(f => f.Substring(resources.Length + 1).Replace('\\', '/'))
                    .First();
            }
        }

        static JObject Item(string name, object x, object y) => new JObject
        {
            ["Name"] = name,
            ["X"] = JToken.FromObject(x),
            ["Y"] = JToken.FromObject(y),
            ["Size"] = "32, 32",
            ["Visible"] = true,
            ["ImageCollection"] = new JArray(AnyImage),
        };

        static JObject Layout(JObject content)
        {
            var layout = new JObject { ["AppSize"] = new JObject { ["Width"] = 600, ["Height"] = 400 } };
            foreach (var property in content) layout[property.Key] = property.Value;
            return layout;
        }

        /// <summary>The items' positions, or the messages if any.</summary>
        static void Check(JObject layout, IEnumerable<Point> expectedItems, params string[] expectedMessages)
        {
            File.WriteAllText(Path.Combine(Root, LayoutFile), layout.ToString());
            var problems = new List<string>();
            try
            {
                using (var session = new AppSession(LayoutFile, 1.0))
                {
                    string messages = string.Join(" | ", session.Messages);
                    foreach (string text in expectedMessages)
                    {
                        if (!session.Messages.Exists(m => m.Contains(text)))
                            problems.Add($"Expected a message with \"{text}\", got: {(messages == "" ? "none" : messages)}");
                    }
                    if (expectedItems != null)
                    {
                        if (messages != "")
                            problems.Add("No message expected, got: " + messages);
                        var actual = session.Layout?.Controls.OfType<Item>().Select(c => c.Location).OrderBy(p => p.X).ThenBy(p => p.Y).ToList()
                            ?? new List<Point>();
                        var expected = expectedItems.OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
                        if (!actual.SequenceEqual(expected))
                            problems.Add($"Items expected at {string.Join(" ", expected)}, found at {string.Join(" ", actual)}");
                    }
                }
            }
            finally
            {
                File.Delete(Path.Combine(Root, LayoutFile));
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void ElementsPlacedRelativeToTheirGroup()
        {
            var layout = Layout(new JObject
            {
                ["Items"] = new JArray(Item("Alone", 5, 5)),
                ["Groups"] = new JArray(new JObject
                {
                    ["Name"] = "Rewards",
                    ["X"] = 100,
                    ["Y"] = "50",
                    ["Items"] = new JArray(Item("A", 0, 0), Item("B", "40", 10)),
                    ["Groups"] = new JArray(new JObject
                    {
                        ["Name"] = "Stones",
                        ["X"] = 0,
                        ["Y"] = 100,
                        ["Items"] = new JArray(Item("C", 20, 0)),
                    }),
                }),
            });
            Check(layout, new[] { new Point(5, 5), new Point(100, 50), new Point(140, 60), new Point(120, 150) });
        }

        [Test]
        public void SameNameInsideAndOutsideAGroupBothKept()
        {
            var layout = Layout(new JObject
            {
                ["Items"] = new JArray(Item("Sticks", 0, 0)),
                ["Groups"] = new JArray(new JObject { ["Name"] = "G", ["X"] = 200, ["Y"] = 0, ["Items"] = new JArray(Item("Sticks", 0, 0)) }),
            });
            Check(layout, new[] { new Point(0, 0), new Point(200, 0) });
        }

        [Test]
        public void HiddenGroupHidesItsElements()
        {
            var layout = Layout(new JObject
            {
                ["Groups"] = new JArray(
                    new JObject { ["Name"] = "Shown", ["X"] = 10, ["Y"] = 10, ["Items"] = new JArray(Item("A", 0, 0)) },
                    new JObject { ["Name"] = "Hidden", ["X"] = 50, ["Y"] = 10, ["Visible"] = "false", ["Items"] = new JArray(Item("B", 0, 0)) }),
            });
            Check(layout, new[] { new Point(10, 10) });
        }

        [Test]
        public void InvalidGroupPosition()
        {
            var layout = Layout(new JObject
            {
                ["Groups"] = new JArray(new JObject { ["Name"] = "Rewards", ["X"] = "abc", ["Y"] = 0, ["Items"] = new JArray(Item("A", 0, 0)) }),
            });
            Check(layout, null, "Rewards: invalid X (\"abc\")");
        }

        [Test]
        public void InvalidElementNamesItsGroup()
        {
            var layout = Layout(new JObject
            {
                ["Groups"] = new JArray(new JObject { ["Name"] = "Rewards", ["X"] = 0, ["Y"] = 0, ["Items"] = new JArray(Item("Sticks", "abc", 0)) }),
            });
            Check(layout, null, "Rewards › Sticks: invalid X (\"abc\")");
        }

        [Test]
        public void GroupsNotAList()
        {
            var layout = Layout(new JObject { ["Groups"] = new JObject { ["Name"] = "Rewards" } });
            Check(layout, null, "Groups: invalid format");
        }
    }
}
