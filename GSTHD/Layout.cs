using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Activities.Expressions;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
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

        private int Pos(int v) => (int)Math.Round(v * ScaleFactor);
        private int Dim(int v) => v <= 0 ? v : Math.Max(1, Pos(v));
        private Size Dim(Size s) => new Size(Dim(s.Width), Dim(s.Height));

        // Font sizes are in points, which already follow the display DPI: only the Scale setting applies.
        private int FontDim(int v) => v <= 0 ? v : Math.Max(1, (int)Math.Round(v * UserScale));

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

        private void ScaleObject(GenericLabel o) { o.X = Pos(o.X); o.Y = Pos(o.Y); o.FontSize = FontDim(o.FontSize); }

        private void ScaleObject(GenericTextBox o)
        {
            o.X = Pos(o.X); o.Y = Pos(o.Y); o.Width = Dim(o.Width); o.Height = Dim(o.Height); o.FontSize = FontDim(o.FontSize);
        }

        private void ScaleObject(ObjectPoint o) { o.X = Pos(o.X); o.Y = Pos(o.Y); o.Size = Dim(o.Size); }

        private void ScaleObject(ObjectPointSong o) { o.X = Pos(o.X); o.Y = Pos(o.Y); o.Size = Dim(o.Size); }

        private void ScaleObject(ObjectPointGoMode o) { o.X = Pos(o.X); o.Y = Pos(o.Y); o.Size = Dim(o.Size); }

        private void ScaleObject(ObjectPointMedallion o)
        {
            o.X = Pos(o.X); o.Y = Pos(o.Y); o.Size = Dim(o.Size);
            if (o.Label?.FontSize != null) o.Label.FontSize = FontDim(o.Label.FontSize.Value);
        }

        private void ScaleObject(ObjectPointGrid o)
        {
            o.X = Pos(o.X); o.Y = Pos(o.Y); o.Size = Dim(o.Size);
            o.Spacing = new Size(Pos(o.Spacing.Width), Pos(o.Spacing.Height));
        }

        private void ScaleObject(ObjectPointItem o)
        {
            ScaleObject((ObjectPoint)o);
            o.CountPosition = new Size(Pos(o.CountPosition.Width), Pos(o.CountPosition.Height));
            o.LabelFontSize = FontDim(o.LabelFontSize);
        }

        private void ScaleObject(AutoFillTextBox o)
        {
            o.X = Pos(o.X); o.Y = Pos(o.Y); o.Width = Dim(o.Width); o.Height = Dim(o.Height);
            o.FontSize = FontDim(o.FontSize);
            o.TextPadding = Dim(o.TextPadding);
        }

        private void ScaleObject(ObjectPanelWotH o)
        {
            o.X = Pos(o.X); o.Y = Pos(o.Y); o.Width = Dim(o.Width); o.Height = Dim(o.Height);
            o.TextBoxHeight = Dim(o.TextBoxHeight); o.TextBoxFontSize = FontDim(o.TextBoxFontSize);
            o.LabelHeight = Dim(o.LabelHeight); o.LabelFontSize = FontDim(o.LabelFontSize);
            o.GossipStoneSize = Dim(o.GossipStoneSize); o.GossipStoneSpacing = Pos(o.GossipStoneSpacing);
            o.PathGoalSpacing = Pos(o.PathGoalSpacing);
        }

        private void ScaleObject(ObjectPanelBarren o)
        {
            o.X = Pos(o.X); o.Y = Pos(o.Y); o.Width = Dim(o.Width); o.Height = Dim(o.Height);
            o.TextBoxWidth = Dim(o.TextBoxWidth); o.TextBoxHeight = Dim(o.TextBoxHeight); o.TextBoxFontSize = FontDim(o.TextBoxFontSize);
            o.LabelWidth = Dim(o.LabelWidth); o.LabelHeight = Dim(o.LabelHeight); o.LabelFontSize = FontDim(o.LabelFontSize);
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
            if (Settings.DefaultDungeonNames?.FontSize != null)
            {
                Settings.DefaultDungeonNames.FontSize = FontDim(Settings.DefaultDungeonNames.FontSize.Value);
            }
        }

        private void SetSizeFromSettings()
        {
            if (Settings.Width == 0 || Settings.Height == 0)
            {
                throw new InvalidLayoutFileException(FilePath, "invalid size");
            }
            Size = new Size(Math.Max(144, Dim(Settings.Width)), Math.Max(80, Dim(Settings.Height)));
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
        /// Autocomplete list of the sometimes hints: the layout's file ("Sometimes", without .json), else
        /// sometimes_hints.json next to the exe, else none (no autocomplete). Silent: no warning, no error.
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
                    case "Sometimes":
                        break;

                    case "Labels":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<GenericLabel>();
                            ScaleObject(obj);

                            if (obj.Visible)
                            {
                                Controls.Add(new TransparentLabel()
                                {
                                    Text = obj.Text,
                                    Left = obj.X,
                                    Top = obj.Y,
                                    Font = Dpi.CreateFont(new FontFamily(obj.FontName), obj.FontSize, obj.FontStyle, obj.HighDpiFontBoost),
                                    ForeColor = Color.FromName(obj.Color),
                                    BackColor = Color.Transparent,
                                    AutoSize = true,
                                });
                            }
                        }
                        break;

                    case "TextBoxes":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<GenericTextBox>();
                            ScaleObject(obj);

                            if (obj.Visible)
                            {
                                Controls.Add(new TextBox()
                                {
                                    BackColor = obj.BackColor,
                                    Font = Dpi.CreateFont(obj.FontName, obj.FontSize, obj.FontStyle, obj.HighDpiFontBoost),
                                    ForeColor = obj.FontColor,
                                    Size = new Size(obj.Width, obj.Height),
                                    Location = new Point(obj.X, obj.Y),
                                });
                            }
                        }
                        break;

                    case "Items":
                    case "CollectedItems":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<ObjectPointItem>();
                            obj.IsCounter = category.Key == "CollectedItems" || obj.DeclaresCounter;
                            ScaleObject(obj);
                            if (obj.Visible)
                                Controls.Add(new Item(obj, activeSettings, ScaleFactor));
                        }
                        break;

                    case "Songs":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<ObjectPointSong>();
                            ScaleObject(obj);
                            if (obj.Visible)
                            {
                                var song = new Song(obj, activeSettings, ScaleFactor);
                                Controls.Add(song);
                                ListUpdatables.Add(song);
                            }
                        }
                        break;

                    case "DoubleItems":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<ObjectPoint>();
                            ScaleObject(obj);
                            if (obj.Visible)
                                Controls.Add(new DoubleItem(obj));
                        }
                        break;

                    case "Medallions":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<ObjectPointMedallion>();
                            ScaleObject(obj);
                            if (obj.Visible)
                            {
                                var medallion = new Medallion(obj, activeSettings);
                                Controls.Add(medallion);
                                Controls.Add(medallion.SelectedDungeon);
                                ListUpdatables.Add(medallion);
                                medallion.SetSelectedDungeonLocation();
                                medallion.SelectedDungeon.BringToFront();
                            }
                        }
                        break;

                    case "GuaranteedHints":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<ObjectPoint>();
                            ScaleObject(obj);
                            if (obj.Visible)
                                Controls.Add(new GuaranteedHint(obj));
                        }
                        break;

                    case "GossipStones":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<ObjectPoint>();
                            ScaleObject(obj);
                            if (obj.Visible)
                                Controls.Add(new GossipStone(obj, activeSettings, false, Color.Transparent));
                        }
                        break;

                    case "GossipStoneGrids":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<ObjectPointGrid>();
                            ScaleObject(obj);
                            if (obj.Visible)
                            {
                                for (int j = 0; j < obj.Rows; j++)
                                {
                                    for (int i = 0; i < obj.Columns; i++)
                                    {
                                        var gs = new ObjectPoint()
                                        {
                                            Id = obj.Id,
                                            Name = obj.Name,
                                            X = obj.X + i * (obj.Size.Width + obj.Spacing.Width),
                                            Y = obj.Y + j * (obj.Size.Height + obj.Spacing.Height),
                                            Size = obj.Size,
                                            ImageCollection = obj.ImageCollection,
                                            TinyImageCollection = obj.TinyImageCollection,
                                            Visible = obj.Visible,
                                        };
                                        Controls.Add(new GossipStone(gs, activeSettings, false, Color.Transparent));
                                    }
                                }
                            }
                        }
                        break;

                    case "SometimesHints":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<AutoFillTextBox>();
                            ScaleObject(obj);
                            if (obj.Visible)
                                Controls.Add(CreateSometimesHint(obj, listSometimesHintsSuggestions));
                        }
                        break;

                    case "Chronometers":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<AutoFillTextBox>();
                            ScaleObject(obj);
                            if (obj.Visible)
                                Controls.Add(new Chronometer(obj).ChronoLabel);
                        }
                        break;

                    case "PanelWoth":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<ObjectPanelWotH>();
                            ScaleObject(obj);
                            if (obj.Visible)
                            {
                                var panel = new PanelWothBarren(obj, activeSettings, ScaleFactor);
                                panel.PanelWoth(listPlacesWithTag, obj);
                                Controls.Add(panel);
                                Controls.Add(panel.textBoxCustom.SuggestionContainer);
                                ListUpdatables.Add(panel);
                                panel.SetSuggestionContainer();
                            }
                        }
                        break;

                    case "PanelBarren":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<ObjectPanelBarren>();
                            ScaleObject(obj);
                            if (obj.Visible)
                            {
                                var panel = new PanelWothBarren(obj, activeSettings, ScaleFactor);
                                panel.PanelBarren(listPlacesWithTag, obj);
                                Controls.Add(panel);
                                Controls.Add(panel.textBoxCustom.SuggestionContainer);
                                ListUpdatables.Add(panel);
                                panel.SetSuggestionContainer();
                            }
                        }
                        break;

                    case "GoMode":
                        foreach (var element in category.Value)
                        {
                            var obj = activeSettings.WithDefaults(category.Key, (JObject)element).ToObject<ObjectPointGoMode>();
                            ScaleObject(obj);
                            if (obj.Visible)
                            {
                                goMode = new GoMode(obj, ScaleFactor);
                            }
                        }
                        break;
                }
            }
            // Go Mode must be added last
            if (goMode != null)
            {
                Controls.Add(goMode);
                goMode.SetLocation();
                goModeControl = goMode;
            }
        }

    }

    public class GenericLabel
    {
        public string Text { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int FontSize { get; set; }
        public string FontName { get; set; }
        public FontStyle FontStyle { get; set; }
        public float? HighDpiFontBoost { get; set; }
        public string Color { get; set; }
        public bool Visible { get; set; }
    }

    public class GenericTextBox
    {
        public int X { get; set; }
        public int Y { get; set; }
        public bool Visible { get; set; }
        public Color BackColor { get; set; }
        public int FontSize { get; set; }
        public string FontName { get; set; }
        public FontStyle FontStyle { get; set; }
        public float? HighDpiFontBoost { get; set; }
        public Color FontColor { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
    }

    public class ObjectPoint
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public Size Size { get; set; }
        public bool Visible { get; set; }
        public string[] ImageCollection { get; set; }
        public string[] TinyImageCollection { get; set; }
    }

    public class ObjectPointSong
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public Size Size { get; set; }
        public bool Visible { get; set; }
        public string DragAndDropImageName { get; set; }
        public string[] ImageCollection { get; set; }
        public string[] TinyImageCollection { get; set; }
        public string ActiveSongImage { get; set; }
        public string ActiveTinySongImage { get; set; }
    }

    public class MedallionLabel
    {
        public string[] TextCollection { get; set; }
        public int? DefaultValue { get; set; }
        public bool? Wraparound { get; set; }
        public int? FontSize { get; set; }
        public string FontName { get; set; }
        public FontStyle? FontStyle { get; set; }
        public float? HighDpiFontBoost { get; set; }
    }

    public class ObjectPointMedallion
    {
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public Size Size { get; set; }
        public bool Visible { get; set; }
        public string[] ImageCollection { get; set; }
        public MedallionLabel Label { get; set; }
    }

    public class ObjectPointGrid
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Columns { get; set; }
        public int Rows { get; set; }
        public Size Size { get; set; }
        public Size Spacing { get; set; }
        public bool Visible { get; set; }
        public string[] ImageCollection { get; set; }
        public string[] TinyImageCollection { get; set; }
    }

    public class AutoFillTextBox
    {
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public bool Visible { get; set; }
        public Color BackColor { get; set; }
        public int FontSize { get; set; }
        public string FontName { get; set; }
        public FontStyle FontStyle { get; set; }
        public float? HighDpiFontBoost { get; set; }
        public Color FontColor { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public Color BorderColor { get; set; }
        public int TextPadding { get; set; }
    }

    public class ObjectPanelWotH
    {
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public bool Visible { get; set; }
        public Color BackColor { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int NbMaxRows { get; set; }
        public bool IsScrollable { get; set; }

        public string TextBoxName { get; set; }
        public Color TextBoxBackColor { get; set; }
        public string TextBoxFontName { get; set; }
        public int TextBoxFontSize { get; set; }
        public FontStyle TextBoxFontStyle { get; set; }
        public float? TextBoxHighDpiFontBoost { get; set; }
        public int TextBoxHeight { get; set; }
        public string TextBoxText { get; set; }

        public Color LabelColor { get; set; }
        public Color LabelBackColor { get; set; }
        public string LabelFontName { get; set; }
        public int LabelFontSize { get; set; }
        public FontStyle LabelFontStyle { get; set; }
        public float? LabelHighDpiFontBoost { get; set; }
        public int LabelHeight { get; set; }

        public Size GossipStoneSize { get; set; }
        public int? GossipStoneCount { get; set; }
        public string[] GossipStoneImageCollection { get; set; }
        public int GossipStoneSpacing { get; set; }

        public int? PathGoalCount { get; set; }
        public string[] PathGoalImageCollection { get; set; }
        public int PathGoalSpacing { get; set; }
        public string[] WothColors { get; set; }
        public Color GoalBackColor { get; set; }
    }

    public class ObjectPanelBarren
    {
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public bool Visible { get; set; }
        public Color BackColor { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int NbMaxRows { get; set; }
        public bool IsScrollable { get; set; }

        public string TextBoxName { get; set; }
        public Color TextBoxBackColor { get; set; }
        public string TextBoxFontName { get; set; }
        public int TextBoxFontSize { get; set; }
        public FontStyle TextBoxFontStyle { get; set; }
        public float? TextBoxHighDpiFontBoost { get; set; }
        public int TextBoxWidth { get; set; }
        public int TextBoxHeight { get; set; }
        public string TextBoxText { get; set; }

        public Color LabelColor { get; set; }
        public Color LabelBackColor { get; set; }
        public string LabelFontName { get; set; }
        public int LabelFontSize { get; set; }
        public FontStyle LabelFontStyle { get; set; }
        public float? LabelHighDpiFontBoost { get; set; }
        public int LabelWidth { get; set; }
        public int LabelHeight { get; set; }
    }

    public class ObjectPointGoMode
    {
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public Size Size { get; set; }
        public bool Visible { get; set; }
        public string[] ImageCollection { get; set; }
        public string BackgroundImage { get; set; }
        public float BackgroundImageIntensity { get; set; }
    }

    public class ObjectPointItem : ObjectPoint
    {
        public Size CountPosition { get; set; }
        public int? CountMin { get; set; }
        public int? CountMax { get; set; }
        public int? DefaultValue { get; set; }
        public int? Step { get; set; }
        public int[] Steps { get; set; }
        public bool HideMin { get; set; }
        public string LabelFontName { get; set; }
        public int LabelFontSize { get; set; }
        public FontStyle LabelFontStyle { get; set; }
        public float? LabelHighDpiFontBoost { get; set; }
        public Color LabelColor { get; set; }
        public Color CountMaxLabelColor { get; set; }

        [JsonIgnore] public bool IsCounter { get; set; }

        [JsonIgnore]
        public bool DeclaresCounter =>
            CountMin.HasValue || CountMax.HasValue || DefaultValue.HasValue || Step.HasValue || Steps != null;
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
