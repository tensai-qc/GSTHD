using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

// Windows Forms needs a single-threaded apartment
[assembly: Apartment(System.Threading.ApartmentState.STA)]

namespace GSTHD.Tests
{
    [SetUpFixture]
    public class GlobalSetup
    {
        [OneTimeSetUp]
        public void VisualStyles()
        {
            // As Program.Main: the themed borders of the text boxes need them. Not DPI-aware: the display scales
            // are simulated (Dpi.Scale), the process stays at 96 DPI
            Application.EnableVisualStyles();
            try { Application.SetCompatibleTextRenderingDefault(false); } catch (InvalidOperationException) { }
        }

        [OneTimeTearDown]
        public void DeleteCopies() => TestFolder.Cleanup();
    }

    /// <summary>
    /// Every layout of the tested folder (gsthd.runsettings), loaded as the application does at several display
    /// scales (DPI) and layout scales (the layout's "Scale"): no warning or error, every icon reacts to the
    /// clicks and the wheel as intended, the autocompletes suggest and complete.
    /// Each test collects all the problems of its layout and lists them in its failure message.
    /// </summary>
    [TestFixture]
    public class LayoutTests
    {
        static readonly double[] DisplayScales = { 1.0, 1.25, 1.5, 2.0 };
        static readonly int[] LayoutScales = { 100, 75 };

        static int reached;   // icons a click reaches, in the current test

        static IEnumerable<TestCaseData> ClickCases()
        {
            foreach (string layout in TestFolder.Layouts())
                foreach (double dpi in DisplayScales)
                    foreach (int scale in LayoutScales)
                        yield return new TestCaseData(layout, dpi, scale)
                            .SetArgDisplayNames(LayoutName(layout), $"display {dpi * 100}%", $"layout scale {scale}%");
        }

        static IEnumerable<TestCaseData> AutocompleteCases()
        {
            foreach (string layout in TestFolder.Layouts())
                foreach (double dpi in new[] { 1.0, 1.5 })
                    yield return new TestCaseData(layout, dpi)
                        .SetArgDisplayNames(LayoutName(layout), $"display {dpi * 100}%");
        }

        /// <summary>Loads without any message, then clicks (left, right, middle) and scrolls every icon.</summary>
        [TestCaseSource(nameof(ClickCases))]
        public void Clicks(string layout, double displayScale, int layoutScale)
        {
            var problems = new List<string>();
            using (var session = new AppSession(TestFolder.PrepareLayout(layout, layoutScale), displayScale))
            {
                CheckLoaded(session, problems);
                if (session.Layout != null)
                {
                    reached = 0;
                    foreach (Control c in Descendants(session.Layout).ToList())
                        CheckElement(session, c, problems);

                    TestContext.WriteLine($"{reached} icons clicked.");
                    if (reached == 0)
                        problems.Add("No icon could be clicked.");
                }
            }
            Report(problems);
        }

        /// <summary>Sometimes hints and the Way of the Hero / Barren panels: suggestions and completion.</summary>
        [TestCaseSource(nameof(AutocompleteCases))]
        public void Autocomplete(string layout, double displayScale)
        {
            var problems = new List<string>();
            using (var session = new AppSession(TestFolder.PrepareLayout(layout, 100), displayScale))
            {
                CheckLoaded(session, problems);
                if (session.Layout != null)
                {
                    CheckSometimesHints(session, problems);
                    foreach (var panel in Descendants(session.Layout).OfType<PanelWothBarren>().ToList())
                        CheckPanel(session, panel, problems);
                }
            }
            Report(problems);
        }

        // "Folder/Layout" for a layout in a sub-folder
        static string LayoutName(string layout) => layout.Substring(0, layout.Length - Path.GetExtension(layout).Length);

        static IEnumerable<TestCaseData> PlaceNameCases()
        {
            foreach (string layout in TestFolder.Layouts())
                foreach (double dpi in DisplayScales)
                    yield return new TestCaseData(layout, dpi)
                        .SetArgDisplayNames(LayoutName(layout), $"display {dpi * 100}%");
        }

        /// <summary>The widest place names fit in the WotH and Barren panels, without "...".</summary>
        [TestCaseSource(nameof(PlaceNameCases))]
        public void PlaceNamesFit(string layout, double displayScale)
        {
            var problems = new List<string>();
            using (var session = new AppSession(TestFolder.PrepareLayout(layout, 100), displayScale))
            {
                CheckLoaded(session, problems);
                if (session.Layout != null)
                {
                    foreach (var panel in Descendants(session.Layout).OfType<PanelWothBarren>().ToList())
                        CheckPlaceNames(panel, problems);
                }
            }
            Report(problems);
        }

        // The places whose names are the widest in the usual fonts
        static readonly string[] WidePlaces = { "Gerudo Training Grounds", "Shadow Temple", "Death Mountain Crater" };

        static void CheckPlaceNames(PanelWothBarren panel, List<string> problems)
        {
            bool woth = IsWotH(panel);
            string kind = (woth ? "WotH" : "Barren") + $" panel at {panel.Left},{panel.Top}";
            var field = panel.textBoxCustom.TextBoxField;
            int maxRows = (int)typeof(PanelWothBarren).GetField("NbMaxRows", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(panel);
            if (maxRows <= 0 || !field.Visible) return;

            foreach (string place in WidePlaces.Take(maxRows))
            {
                int before = woth ? panel.ListWotH.Count : panel.ListBarren.Count;
                field.Text = place;
                Input.Key(field, Keys.Enter);
                int after = woth ? panel.ListWotH.Count : panel.ListBarren.Count;
                if (after != before + 1) continue;   // not added (checked by Autocomplete)

                Label label = woth ? (Label)panel.ListWotH.Last().LabelPlace : panel.ListBarren.Last().LabelPlace;
                // as the labels draw their text (LabelExtended for WotH, a standard Label for Barren)
                var flags = woth
                    ? TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.WordEllipsis
                    : TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
                // with the label's own Graphics, as when it paints (the font's size goes through the display's DPI)
                int needed;
                using (var g = label.CreateGraphics())
                    needed = TextRenderer.MeasureText(g, label.Text, label.Font, new Size(int.MaxValue, int.MaxValue), flags).Width
                        + label.Padding.Horizontal;
                // the part of the label that shows: a panel narrower than its labels cuts them, without "..."
                int has = VisibleWidth(label);
                TestContext.WriteLine($"{kind}: \"{label.Text}\" {needed} px in {has} px (label {label.Width} px, font {label.Font.Size} px)");
                if (needed > has)
                    problems.Add($"{kind}: \"{label.Text}\" cut, needs {needed} px, shows {has} px" +
                        (has < label.ClientSize.Width ? $" (the panel is narrower than its {label.ClientSize.Width} px labels)" : "") +
                        $" (font {label.Font.Size:0} px at this display).");
            }
        }

        // ---- Loading ----

        static void CheckLoaded(AppSession session, List<string> problems)
        {
            foreach (string message in session.Messages)
                problems.Add("Message shown while loading: " + message);
            if (session.Layout == null)
                problems.Add("The layout was not loaded.");
        }

        static void Report(List<string> problems)
        {
            if (problems.Count > 0)
                Assert.Fail($"{problems.Count} problem(s):" + Environment.NewLine + string.Join(Environment.NewLine, problems.Distinct()));
        }

        static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                yield return c;
                foreach (Control d in Descendants(c)) yield return d;
            }
        }

        static string NameOf(Control c)
        {
            if (c.Parent is GoMode) return "Go Mode";
            string name = string.IsNullOrEmpty(c.Name) ? "(no name)" : c.Name;
            return $"{c.GetType().Name} \"{name}\" at {c.Left},{c.Top}";
        }

        // ---- Clicks ----

        static void CheckElement(AppSession session, Control c, List<string> problems)
        {
            if (!c.Visible) return;

            switch (c)
            {
                case Item item:
                    if (Reach(session, item, Center(item), problems, out var itemHit))
                    {
                        CheckProgression(item, itemHit, Center(item), problems, middle: true);
                        CheckWheel(item, itemHit, Center(item), problems);
                    }
                    break;

                case Song song:
                    {
                        // the song's own image, above its marker
                        var point = new Point(song.Width / 2, (song.Height - song.SongMarker.Height * 5 / 6) / 2);
                        if (Reach(session, song, point, problems, out var hit))
                            CheckProgression(song, hit, point, problems, middle: true);
                    }
                    break;

                case SongMarker marker:
                    if (Reach(session, marker, Center(marker), problems, out var markerHit))
                        CheckSongMarker(marker, markerHit, problems);
                    break;

                case Medallion medallion:
                    if (Reach(session, medallion, Center(medallion), problems, out var medallionHit))
                    {
                        CheckProgression(medallion, medallionHit, Center(medallion), problems, middle: false);
                        CheckDungeonLabel(session, medallion, problems);
                    }
                    break;

                case GossipStone stone:
                    if (Reach(session, stone, Center(stone), problems, out var stoneHit))
                    {
                        CheckProgression(stone, stoneHit, Center(stone), problems, middle: true);
                        CheckWheel(stone, stoneHit, Center(stone), problems);
                    }
                    break;

                case DoubleItem doubleItem:
                    if (Reach(session, doubleItem, Center(doubleItem), problems, out var doubleHit))
                        CheckDoubleItem(doubleItem, doubleHit, problems);
                    break;

                case GoMode goMode:
                    if (goMode.GoModeImage.Visible && Reach(session, goMode.GoModeImage, Center(goMode.GoModeImage), problems, out var goHit))
                        CheckGoMode(goMode, goHit, problems);
                    break;
            }
        }

        static Point Center(Control c) => new Point(c.Width / 2, c.Height / 2);

        /// <summary>
        /// A click at this point of the element (client coordinates) reaches it: inside the window and not covered
        /// by another element. The control hit may be one of the element's labels (count, dungeon name).
        /// </summary>
        static bool Reach(AppSession session, Control element, Point point, List<string> problems, out Control hit)
        {
            hit = null;
            Point screen = element.PointToScreen(point);

            Rectangle visible = session.Form.RectangleToScreen(session.Form.ClientRectangle);
            if (!visible.Contains(screen))
            {
                // Placed beyond the layout's own size on purpose (a way to hide unused elements): not a problem
                Rectangle declared = session.Layout.RectangleToScreen(new Rectangle(Point.Empty, session.Layout.Size));
                if (declared.IntersectsWith(element.RectangleToScreen(element.ClientRectangle)))
                    problems.Add($"{NameOf(element)}: outside the window (cannot be clicked).");
                return false;
            }

            hit = Input.HitTest(session.Form, screen);
            bool reached = hit == element
                || (hit is Label && hit.Parent == element)
                || (element is Medallion m && hit == m.SelectedDungeon);
            if (!reached)
            {
                problems.Add($"{NameOf(element)}: covered, a click on its center reaches {(hit == null ? "nothing" : NameOf(hit))} instead.");
                return false;
            }
            LayoutTests.reached++;
            return true;
        }

        /// <summary>
        /// Left click = IncrementState, right click = DecrementState, middle click = ResetState: the state after
        /// each real click (sent to the control hit) must be the one the element's own method gives.
        /// </summary>
        static void CheckProgression(Control element, Control hit, Point point, List<string> problems, bool middle, bool left = true)
        {
            Point screen = element.PointToScreen(point);
            object initial = GetState(element);

            if (left)
            {
                Expect(element, hit, screen, MouseButtons.Left, "IncrementState", problems);
                Expect(element, hit, screen, MouseButtons.Right, "DecrementState", problems);
            }
            if (middle)
            {
                if (left) Input.Click(hit, screen, MouseButtons.Left);
                else Invoke(element, "IncrementState");
                Expect(element, hit, screen, MouseButtons.Middle, "ResetState", problems);
            }

            SetState(element, initial);
        }

        static void Expect(Control element, Control hit, Point screen, MouseButtons button, string method, List<string> problems)
        {
            string expected = Simulate(element, () => Invoke(element, method));
            Input.Click(hit, screen, button);
            string actual = Describe(GetState(element));
            if (actual != expected)
                problems.Add($"{NameOf(element)}: {button} click gives state {actual}, expected {expected} ({method}).");
        }

        /// <summary>The state an action gives, the element then put back as it was.</summary>
        static string Simulate(Control element, Action action)
        {
            object before = GetState(element);
            action();
            string result = Describe(GetState(element));
            SetState(element, before);
            return result;
        }

        static void CheckWheel(Control element, Control hit, Point point, List<string> problems)
        {
            Point screen = element.PointToScreen(point);
            object initial = GetState(element);

            foreach (int delta in new[] { -120, 120 })
            {
                var args = new MouseEventArgs(MouseButtons.None, 0, point.X, point.Y, delta);
                string expected = Simulate(element, () => Invoke(element, "HandleMouseWheel", element, args));
                Input.Wheel(hit, screen, delta);
                string actual = Describe(GetState(element));
                if (actual != expected)
                    problems.Add($"{NameOf(element)}: wheel {(delta < 0 ? "down" : "up")} gives state {actual}, expected {expected}.");
            }

            SetState(element, initial);
        }

        /// <summary>Song markers: what the clicks do depends on the SongMarkerBehaviour setting.</summary>
        static void CheckSongMarker(SongMarker marker, Control hit, List<string> problems)
        {
            object settings = marker.GetType().GetField("Settings", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(marker);
            string behaviour = settings?.GetType().GetField("SongMarkerBehaviour")?.GetValue(settings)?.ToString()
                ?? settings?.GetType().GetProperty("SongMarkerBehaviour")?.GetValue(settings)?.ToString();

            bool clicks = behaviour == "CheckOnly" || behaviour == "DropAndCheck" || behaviour == "Full";
            CheckProgression(marker, hit, Center(marker), problems, middle: true, left: clicks);
        }

        /// <summary>The wheel on the medallion changes the dungeon, the middle click puts the default back.</summary>
        static void CheckDungeonLabel(AppSession session, Medallion medallion, List<string> problems)
        {
            var label = medallion.SelectedDungeon;
            string initial = label.Text;

            if (!label.Visible)
            {
                problems.Add($"{NameOf(medallion)}: dungeon name hidden.");
                return;
            }

            // the dungeon name is clickable too (it covers the bottom of the medallion)
            Point labelPoint = label.PointToScreen(Center(label));
            var labelHit = Input.HitTest(session.Form, labelPoint);
            if (labelHit != label && labelHit != medallion)
                problems.Add($"{NameOf(medallion)}: a click on its dungeon name reaches {(labelHit == null ? "nothing" : NameOf(labelHit))} instead.");

            // a single dungeon name (a layout where it never changes, such as "FREE"): nothing to switch to
            var names = (string[])typeof(Medallion).GetField("DungeonNames", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(medallion);
            if (names == null || names.Distinct().Count() < 2)
                return;

            Point screen = medallion.PointToScreen(Center(medallion));
            var hit = Input.HitTest(session.Form, screen);
            Input.Wheel(hit, screen, -120);
            if (label.Text == initial)
            {
                Input.Wheel(hit, screen, 120);
                Input.Wheel(hit, screen, 120);
            }
            if (label.Text == initial)
            {
                problems.Add($"{NameOf(medallion)}: the wheel does not change the dungeon name (\"{initial}\").");
                return;
            }

            Input.Click(hit, screen, MouseButtons.Middle);
            if (label.Text != initial)
                problems.Add($"{NameOf(medallion)}: middle click gives dungeon \"{label.Text}\", expected \"{initial}\".");

            // the label stays centered under the medallion
            int labelCenter = label.Left + label.Width / 2, medallionCenter = medallion.Left + medallion.Width / 2;
            if (System.Math.Abs(labelCenter - medallionCenter) > 2)
                problems.Add($"{NameOf(medallion)}: dungeon name \"{label.Text}\" not centered under it ({labelCenter} vs {medallionCenter}).");
        }

        /// <summary>Left: first half colored, right: second half colored (images 1, 3, 2, 0 of the collection).</summary>
        static void CheckDoubleItem(DoubleItem item, Control hit, List<string> problems)
        {
            var names = (List<string>)typeof(DoubleItem).GetField("ListImageName", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(item);
            if (names == null || names.Count < 4)
            {
                problems.Add($"{NameOf(item)}: needs 4 images, has {names?.Count ?? 0}.");
                return;
            }

            Point screen = item.PointToScreen(Center(item));
            var steps = new[] { (MouseButtons.Left, 1), (MouseButtons.Right, 3), (MouseButtons.Left, 2), (MouseButtons.Right, 0) };
            foreach (var (button, index) in steps)
            {
                Input.Click(hit, screen, button);
                if (item.Image != ImageCache.Get(names[index]))
                {
                    problems.Add($"{NameOf(item)}: after a {button} click, image \"{item.Name}\" instead of \"{names[index]}\".");
                    return;
                }
            }
        }

        /// <summary>Left click: next image and the glow; right click: back to the first image, no glow.</summary>
        static void CheckGoMode(GoMode goMode, Control hit, List<string> problems)
        {
            var names = (List<string>)typeof(GoMode).GetField("ListImageName", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(goMode);
            if (names == null || names.Count < 2)
            {
                problems.Add($"Go Mode: needs 2 images, has {names?.Count ?? 0}.");
                return;
            }

            Point screen = goMode.GoModeImage.PointToScreen(Center(goMode.GoModeImage));
            Input.Click(hit, screen, MouseButtons.Left);
            if (goMode.GoModeImage.Image != ImageCache.Get(names[1]))
                problems.Add($"Go Mode: after a left click, image \"{goMode.GoModeImage.Name}\" instead of \"{names[1]}\".");
            if (goMode.CurrentFrame != null && goMode.Image == null)
                problems.Add("Go Mode: no glow after a left click.");

            // the image stays where the layout puts it, whatever the glow's size, and stays clickable
            Point now = goMode.GoModeImage.PointToScreen(Center(goMode.GoModeImage));
            if (now != screen)
                problems.Add($"Go Mode: the image moved by {now.X - screen.X},{now.Y - screen.Y} in Go Mode.");
            var backHit = Input.HitTest(goMode.FindForm(), now);
            if (backHit != goMode.GoModeImage)
            {
                problems.Add("Go Mode: the image cannot be clicked once in Go Mode.");
                return;
            }

            Input.Click(backHit, now, MouseButtons.Right);
            if (goMode.GoModeImage.Image != ImageCache.Get(names[0]))
                problems.Add($"Go Mode: after a right click, image \"{goMode.GoModeImage.Name}\" instead of \"{names[0]}\".");
            if (goMode.Image != null)
                problems.Add("Go Mode: glow still shown after a right click.");
        }

        // ---- Element states, through the element's own methods ----

        static MethodInfo Method(Control c, string name) => c.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.Instance);

        static object GetState(Control c) => Method(c, "GetState").Invoke(c, null);

        static void SetState(Control c, object state) => Method(c, "SetState").Invoke(c, new[] { state });

        static void Invoke(Control c, string name, params object[] args) => Method(c, name).Invoke(c, args);

        /// <summary>A state as text, so that two states compare by value (fields of a struct, arrays...).</summary>
        static string Describe(object state)
        {
            switch (state)
            {
                case null: return "null";
                case string s: return "\"" + s + "\"";
                case Array array: return "[" + string.Join(", ", array.Cast<object>().Select(Describe)) + "]";
            }
            var type = state.GetType();
            if (type.IsPrimitive || type.IsEnum) return state.ToString();
            return "{" + string.Join(", ", type.GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Select(f => f.Name + "=" + Describe(f.GetValue(state)))) + "}";
        }

        // ---- Autocomplete ----

        static void CheckSometimesHints(AppSession session, List<string> problems)
        {
            var layout = session.Layout;
            var boxes = Descendants(layout).OfType<SometimesHint>().Where(b => b.Visible).ToList();
            if (boxes.Count == 0) return;

            // The layout's own list must be there: otherwise the application falls back silently
            var file = layout.Json["Sometimes"];
            if (file != null && file.Type == JTokenType.String && !File.Exists((string)file + ".json"))
                problems.Add($"Sometimes hints file \"{file}.json\" not found: the general sometimes_hints.json is used instead.");

            foreach (var box in boxes)
            {
                if (box.AutoCompleteCustomSource.Count == 0)
                {
                    problems.Add($"{NameOf(box)}: no autocomplete (no sometimes hints file).");
                    return;
                }
                if (box.Height < box.Font.Height)
                    problems.Add($"{NameOf(box)}: {box.Height} px high, smaller than its text ({box.Font.Height} px).");
                if (!session.Form.RectangleToScreen(session.Form.ClientRectangle).Contains(box.RectangleToScreen(box.ClientRectangle)))
                    problems.Add($"{NameOf(box)}: not entirely inside the window.");
            }

            // Typed in lower case, Enter gives the hint as written in the list
            var first = boxes[0];
            string hint = first.AutoCompleteCustomSource.Cast<string>().FirstOrDefault(h => h.ToLowerInvariant() != h)
                ?? first.AutoCompleteCustomSource[0];
            first.Text = hint.ToLowerInvariant();
            Input.Key(first, Keys.Enter);
            if (first.Text != hint)
                problems.Add($"{NameOf(first)}: \"{hint.ToLowerInvariant()}\" + Enter gives \"{first.Text}\", expected \"{hint}\".");
            first.Text = "";
        }

        static void CheckPanel(AppSession session, PanelWothBarren panel, List<string> problems)
        {
            bool woth = panel.textBoxCustom.TextBoxField.Parent == panel && IsWotH(panel);
            string kind = woth ? "WotH panel" : "Barren panel";
            var field = panel.textBoxCustom.TextBoxField;
            var suggestions = panel.textBoxCustom.SuggestionContainer;

            int maxRows = (int)typeof(PanelWothBarren).GetField("NbMaxRows", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(panel);
            if (maxRows <= 0) return;

            if (!field.Visible)
            {
                problems.Add($"{kind} at {panel.Left},{panel.Top}: no text box.");
                return;
            }

            // A place, typed in part: it is suggested
            var places = JsonText.Parse(File.ReadAllText(Path.Combine(TestFolder.Root, "oot_places.json")));
            string place = places.Properties().Select(p => p.Name).FirstOrDefault(n => n.Length > 6) ?? "Kokiri Forest";
            string typed = place.Substring(0, place.Length - 2).ToLowerInvariant();

            field.Text = typed;
            Input.Key(field, Keys.End);
            var items = suggestions.Items.Cast<object>().Select(o => o.ToString()).ToList();
            if (!items.Contains(place))
                problems.Add($"{kind} at {panel.Left},{panel.Top}: \"{typed}\" does not suggest \"{place}\" (suggestions: {string.Join(", ", items.Take(5))}).");
            if (!suggestions.Visible)
                problems.Add($"{kind} at {panel.Left},{panel.Top}: the suggestions are not shown.");
            if (items.Count == 0) return;

            // Enter: the first suggestion is added
            string expected = items[0].ToUpper().Trim();
            int before = woth ? panel.ListWotH.Count : panel.ListBarren.Count;
            Input.Key(field, Keys.Enter);
            int after = woth ? panel.ListWotH.Count : panel.ListBarren.Count;
            if (after != before + 1)
            {
                problems.Add($"{kind} at {panel.Left},{panel.Top}: Enter after \"{typed}\" does not add \"{expected}\".");
                return;
            }

            if (woth)
            {
                var entry = panel.ListWotH.Last();
                if (entry.Name != expected)
                    problems.Add($"{kind} at {panel.Left},{panel.Top}: entry \"{entry.Name}\" added, expected \"{expected}\".");

                // The gossip stones of the entry react to the clicks too
                foreach (var stone in entry.listGossipStone.Where(s => s.Visible))
                {
                    if (Reach(session, stone, Center(stone), problems, out var hit))
                        CheckProgression(stone, hit, Center(stone), problems, middle: true);
                }

                // Left click on the place: next color
                Color color = entry.LabelPlace.ForeColor;
                var labelPoint = entry.LabelPlace.PointToScreen(Center(entry.LabelPlace));
                var labelHit = Input.HitTest(session.Form, labelPoint);
                if (labelHit != entry.LabelPlace)
                    problems.Add($"{kind} at {panel.Left},{panel.Top}: a click on \"{entry.Name}\" reaches {(labelHit == null ? "nothing" : NameOf(labelHit))}.");
                else
                {
                    Input.Click(labelHit, labelPoint, MouseButtons.Left);
                    if (entry.LabelPlace.ForeColor == color)
                        problems.Add($"{kind} at {panel.Left},{panel.Top}: a left click on \"{entry.Name}\" does not change its color.");
                }
            }
            else
            {
                var entry = panel.ListBarren.Last();
                if (entry.Name != expected)
                    problems.Add($"{kind} at {panel.Left},{panel.Top}: entry \"{entry.Name}\" added, expected \"{expected}\".");
            }

            // The text box moved under the new entry, still in the window
            if (!session.Form.RectangleToScreen(session.Form.ClientRectangle).IntersectsWith(field.RectangleToScreen(field.ClientRectangle)))
                problems.Add($"{kind} at {panel.Left},{panel.Top}: the text box left the window after one entry.");
        }

        /// <summary>Width of the label that is not clipped by its parents (panel, layout).</summary>
        static int VisibleWidth(Control c)
        {
            Rectangle visible = c.RectangleToScreen(c.ClientRectangle);
            for (Control p = c.Parent; p != null; p = p.Parent)
                visible.Intersect(p.RectangleToScreen(p.ClientRectangle));
            return System.Math.Max(0, visible.Width);
        }

        static bool IsWotH(PanelWothBarren panel)
        {
            // the WotH panel handles Enter with its WotH handler (see PanelWothBarren.PanelWoth)
            var action = typeof(TextBoxCustom).GetField("KeyDownAction", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(panel.textBoxCustom) as Delegate;
            return action != null && action.Method.Name.EndsWith("WotH", StringComparison.Ordinal);
        }
    }
}
