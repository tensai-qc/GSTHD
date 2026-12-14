using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace GSTHD
{
    public interface IUpdatableFromSettings
    {
        void UpdateFromSettings();
    }

    /// <summary>The user's marks, carried to the same layout loaded again (Scale).</summary>
    public interface IKeepsState
    {
        object SaveState();
        /// <summary>A state saved by an element of the same type; ignored if it no longer fits (layout changed).</summary>
        void RestoreState(object state);
    }

    public class Layout : Panel
    {
        public List<IUpdatableFromSettings> ListUpdatables;
        public string FilePath;
        public JObject Json;
        // The group of each grouped element, for messages
        private readonly System.Runtime.CompilerServices.ConditionalWeakTable<JToken, string> groupPaths =
            new System.Runtime.CompilerServices.ConditionalWeakTable<JToken, string>();
        public LayoutSettings Settings;
        private GoMode goModeControl;
        internal GoMode GoModeControl => goModeControl;
        public double UserScale { get; }
        public double ScaleFactor => UserScale * Dpi.Scale;

        private LayoutScale Scaling => new LayoutScale(UserScale, Dpi.Scale);

        /// <param name="userScale">settings.json's Scale, in %.</param>
        /// <param name="shownPath">In messages, instead of filePath (a temporary copy).</param>
        /// <param name="readTemplate">A template's text (null if none): by default, the file in the GSTHD folder.</param>
        public Layout(string filePath, int userScale, string shownPath = null, Func<string, string> readTemplate = null)
        {
            UserScale = ClampScale(userScale) / 100.0;
            DoubleBuffered = true;
            ListUpdatables = new List<IUpdatableFromSettings>();
            FilePath = shownPath ?? filePath;
            try
            {
                Json = JObject.Parse(File.ReadAllText(filePath));
            }
            catch (JsonReaderException ex)
            {
                throw new InvalidLayoutFileException(FilePath, ex.LineNumber > 0 ? $"Not valid JSON (line {ex.LineNumber})" : "Not valid JSON", ex);
            }
            Json = LayoutGroups.Resolve(Json, FilePath, groupPaths, readTemplate ?? ReadTemplateFile);
            LoadSettings();
            SetSizeFromSettings();
        }

        internal static string ReadTemplateFile(string path) => File.Exists(path) ? File.ReadAllText(path) : null;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED
                return cp;
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);

            var gm = goModeControl;
            if (gm == null || !gm.Visible || gm.Image == null) return;

            var center = gm.GoModeImage;
            if (center.Image != null)
            {
                var r = new Rectangle(gm.Left + center.Left, gm.Top + center.Top,
                                    center.Width, center.Height);
                e.Graphics.DrawImage(center.Image, r);
            }
        }

        public void UpdateFromSettings()
        {
            foreach (var updatable in ListUpdatables)
            {
                updatable.UpdateFromSettings();
            }
        }

        // Keyed by category, name in the layout and rank among the same: not by control name (some change with
        // their image)
        private readonly List<KeyValuePair<string, IKeepsState>> keptElements = new List<KeyValuePair<string, IKeepsState>>();
        private readonly Dictionary<string, int> keptCounts = new Dictionary<string, int>();

        private void Keep(string category, string name, IKeepsState element)
        {
            string key = category + "/" + name;
            keptCounts.TryGetValue(key, out int rank);
            keptCounts[key] = rank + 1;
            keptElements.Add(new KeyValuePair<string, IKeepsState>(key + "#" + rank, element));
        }

        public Dictionary<string, object> SaveState()
        {
            var states = new Dictionary<string, object>();
            foreach (var element in keptElements)
                states[element.Key] = element.Value.SaveState();
            return states;
        }

        public void RestoreState(Dictionary<string, object> states)
        {
            foreach (var element in keptElements)
            {
                if (states.TryGetValue(element.Key, out object state) && state != null)
                    element.Value.RestoreState(state);
            }
        }

        private void LoadSettings()
        {
            string key = Json.ContainsKey("LayoutSettings") ? "LayoutSettings" : Json.ContainsKey("AppSize") ? "AppSize" : null;
            if (key == null)
                throw new InvalidLayoutFileException(FilePath, "No LayoutSettings section");

            JToken settingsToken = Json.GetValue(key);
            try
            {
                Settings = settingsToken.ToObject<LayoutSettings>();
            }
            catch (Exception ex) when (IsInvalidValue(ex))
            {
                throw InvalidElement(key, settingsToken, ex);
            }
        }

        private void SetSizeFromSettings()
        {
            if (Settings.Width == 0 || Settings.Height == 0)
            {
                throw new InvalidLayoutFileException(FilePath, "LayoutSettings: Width and Height are required");
            }
            Size = SizeAt(UserScale);
        }

        /// <param name="userScale">1 = 100 %.</param>
        public Size SizeAt(double userScale)
        {
            var scaling = new LayoutScale(userScale, Dpi.Scale);
            return new Size(Math.Max(144, scaling.Dim(Settings.Width)), Math.Max(80, scaling.Dim(Settings.Height)));
        }

        public const int MinScale = 1, MaxScale = 200;

        public static int ClampScale(int percent) => Math.Max(MinScale, Math.Min(MaxScale, percent));

        internal const string RootSometimesHintsFile = "sometimes_hints.json";

        /// <summary>
        /// The layout's file ("Sometimes", without .json), else sometimes_hints.json, else none. No warning.
        /// </summary>
        private void LoadSometimesHints(SortedSet<string> hints)
        {
            string layoutFile = Json["Sometimes"]?.Type == JTokenType.String ? (string)Json["Sometimes"] + ".json" : null;
            if (layoutFile != null && ReadSometimesHints(layoutFile, hints)) return;
            if (ReadSometimesHints(RootSometimesHintsFile, hints)) return;
            hints.Clear();
        }

        /// <summary>Replaces the list with a sometimes hints file; false (list unspecified) if missing or unreadable.</summary>
        private static bool ReadSometimesHints(string path, SortedSet<string> hints)
        {
            hints.Clear();
            if (!File.Exists(path)) return false;

            try
            {
                foreach (var category in JObject.Parse(File.ReadAllText(path)))
                {
                    foreach (var hint in category.Value)
                    {
                        hints.Add(hint.ToString());
                    }
                }
                return true;
            }
            catch (Exception ex) when (ex is JsonReaderException || ex is InvalidOperationException || ex is IOException)
            {
                return false;
            }
        }

        public void LoadContents(Settings activeSettings, SortedSet<string> listSometimesHintsSuggestions, Dictionary<string, string> listPlacesWithTag)
        {
            activeSettings.SetLayoutSettings(Settings);
            LoadSometimesHints(listSometimesHintsSuggestions);
            LoadWarnings.CheckImages(Json);

            GoMode goMode = null;

            foreach (var category in Json)
            {
                switch (category.Key)
                {
                    case "Labels":
                        foreach (var obj in Elements<GenericLabel>(category, activeSettings))
                        {
                            Controls.Add(new TransparentLabel()
                            {
                                Text = obj.Text,
                                Left = obj.X,
                                Top = obj.Y,
                                Font = Dpi.CreateFont(obj.FontName, obj.FontSize, obj.FontStyle),
                                ForeColor = obj.FontColor,
                                BackColor = Color.Transparent,
                                AutoSize = true,
                            });
                        }
                        break;

                    case "TextBoxes":
                        foreach (var obj in Elements<GenericTextBox>(category, activeSettings))
                            Controls.Add(Kept(category.Key, obj, new LayoutTextBox(obj)));
                        break;

                    case "Items":
                    case "CollectedItems":
                        foreach (var obj in Elements<ObjectPointItem>(category, activeSettings))
                        {
                            obj.IsCounter = category.Key == "CollectedItems" || obj.DeclaresCounter;
                            Controls.Add(Kept(category.Key, obj, new Item(obj, activeSettings, ScaleFactor)));
                        }
                        break;

                    case "Songs":
                        foreach (var obj in Elements<ObjectPointSong>(category, activeSettings))
                        {
                            var song = Kept(category.Key, obj, new Song(obj, activeSettings, ScaleFactor));
                            Controls.Add(song);
                            ListUpdatables.Add(song);
                        }
                        break;

                    case "DoubleItems":
                        foreach (var obj in Elements<ObjectPoint>(category, activeSettings))
                            Controls.Add(Kept(category.Key, obj, new DoubleItem(obj, activeSettings)));
                        break;

                    case "Medallions":
                        foreach (var obj in Elements<ObjectPointMedallion>(category, activeSettings,
                            o => o.Label = MedallionLabel.WithDefaults(o.Label, activeSettings.DefaultDungeonNames)))
                        {
                            var medallion = Kept(category.Key, obj, new Medallion(obj, activeSettings));
                            Controls.Add(medallion);
                            Controls.Add(medallion.SelectedDungeon);
                            ListUpdatables.Add(medallion);
                            medallion.SetSelectedDungeonLocation();
                            medallion.SelectedDungeon.BringToFront();
                        }
                        break;

                    case "GuaranteedHints":
                        foreach (var obj in Elements<ObjectPoint>(category, activeSettings))
                            Controls.Add(new GuaranteedHint(obj));
                        break;

                    case "GossipStones":
                        foreach (var obj in Elements<ObjectPoint>(category, activeSettings))
                            Controls.Add(Kept(category.Key, obj, new GossipStone(obj, activeSettings, false, Color.Transparent)));
                        break;

                    case "GossipStoneGrids":
                        foreach (var obj in Elements<ObjectPointGrid>(category, activeSettings))
                        {
                            foreach (var cell in obj.Cells())
                                Controls.Add(Kept(category.Key, cell, new GossipStone(cell, activeSettings, false, Color.Transparent)));
                        }
                        break;

                    case "SometimesHints":
                        foreach (var obj in Elements<GenericTextBox>(category, activeSettings))
                            Controls.Add(Kept(category.Key, obj, new SometimesHint(obj, listSometimesHintsSuggestions)));
                        break;

                    case "Chronometers":
                        foreach (var obj in Elements<GenericTextBox>(category, activeSettings))
                            Controls.Add(Kept(category.Key, obj, new Chronometer(obj)).ChronoLabel);
                        break;

                    case "PanelWoth":
                        foreach (var obj in Elements<ObjectPanelWotH>(category, activeSettings))
                            AddPanel(Kept(category.Key, obj, new WothPanel(obj, activeSettings, ScaleFactor, listPlacesWithTag)));
                        break;

                    case "PanelBarren":
                        foreach (var obj in Elements<ObjectPanelBarren>(category, activeSettings))
                            AddPanel(Kept(category.Key, obj, new BarrenPanel(obj, activeSettings, ScaleFactor, listPlacesWithTag)));
                        break;

                    case "GoMode":
                        foreach (var obj in Elements<ObjectPointGoMode>(category, activeSettings))
                            goMode = Kept(category.Key, obj, new GoMode(obj, ScaleFactor));
                        break;
                }
            }
            // Last: at the back of the z-order, so that its glow, larger than the icon, does not cover the elements
            // around it (they paint it behind themselves, see GoMode.PaintGlowBehind)
            if (goMode != null)
            {
                Controls.Add(goMode);
                goMode.SetLocation();
                goModeControl = goMode;
            }
        }

        private T Kept<T>(string category, LayoutElement data, T element) where T : IKeepsState
        {
            Keep(category, data.Name, element);
            return element;
        }

        // complete: values to fill in before scaling (defaults that must be scaled too)
        private IEnumerable<T> Elements<T>(KeyValuePair<string, JToken> category, Settings settings, Action<T> complete = null)
            where T : LayoutElement
        {
            if (!(category.Value is JArray elements))
                throw new InvalidLayoutFileException(FilePath, $"{category.Key}: invalid format");

            var scale = Scaling;
            foreach (var element in elements)
            {
                string name = (element as JObject)?["Name"]?.Type == JTokenType.String ? (string)element["Name"] : category.Key;
                if (groupPaths.TryGetValue(element, out string group))
                    name = group + LayoutGroups.PathSeparator + name;
                JToken merged = element;
                T obj;
                try
                {
                    merged = settings.WithDefaults(category.Key, (JObject)element);
                    obj = merged.ToObject<T>();
                }
                catch (Exception ex) when (IsInvalidValue(ex))
                {
                    var own = element is JObject written ? GSTHD.Settings.WithCurrentNames(category.Key, written) : null;
                    throw InvalidElement(name, merged, ex, own);
                }
                complete?.Invoke(obj);
                obj.Scale(scale);
                if (obj.Visible)
                    yield return obj;
            }
        }

        private static bool IsInvalidValue(Exception ex)
        {
            return ex is JsonException || ex is InvalidCastException || ex is FormatException || ex is ArgumentException;
        }

        // "Sticks: invalid X ("abc")": the value found by the path Json.NET gives. own: the element as written, to tell
        // a value that comes from a Default section (layout or settings.json)
        private InvalidLayoutFileException InvalidElement(string name, JToken element, Exception ex, JObject own = null)
        {
            string path = (ex as JsonSerializationException)?.Path ?? (ex as JsonReaderException)?.Path;
            JToken value = string.IsNullOrEmpty(path) ? null : element.SelectToken(path);
            string problem = value == null ? "invalid format" : $"invalid {path} ({value.ToString(Formatting.None)})";
            if (value != null && own != null && own.SelectToken(path) == null)
                problem += ", from a Default section";
            return new InvalidLayoutFileException(FilePath, $"{name}: {problem}", ex);
        }

        private void AddPanel(PanelWothBarren panel)
        {
            Controls.Add(panel);
            Controls.Add(panel.Entry.SuggestionContainer);
            ListUpdatables.Add(panel);
            panel.SetSuggestionContainer();
        }
    }

    public class LayoutSettings : CategoryDefaults
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public string BackgroundImage { get; set; }
        public Color? BackgroundColor { get; set; }
        public string[] DefaultSongMarkerImages { get; set; } = null;
        public string[] DefaultGossipStoneImages { get; set; } = null;
        public string[] DefaultPathGoalImages { get; set; } = null;
        public int? DefaultWothGossipStoneCount { get; set; } = null;
        public int? DefaultPathGoalCount { get; set; } = null;
        public string[] WothColors { get; set; }
        public string[] BarrenColors { get; set; }
        public int? DefaultWothColorIndex { get; set; }
        public MedallionLabel DefaultDungeonNames { get; set; } = null;
    }

    public class InvalidLayoutFileException : GSTHDException
    {
        public InvalidLayoutFileException(string filePath, string problem, Exception inner = null)
            : base(Config.LayoutFileExceptionTitle, $"Invalid layout: {filePath}\n\n{problem}", inner) { }

        public InvalidLayoutFileException(string problem)
            : base(Config.LayoutFileExceptionTitle, $"Invalid layout\n\n{problem}") { }
    }
}
