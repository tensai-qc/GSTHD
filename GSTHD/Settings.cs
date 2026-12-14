using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Drawing;

namespace GSTHD
{
    public class Settings
    {
        [JsonConverter(typeof(StringEnumConverter))]
        public enum SongMarkerBehaviourOption
        {
            None,
            CheckOnly,
            DropOnly,
            DropAndCheck,
            DragAndDrop,
            Full,
        }

        [JsonConverter(typeof(StringEnumConverter))]
        public enum DragButtonOption
        {
            None,
            Left,
            Middle,
            Right,
            LeftAndRight,
        }

        private readonly LocalSettings Local;
        private readonly LayoutSettings Layout;

        public string ActiveLayout { get => Local.ActiveLayout; }
        public bool InvertScrollWheel { get => Local.InvertScrollWheel; }
        public DragButtonOption DragButton { get => Local.DragButton; }
        public DragButtonOption AutocheckDragButton { get => Local.AutocheckDragButton; }
        public int MinDragThreshold { get => Local.MinDragThreshold; }
        public bool MoveLocationToSong { get => Local.MoveLocationToSong; }
        public SongMarkerBehaviourOption SongMarkerBehaviour { get => Local.SongMarkerBehaviour; }
        public bool SongMarkerChecks => SongMarkerBehaviour == SongMarkerBehaviourOption.CheckOnly
            || SongMarkerBehaviour == SongMarkerBehaviourOption.DropAndCheck || SongMarkerBehaviour == SongMarkerBehaviourOption.Full;
        public bool SongMarkerTakesDrops => SongMarkerBehaviour != SongMarkerBehaviourOption.None
            && SongMarkerBehaviour != SongMarkerBehaviourOption.CheckOnly;
        public bool SongMarkerDrags => SongMarkerBehaviour == SongMarkerBehaviourOption.DragAndDrop
            || SongMarkerBehaviour == SongMarkerBehaviourOption.Full;
        public string[] DefaultSongMarkerImages { get => Layout.DefaultSongMarkerImages ?? Local.DefaultSongMarkerImages; }
        public string[] DefaultGossipStoneImages { get => Layout.DefaultGossipStoneImages ?? Local.DefaultGossipStoneImages; }
        public string[] DefaultPathGoalImages { get => Layout.DefaultPathGoalImages ?? Local.DefaultPathGoalImages; }
        public int DefaultPathGoalCount { get => Layout.DefaultPathGoalCount.GetValueOrDefault(Local.DefaultPathGoalCount); }
        public int DefaultWothGossipStoneCount { get => Layout.DefaultWothGossipStoneCount.GetValueOrDefault(Local.DefaultWothGossipStoneCount); }
        public string[] DefaultWothColors { get => Layout.WothColors ?? Local.DefaultWothColors; }
        public string[] DefaultBarrenColors { get => Layout.BarrenColors ?? Local.DefaultBarrenColors; }
        public int DefaultWothColorIndex { get => Layout.DefaultWothColorIndex.GetValueOrDefault(Local.DefaultWothColorIndex); }
        public bool EnableDuplicateWoth { get => Local.EnableDuplicateWoth; }
        public bool EnableLastWoth { get => Local.EnableLastWoth; }
        public bool EnableBarrenColors { get => Local.EnableBarrenColors; }
        public KnownColor LastWothColor { get => Local.LastWothColor; }
        public bool WraparoundDungeonNames => Local.DefaultDungeonNames?.Wraparound ?? true;
        public MedallionLabel DefaultDungeonNames => MedallionLabel.WithDefaults(Layout?.DefaultDungeonNames, Local.DefaultDungeonNames);
        private static readonly JObject BuiltInTextBoxes = new JObject { ["TextPadding"] = 4 };

        // Their elements take the defaults of the category they extend first
        private static readonly Dictionary<string, string> ExtendedCategories = new Dictionary<string, string>
        {
            ["CollectedItems"] = "Items",
            ["SometimesHints"] = "TextBoxes",
        };

        private static readonly JsonMergeSettings DefaultsMerge = new JsonMergeSettings
        {
            MergeArrayHandling = MergeArrayHandling.Replace,
            MergeNullValueHandling = MergeNullValueHandling.Ignore,
            PropertyNameComparison = StringComparison.OrdinalIgnoreCase,
        };

        public JObject WithDefaults(string category, JObject element)
        {
            var result = new JObject();
            foreach (JObject defaults in DefaultLayers(category))
            {
                if (defaults != null) result.Merge(WithCurrentNames(category, defaults), DefaultsMerge);
            }
            result.Merge(WithCurrentNames(category, element), DefaultsMerge);
            return result;
        }

        private static readonly Dictionary<string, string> FormerItemNames = new Dictionary<string, string>
        {
            ["LabelFontName"] = "FontName",
            ["LabelFontSize"] = "FontSize",
            ["LabelFontStyle"] = "FontStyle",
            ["LabelColor"] = "FontColor",
            ["CountMaxLabelColor"] = "CountMaxFontColor",
        };

        // Still read: layouts written for older versions
        private static readonly Dictionary<string, Dictionary<string, string>> FormerNames = new Dictionary<string, Dictionary<string, string>>
        {
            ["Items"] = FormerItemNames,
            ["CollectedItems"] = FormerItemNames,
            ["Labels"] = new Dictionary<string, string> { ["Color"] = "FontColor" },
        };

        // Renamed before merging, so that a layer's new name replaces another layer's former one
        internal static JObject WithCurrentNames(string category, JObject obj)
        {
            if (!FormerNames.TryGetValue(category, out var names)) return obj;

            var result = (JObject)obj.DeepClone();
            foreach (var name in names)
            {
                var former = result.Property(name.Key, StringComparison.OrdinalIgnoreCase);
                if (former == null) continue;
                former.Remove();
                if (result.Property(name.Value, StringComparison.OrdinalIgnoreCase) == null)
                    result[name.Value] = former.Value;
            }
            return result;
        }

        private IEnumerable<JObject> DefaultLayers(string category)
        {
            ExtendedCategories.TryGetValue(category, out string extended);
            if (category == "TextBoxes" || extended == "TextBoxes")
                yield return BuiltInTextBoxes;

            foreach (CategoryDefaults source in new CategoryDefaults[] { Local, Layout })
            {
                if (source == null) continue;
                if (extended != null)
                    yield return source.For(extended);
                yield return source.For(category);
            }
        }

        public Settings(LocalSettings local, LayoutSettings layout)
        {
            Local = local;
            Layout = layout;
        }
    }

    /// <summary>The DefaultXxx sections of settings.json and of layouts, Xxx being a layout category.</summary>
    public abstract class CategoryDefaults
    {
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultLabels { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultTextBoxes { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultItems { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultCollectedItems { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultSongs { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultDoubleItems { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultMedallions { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultGuaranteedHints { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultGossipStones { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultGossipStoneGrids { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultSometimesHints { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultChronometers { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultPanelWoth { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultPanelBarren { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public JObject DefaultGoMode { get; set; }

        public JObject For(string category) =>
            (JObject)typeof(CategoryDefaults).GetProperty("Default" + category)?.GetValue(this);
    }
}
