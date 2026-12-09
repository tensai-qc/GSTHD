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
    /// <summary>The layouts' scale: settings.json's Scale (Menu → Settings → Size → Scale…), no longer the layout's.</summary>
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

        const int WM_NCHITTEST = 0x84, WM_SETCURSOR = 0x20, WM_NCLBUTTONDOWN = 0xA1, WM_MOUSEMOVE = 0x200, WM_LBUTTONUP = 0x202;
        const int HTLEFT = 10, HTRIGHT = 11, HTBOTTOMRIGHT = 17;

        static IntPtr Pack(Point p) => (IntPtr)((p.Y << 16) | (p.X & 0xFFFF));

        static int HitTest(IntPtr window, Point screen) =>
            SendMessage(window, WM_NCHITTEST, IntPtr.Zero, Pack(screen)).ToInt32();

        // As the mouse: pressed just outside an edge, moved by (dx, dy); the window's bounds during the drag. No pumping
        // until the release: the real mouse cannot move the captured window meanwhile.
        static Rectangle Drag(MainForm form, int edge, Point from, int dx, int dy)
        {
            SendMessage(form.ResizeFrame.Handle, WM_NCLBUTTONDOWN, (IntPtr)edge, Pack(from));
            Point to = form.PointToClient(new Point(from.X + dx, from.Y + dy));
            SendMessage(form.Handle, WM_MOUSEMOVE, (IntPtr)1, Pack(to));
            return form.Bounds;
        }

        static void Release(Form form)
        {
            SendMessage(form.Handle, WM_LBUTTONUP, IntPtr.Zero, IntPtr.Zero);
            AppSession.Pump();
        }

        static int SavedScale() =>
            (int)JObject.Parse(File.ReadAllText(Path.Combine(TestFolder.Root, "settings.json")))["Scale"];

        [Test]
        public void WarningsShownOnceAcrossScaleChanges()
        {
            string layout = WriteLayout(new JObject { ["BackgroundImage"] = "__missing_for_test.png" });
            using (var session = new AppSession(layout, 1.0))
            {
                var problems = new List<string>();
                AppSession.Pump();
                int atLoad = session.Messages.Count(m => m.Contains("__missing_for_test.png"));
                if (atLoad != 1)
                    problems.Add($"Loading a layout with a missing image: 1 warning expected, {atLoad} shown.");

                session.Form.SetScale(120);
                AppSession.Pump();
                session.Form.SetScale(90);
                AppSession.Pump();
                int afterScale = session.Messages.Count(m => m.Contains("__missing_for_test.png"));
                if (afterScale != atLoad)
                    problems.Add($"Changing the scale twice: no new warning expected, {afterScale - atLoad} more shown.");

                session.Form.Reload();
                AppSession.Pump();
                int afterReload = session.Messages.Count(m => m.Contains("__missing_for_test.png"));
                if (afterReload != afterScale + 1)
                    problems.Add($"Reload: the warning should be shown again (files may have changed), {afterReload - afterScale} shown.");
                Assert.That(problems, Is.Empty, string.Join("\n", problems));
            }
        }

        [Test]
        public void EdgesAreResizeZones()
        {
            string layout = WriteLayout(new JObject());
            using (var session = new AppSession(layout, 1.0))
            {
                var problems = new List<string>();
                Form frame = session.Form.ResizeFrame;
                Assert.That(frame != null && frame.Visible, "No band around the window to resize it.");

                Rectangle w = session.Form.Bounds;
                int b = EdgeResize.Border, middleX = w.Left + w.Width / 2, middleY = w.Top + w.Height / 2;
                if (frame.Bounds != Rectangle.Inflate(w, b, b))
                    problems.Add($"The band should surround the window by {b} px ({Rectangle.Inflate(w, b, b)}), it is at {frame.Bounds}.");

                // Just outside the window, as native windows
                var outside = new (string where, Point point, int hit)[]
                {
                    ("right", new Point(w.Right + 1, middleY), 11),
                    ("left", new Point(w.Left - 2, middleY), 10),
                    ("bottom", new Point(middleX, w.Bottom + 1), 15),
                    ("top", new Point(middleX, w.Top - 2), 12),
                    ("bottom right corner", new Point(w.Right + 1, w.Bottom + 1), 17),
                    ("left, near the bottom", new Point(w.Left - 2, w.Bottom - 2 * b), 16),
                    ("top, near the right", new Point(w.Right - 2 * b, w.Top - 2), 14),
                };
                foreach (var e in outside)
                {
                    int hit = HitTest(frame.Handle, e.point);
                    if (hit != e.hit)
                        problems.Add($"Outside the window, {e.where}: hit-test {hit}, expected {e.hit}.");
                    if (!frame.Region.IsVisible(frame.PointToClient(e.point)))
                        problems.Add($"Outside the window, {e.where}: not in the band (the mouse would not reach it).");
                }
                if (frame.Region.IsVisible(frame.PointToClient(new Point(middleX, middleY))))
                    problems.Add("The band covers the inside of the window.");

                // Inside, the window's own edges are left alone
                var inside = new (string where, Point point, int hit)[]
                {
                    ("right edge", new Point(w.Right - 2, middleY), 1),
                    ("bottom edge", new Point(middleX, w.Bottom - 2), 1),
                    ("top edge, title bar", new Point(w.Left + 30, w.Top + 1), 2),
                };
                foreach (var e in inside)
                {
                    int hit = HitTest(session.Form.Handle, e.point);
                    if (hit != e.hit)
                        problems.Add($"Inside the window, {e.where}: hit-test {hit}, expected {e.hit} (no resizing inside).");
                }
                var reached = Input.HitTest(session.Form, new Point(w.Right - 2, middleY));
                if (reached != session.Layout)
                    problems.Add($"A click just inside the right edge should reach the layout, it reaches {reached?.Name ?? "nothing"}.");

                // The resize cursors (Windows shows them only for windows with a sizing frame)
                var cursors = new (int hit, Cursor cursor)[] { (10, Cursors.SizeWE), (15, Cursors.SizeNS), (17, Cursors.SizeNWSE), (16, Cursors.SizeNESW) };
                foreach (var c in cursors)
                {
                    Cursor.Current = Cursors.Default;
                    IntPtr handled = SendMessage(frame.Handle, WM_SETCURSOR, frame.Handle, (IntPtr)((WM_MOUSEMOVE << 16) | c.hit));
                    if (handled != (IntPtr)1 || Cursor.Current != c.cursor)
                        problems.Add($"Over the edge {c.hit}: the cursor should be {c.cursor}, it is {Cursor.Current}.");
                }
                Cursor.Current = Cursors.Default;

                // The band follows the window
                session.Form.Location = new Point(w.Left + 50, w.Top + 30);
                AppSession.Pump();
                Rectangle moved = Rectangle.Inflate(session.Form.Bounds, b, b);
                if (frame.Bounds != moved)
                    problems.Add($"Window moved: the band should follow ({moved}), it is at {frame.Bounds}.");
                Assert.That(problems, Is.Empty, string.Join("\n", problems));
            }
        }

        [Test]
        public void ResizingCanBeTurnedOff()
        {
            string layout = WriteLayout(new JObject());
            using (var session = new AppSession(layout, 1.0))
            {
                var problems = new List<string>();
                var form = session.Form;
                if (!form.LocalSettings.ResizeByEdges)
                    problems.Add("Resizable Window should be on by default.");

                form.LocalSettings.ResizeByEdges = false;
                form.UpdateSettings();
                AppSession.Pump();
                if (form.ResizeFrame != null && form.ResizeFrame.Visible)
                    problems.Add("Resizable Window turned off: the band around the window should be gone.");
                form.Location = new Point(form.Left + 20, form.Top);
                AppSession.Pump();
                if (form.ResizeFrame != null && form.ResizeFrame.Visible)
                    problems.Add("Resizable Window turned off, window moved: the band should not come back.");

                form.LocalSettings.ResizeByEdges = true;
                form.UpdateSettings();
                AppSession.Pump();
                if (form.ResizeFrame == null || !form.ResizeFrame.Visible)
                    problems.Add("Resizable Window turned on again: the band around the window should be back.");
                else if (form.ResizeFrame.Bounds != Rectangle.Inflate(form.Bounds, EdgeResize.Border, EdgeResize.Border))
                    problems.Add($"Turned on again: the band should surround the window, it is at {form.ResizeFrame.Bounds} (window {form.Bounds}).");
                Assert.That(problems, Is.Empty, string.Join("\n", problems));
            }
        }

        [Test]
        public void DraggingAnEdgeChangesTheScale()
        {
            string layout = WriteLayout(new JObject());
            using (var session = new AppSession(layout, 1.0))
            {
                var problems = new List<string>();
                var form = session.Form;
                Rectangle start = form.Bounds;
                int middleY = start.Top + start.Height / 2;

                // Right edge, half the width further: 150 %, the height follows
                Rectangle during = Drag(form, HTRIGHT, new Point(start.Right + 1, middleY), start.Width / 2, 0);
                if (during.Location != start.Location)
                    problems.Add($"Right edge dragged: the window should stay at {start.Location}, it moves to {during.Location}.");
                if (during.Width <= start.Width || during.Height <= start.Height)
                    problems.Add($"Right edge dragged wider: the window should grow, width and height ({start.Size} before), it is {during.Size}.");
                Release(form);
                if (SavedScale() != 150)
                    problems.Add($"Right edge dragged to 1.5 × the width: settings.json's Scale should be 150, it is {SavedScale()}.");
                if (session.Layout.Width != 420)
                    problems.Add($"At 150 %, the 300 px wide layout should show 420 px, it shows {session.Layout.Width} px.");
                if (form.Bounds != during)
                    problems.Add($"After the release, the window should keep the size shown during the drag ({during}), it is {form.Bounds}.");

                // Left edge, back to the start width: the right edge stays
                Rectangle before = form.Bounds;
                during = Drag(form, HTLEFT, new Point(before.Left - 2, middleY), before.Width - start.Width, 0);
                if (during.Right != before.Right || during.Top != before.Top)
                    problems.Add($"Left edge dragged: the right and top edges should stay ({before.Right}, {before.Top}), they move to ({during.Right}, {during.Top}).");
                if (during.Size != start.Size)
                    problems.Add($"Left edge dragged back to the start width: the size should be {start.Size} (100 %), it is {during.Size}.");
                Release(form);
                if (SavedScale() != 100)
                    problems.Add($"Back to the start width: settings.json's Scale should be 100, it is {SavedScale()}.");
                if (form.Bounds != during)
                    problems.Add($"After the release, the window should be at {during}, it is {form.Bounds}.");

                if (session.Messages.Count > 0)
                    problems.Add("Messages: " + string.Join(" | ", session.Messages));
                Assert.That(problems, Is.Empty, string.Join("\n", problems));
            }
        }

        [Test]
        public void DraggingStopsAtTheTitleBarWidth()
        {
            string layout = WriteLayout(new JObject());
            using (var session = new AppSession(layout, 1.0))
            {
                var problems = new List<string>();
                Rectangle start = session.Form.Bounds;
                Rectangle during = Drag(session.Form, HTBOTTOMRIGHT, new Point(start.Right + 1, start.Bottom + 1), -start.Width, -start.Height);
                int needed = CustomTitleBar.ButtonsWidth + Dpi.Px(48);
                if (during.Width < needed)
                    problems.Add($"Dragged very small: the window should keep room for the title bar's buttons ({needed} px), it is {during.Width} px wide.");
                Release(session.Form);
                if (SavedScale() >= 100 || SavedScale() < EdgeResize.MinDragScale)
                    problems.Add($"Dragged very small: settings.json's Scale should be between {EdgeResize.MinDragScale} and 99, it is {SavedScale()}.");
                Assert.That(problems, Is.Empty, string.Join("\n", problems));
            }
        }

        [Test]
        public void DragCancelledWhenTheMouseIsLost()
        {
            string layout = WriteLayout(new JObject());
            using (var session = new AppSession(layout, 1.0))
            {
                var problems = new List<string>();
                Rectangle start = session.Form.Bounds;
                Drag(session.Form, HTRIGHT, new Point(start.Right + 1, start.Top + start.Height / 2), start.Width, 0);
                session.Form.Capture = false;   // as Alt+Tab during the drag
                AppSession.Pump();
                if (session.Form.Bounds != start)
                    problems.Add($"Drag cancelled: the window should be back to {start}, it is {session.Form.Bounds}.");
                if (SavedScale() != 100)
                    problems.Add($"Drag cancelled: settings.json's Scale should stay 100, it is {SavedScale()}.");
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
