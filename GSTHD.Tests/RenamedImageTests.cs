using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace GSTHD.Tests
{
    /// <summary>Layouts and settings of 0.9.0 name images that were moved since: Resources\compatibility.json gives their new names.</summary>
    [TestFixture]
    public class RenamedImageTests
    {
        private const string LayoutFile = "__test_compatibility.json";
        private const string OldName = "__old_name_test.png";
        private const string UnknownName = "__unknown_test.png";

        static string Root => TestFolder.Root;

        [Test]
        public void OldNameFoundUnknownNameReported()
        {
            string resources = Path.Combine(Root, "Resources");
            string renamedPath = Path.Combine(resources, "compatibility.json");
            string renamed = File.Exists(renamedPath) ? File.ReadAllText(renamedPath) : null;
            string existing = Directory.GetFiles(resources, "*.png", SearchOption.AllDirectories)
                .Select(f => f.Substring(resources.Length + 1).Replace('\\', '/'))
                .First();

            var table = renamed == null ? new JObject() : JObject.Parse(renamed);
            table[OldName] = existing;
            File.WriteAllText(renamedPath, table.ToString());

            var layout = new JObject
            {
                ["AppSize"] = new JObject { ["Width"] = 300, ["Height"] = 200 },
                ["Items"] = new JArray(
                    Item("Renamed", 0, OldName),
                    Item("Unknown", 40, UnknownName)),
            };
            File.WriteAllText(Path.Combine(Root, LayoutFile), layout.ToString());

            var problems = new List<string>();
            try
            {
                ResourceFiles.Reset();
                using (var session = new AppSession(LayoutFile, 1.0, null))
                {
                    string messages = string.Join(" | ", session.Messages);
                    if (session.Layout == null)
                        problems.Add("The layout should load. Messages: " + messages);
                    if (messages.Contains(OldName))
                        problems.Add($"{OldName} is in compatibility.json (new name {existing}): it should be found, not reported missing. Messages: {messages}");
                    if (!messages.Contains(UnknownName))
                        problems.Add($"{UnknownName} is nowhere: it should be reported missing. Messages: {(messages == "" ? "none" : messages)}");
                }
            }
            finally
            {
                if (renamed == null) File.Delete(renamedPath);
                else File.WriteAllText(renamedPath, renamed);
                File.Delete(Path.Combine(Root, LayoutFile));
                ResourceFiles.Reset();
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        static JObject Item(string name, int x, string image) => new JObject
        {
            ["Name"] = name,
            ["X"] = x,
            ["Y"] = 0,
            ["Size"] = "32, 32",
            ["Visible"] = true,
            ["ImageCollection"] = new JArray(image),
        };
    }
}
