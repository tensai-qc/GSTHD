using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace GSTHD.Tests
{
    /// <summary>A layout that does not exist (any more): the window opens without one, with a short message.</summary>
    [TestFixture]
    public class MissingLayoutTests
    {
        private const string LayoutFile = "__test_missing_layout.json";

        static void WriteLayout()
        {
            var layout = new JObject { ["AppSize"] = new JObject { ["Width"] = 300, ["Height"] = 200 } };
            File.WriteAllText(Path.Combine(TestFolder.Root, LayoutFile), layout.ToString());
        }

        static void DeleteLayout()
        {
            File.Delete(Path.Combine(TestFolder.Root, LayoutFile));
        }

        static void CheckWithoutLayout(AppSession session, string when, List<string> problems)
        {
            if (session.Layout != null)
                problems.Add($"{when}: a layout is still shown, the window should be empty.");
            if (session.Form.Controls.OfType<Layout>().Any())
                problems.Add($"{when}: the previous layout is still in the window.");
            if (session.Messages.Count != 1 || !session.Messages[0].Contains("Layout not found: " + LayoutFile))
                problems.Add($"{when}: expected one \"Layout not found: {LayoutFile}\" message, got: " +
                    (session.Messages.Count == 0 ? "none" : string.Join(" | ", session.Messages)));
            if (session.Form.Size != new Size(Dpi.Px(354), Dpi.Px(611)))
                problems.Add($"{when}: the empty window is {session.Form.Size.Width} × {session.Form.Size.Height}, " +
                    $"expected {Dpi.Px(354)} × {Dpi.Px(611)}.");
            session.Messages.Clear();
        }

        [Test]
        public void MissingAtStartup()
        {
            DeleteLayout();
            var problems = new List<string>();
            using (var session = new AppSession(LayoutFile, 1.0))
            {
                CheckWithoutLayout(session, "At startup", problems);

                session.Form.Reload();
                AppSession.Pump();
                CheckWithoutLayout(session, "After Reload", problems);

                WriteLayout();
                session.Form.LoadLayout(LayoutFile);
                AppSession.Pump();
                if (session.Layout == null)
                    problems.Add("Load Layout of an existing layout, from the empty window: nothing was loaded.");
            }
            DeleteLayout();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void DeletedThenReloaded()
        {
            WriteLayout();
            var problems = new List<string>();
            using (var session = new AppSession(LayoutFile, 1.0))
            {
                var previous = session.Layout;
                if (previous == null)
                    Assert.Fail("The test layout did not load: " + string.Join(" | ", session.Messages));

                DeleteLayout();
                session.Form.Reload();
                AppSession.Pump();
                CheckWithoutLayout(session, "Layout deleted, then Reload", problems);
                if (!previous.IsDisposed)
                    problems.Add("Layout deleted, then Reload: the previous layout was not released.");
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }
    }
}
