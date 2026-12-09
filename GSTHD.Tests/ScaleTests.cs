using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Newtonsoft.Json;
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

        static IEnumerable<TestCaseData> LayoutCases()
        {
            foreach (string layout in TestFolder.Layouts())
                yield return new TestCaseData(layout).SetArgDisplayNames(layout);
        }

        /// <summary>Every element marked, then the scale changed: the same marks after the layout is loaded again.</summary>
        [TestCaseSource(nameof(LayoutCases))]
        public void SetScaleKeepsMarks(string layout)
        {
            using (var session = new AppSession("Layouts/" + layout, 1.0))
            {
                Assert.That(session.Layout, Is.Not.Null, "The layout did not load. Messages: " + string.Join(" | ", session.Messages));
                Mark(session.Layout);

                var before = session.Layout.SaveState();
                var shownBefore = Shown(session.Layout);
                System.Threading.Thread.Sleep(30);

                session.Form.SetScale(150);
                AppSession.Pump();

                var problems = new List<string>();
                var after = session.Layout.SaveState();
                foreach (var mark in before)
                {
                    if (!after.TryGetValue(mark.Key, out object kept))
                    {
                        problems.Add($"{mark.Key}: missing after the scale change.");
                        continue;
                    }
                    if (mark.Value is ValueTuple<TimeSpan, bool> chrono && kept is ValueTuple<TimeSpan, bool> chronoAfter)
                    {
                        if (chronoAfter.Item2 != chrono.Item2 || chronoAfter.Item1 < chrono.Item1)
                            problems.Add($"{mark.Key}: was {(chrono.Item2 ? "running" : "stopped")} at {chrono.Item1}, " +
                                $"is {(chronoAfter.Item2 ? "running" : "stopped")} at {chronoAfter.Item1}.");
                        continue;
                    }
                    string was = JsonConvert.SerializeObject(mark.Value), now = JsonConvert.SerializeObject(kept);
                    if (was != now)
                        problems.Add($"{mark.Key}: was {was}, is {now} after the scale change.");
                }

                var shownAfter = Shown(session.Layout);
                if (shownAfter.Count != shownBefore.Count)
                    problems.Add($"{shownBefore.Count} elements shown before the scale change, {shownAfter.Count} after.");
                else
                    for (int i = 0; i < shownBefore.Count; i++)
                        if (shownBefore[i] != shownAfter[i])
                            problems.Add($"Shown differently after the scale change: {shownBefore[i]} → {shownAfter[i]}");

                // The window gives the focus to a text box after the reload: its text must not get selected
                foreach (var box in TextBoxes(session.Layout).Where(b => b.Text.Length > 0))
                {
                    SendMessage(box.Handle, WM_SETFOCUS, IntPtr.Zero, IntPtr.Zero);
                    if (box.SelectionLength > 0)
                        problems.Add($"Text box {box.Name}: its text \"{box.Text}\" gets selected when it takes the focus after the scale change.");
                    SendMessage(box.Handle, WM_KILLFOCUS, IntPtr.Zero, IntPtr.Zero);
                }

                if (session.Messages.Count > 0)
                    problems.Add("Messages: " + string.Join(" | ", session.Messages));
                Assert.That(problems, Is.Empty, string.Join("\n", problems));
            }
        }

        const int WM_SETFOCUS = 0x7, WM_KILLFOCUS = 0x8;
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        static IEnumerable<TextBox> TextBoxes(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is TextBox box) yield return box;
                foreach (var inner in TextBoxes(c)) yield return inner;
            }
        }

        // As a user would: one step on every element, a dungeon name, a place in each panel, text in each box
        static void Mark(Layout layout)
        {
            foreach (Control control in layout.Controls.Cast<Control>().ToList())
            {
                switch (control)
                {
                    case Medallion medallion:
                        medallion.IncrementState();
                        Input.Wheel(medallion, medallion.PointToScreen(new Point(medallion.Width / 2, medallion.Height / 2)), -120);
                        break;
                    case Song song:
                        song.IncrementState();
                        song.SongMarker.IncrementState();
                        break;
                    case IProgressibleElement element:
                        element.IncrementState();
                        break;
                    case DoubleItem doubleItem:
                        doubleItem.IncrementState();
                        break;
                    case PlaceTextBox _:
                        break;
                    case LayoutTextBox box:
                        box.Text = "kept " + box.Name;
                        break;
                    case WothPanel woth:
                        AddPlace(woth);
                        if (woth.ListWotH.Count > 0)
                        {
                            woth.ListWotH[0].ColorIndex = 2;
                            woth.ListWotH[0].listGossipStone.FirstOrDefault()?.IncrementState();
                        }
                        break;
                    case BarrenPanel barren:
                        AddPlace(barren);
                        if (barren.ListBarren.Count > 0) barren.ListBarren[0].ColorIndex = 1;
                        break;
                    case GoMode goMode:
                        Input.Click(goMode.GoModeImage, goMode.GoModeImage.PointToScreen(new Point(1, 1)), MouseButtons.Left);
                        break;
                    case Label label when label.Name == "label_Chrono":
                        Input.Click(label, label.PointToScreen(new Point(1, 1)), MouseButtons.Left);
                        break;
                }
            }
        }

        static void AddPlace(PanelWothBarren panel)
        {
            if (panel.NbMaxRows <= 0 || !panel.Entry.Visible) return;
            panel.Entry.Text = "Kokiri Forest";
            Input.Key(panel.Entry, Keys.Enter);
        }

        // What the user sees of each element (images by identity: ImageCache shares them), the chronometers aside
        static List<string> Shown(Control parent)
        {
            var shown = new List<string>();
            foreach (Control control in parent.Controls)
            {
                // Entry labels get a new random name
                string name = control.GetType().Name + (Guid.TryParse(control.Name, out _) ? "" : " " + control.Name);
                switch (control)
                {
                    case GoMode goMode:
                        shown.Add($"{name}: glow {(goMode.Image != null ? "on" : "off")}, " +
                            $"image #{(goMode.GoModeImage.Image == null ? 0 : RuntimeHelpers.GetHashCode(goMode.GoModeImage.Image))}");
                        break;
                    case PictureBox box:
                        shown.Add($"{name}: image #{(box.Image == null ? 0 : RuntimeHelpers.GetHashCode(box.Image))}");
                        break;
                    case Label label when label.Name != "label_Chrono":
                        shown.Add($"{name}: \"{label.Text}\" in {label.ForeColor.Name}");
                        break;
                    case TextBox box:
                        shown.Add($"{name}: \"{box.Text}\"");
                        break;
                }
                if (!(control is GoMode))
                    shown.AddRange(Shown(control));
            }
            return shown;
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
