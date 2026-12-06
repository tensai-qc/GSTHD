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

    public class Layout : Panel
    {
        public List<IUpdatableFromSettings> ListUpdatables;
        public string FilePath;
        public JObject Json;
        public LayoutSettings Settings;
        private GoMode goModeControl;
        public double UserScale => Math.Max(1, Math.Min(100, Settings.Scale)) / 100.0;
        public double ScaleFactor => UserScale * Dpi.Scale;

        private LayoutScale Scaling => new LayoutScale(UserScale, Dpi.Scale);

        public Layout(string filePath)
        {
            DoubleBuffered = true;
            ListUpdatables = new List<IUpdatableFromSettings>();
            FilePath = filePath;
            try
            {
                Json = JObject.Parse(File.ReadAllText(FilePath));
            }
            catch (JsonReaderException ex)
            {
                throw new InvalidLayoutFileException(FilePath, "invalid JSON, or not a JSON file", ex);
            }
            LoadSettings();
            SetSizeFromSettings();
        }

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

        private void LoadSettings()
        {
            JToken settingsToken;
            if (Json.ContainsKey("LayoutSettings"))
            {
                settingsToken = Json.GetValue("LayoutSettings");
            }
            else if (Json.ContainsKey("AppSize"))
            {
                settingsToken = Json.GetValue("AppSize");
            }
            else
            {
                throw new InvalidLayoutFileException(FilePath, "no LayoutSettings section");
            }
            Settings = JsonConvert.DeserializeObject<LayoutSettings>(settingsToken.ToString());
        }

        private void SetSizeFromSettings()
        {
            if (Settings.Width == 0 || Settings.Height == 0)
            {
                throw new InvalidLayoutFileException(FilePath, "invalid size");
            }
            Size = new Size(Math.Max(144, Scaling.Dim(Settings.Width)), Math.Max(80, Scaling.Dim(Settings.Height)));
        }

        private Control CreateSometimesHint(AutoFillTextBox obj, SortedSet<string> suggestions)
        {
            return new SometimesHint(suggestions, obj)
            {
                Location = new Point(obj.X, obj.Y),
                Size = new Size(obj.Width, obj.Height),
            };
        }

        private const string RootSometimesHintsFile = "sometimes_hints.json";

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
                                Font = Dpi.CreateFont(new FontFamily(obj.FontName), obj.FontSize, obj.FontStyle),
                                ForeColor = Color.FromName(obj.Color),
                                BackColor = Color.Transparent,
                                AutoSize = true,
                            });
                        }
                        break;

                    case "TextBoxes":
                        foreach (var obj in Elements<GenericTextBox>(category, activeSettings))
                        {
                            Controls.Add(new TextBox()
                            {
                                BackColor = obj.BackColor,
                                Font = Dpi.CreateFont(obj.FontName, obj.FontSize, obj.FontStyle),
                                ForeColor = obj.FontColor,
                                Size = new Size(obj.Width, obj.Height),
                                Location = new Point(obj.X, obj.Y),
                            });
                        }
                        break;

                    case "Items":
                    case "CollectedItems":
                        foreach (var obj in Elements<ObjectPointItem>(category, activeSettings))
                        {
                            obj.IsCounter = category.Key == "CollectedItems" || obj.DeclaresCounter;
                            Controls.Add(new Item(obj, activeSettings, ScaleFactor));
                        }
                        break;

                    case "Songs":
                        foreach (var obj in Elements<ObjectPointSong>(category, activeSettings))
                        {
                            var song = new Song(obj, activeSettings, ScaleFactor);
                            Controls.Add(song);
                            ListUpdatables.Add(song);
                        }
                        break;

                    case "DoubleItems":
                        foreach (var obj in Elements<ObjectPoint>(category, activeSettings))
                            Controls.Add(new DoubleItem(obj));
                        break;

                    case "Medallions":
                        foreach (var obj in Elements<ObjectPointMedallion>(category, activeSettings,
                            o => o.Label = MedallionLabel.WithDefaults(o.Label, activeSettings.DefaultDungeonNames)))
                        {
                            var medallion = new Medallion(obj, activeSettings);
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
                            Controls.Add(new GossipStone(obj, activeSettings, false, Color.Transparent));
                        break;

                    case "GossipStoneGrids":
                        foreach (var obj in Elements<ObjectPointGrid>(category, activeSettings))
                        {
                            foreach (var cell in obj.Cells())
                                Controls.Add(new GossipStone(cell, activeSettings, false, Color.Transparent));
                        }
                        break;

                    case "SometimesHints":
                        foreach (var obj in Elements<AutoFillTextBox>(category, activeSettings))
                            Controls.Add(CreateSometimesHint(obj, listSometimesHintsSuggestions));
                        break;

                    case "Chronometers":
                        foreach (var obj in Elements<AutoFillTextBox>(category, activeSettings))
                            Controls.Add(new Chronometer(obj).ChronoLabel);
                        break;

                    case "PanelWoth":
                        foreach (var obj in Elements<ObjectPanelWotH>(category, activeSettings))
                        {
                            var panel = new PanelWothBarren(obj, activeSettings, ScaleFactor);
                            panel.PanelWoth(listPlacesWithTag, obj);
                            AddPanel(panel);
                        }
                        break;

                    case "PanelBarren":
                        foreach (var obj in Elements<ObjectPanelBarren>(category, activeSettings))
                        {
                            var panel = new PanelWothBarren(obj, activeSettings, ScaleFactor);
                            panel.PanelBarren(listPlacesWithTag, obj);
                            AddPanel(panel);
                        }
                        break;

                    case "GoMode":
                        foreach (var obj in Elements<ObjectPointGoMode>(category, activeSettings))
                            goMode = new GoMode(obj, ScaleFactor);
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

        // complete: values to fill in before scaling (defaults that must be scaled too)
        private IEnumerable<T> Elements<T>(KeyValuePair<string, JToken> category, Settings settings, Action<T> complete = null)
            where T : LayoutElement
        {
            var scale = Scaling;
            foreach (var element in category.Value)
            {
                var obj = settings.WithDefaults(category.Key, (JObject)element).ToObject<T>();
                complete?.Invoke(obj);
                obj.Scale(scale);
                if (obj.Visible)
                    yield return obj;
            }
        }

        private void AddPanel(PanelWothBarren panel)
        {
            Controls.Add(panel);
            Controls.Add(panel.textBoxCustom.SuggestionContainer);
            ListUpdatables.Add(panel);
            panel.SetSuggestionContainer();
        }
    }

    public class LayoutSettings
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public int Scale { get; set; } = 100;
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
        public JObject DefaultLabels { get; set; }
        public JObject DefaultTextBoxes { get; set; }
        public JObject DefaultItems { get; set; }
        public JObject DefaultCollectedItems { get; set; }
        public JObject DefaultSongs { get; set; }
        public JObject DefaultDoubleItems { get; set; }
        public JObject DefaultMedallions { get; set; }
        public JObject DefaultGuaranteedHints { get; set; }
        public JObject DefaultGossipStones { get; set; }
        public JObject DefaultGossipStoneGrids { get; set; }
        public JObject DefaultSometimesHints { get; set; }
        public JObject DefaultChronometers { get; set; }
        public JObject DefaultPanelWoth { get; set; }
        public JObject DefaultPanelBarren { get; set; }
        public JObject DefaultGoMode { get; set; }
        public Color? DefaultGoalBackColor { get; set; }
    }

    public class InvalidLayoutFileException : GSTHDException
    {
        private static string GetMessagePrefix(string filePath)
        {
            return $"Provided file \"{filePath}\" is not a valid layout file";
        }

        private static readonly string GenericMessagePrefix = $"Provided file is not a valid layout file";

        public InvalidLayoutFileException(string fileName, string message)
            : base(Config.LayoutFileExceptionTitle, $"{GetMessagePrefix(fileName)}: {message}.") { }
        public InvalidLayoutFileException(string fileName, string message, Exception inner)
            : base(Config.LayoutFileExceptionTitle, $"{GetMessagePrefix(fileName)}: {message}.", inner) { }

        public InvalidLayoutFileException(string message)
            : base(Config.LayoutFileExceptionTitle, $"{GenericMessagePrefix}: {message}.") { }
        public InvalidLayoutFileException(string message, Exception inner)
            : base(Config.LayoutFileExceptionTitle, $"{GenericMessagePrefix}: {message}.", inner) { }
    }
}
