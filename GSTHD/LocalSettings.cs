using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace GSTHD
{
    public class LocalSettings
    {
        public static string LocalSettingsFileName = @"settings.json";

        private const Settings.SongMarkerBehaviourOption DefaultSongMarkerBehaviour = Settings.SongMarkerBehaviourOption.DropAndCheck;

        public string ActiveLayout { get; set; } = string.Empty;
        public bool InvertScrollWheel { get; set; } = false;
        public Settings.DragButtonOption DragButton { get; set; } = Settings.DragButtonOption.Middle;
        public Settings.DragButtonOption AutocheckDragButton { get; set; } = Settings.DragButtonOption.None;
        public int MinDragThreshold { get; set; } = 6;
        public bool MoveLocationToSong { get; set; } = false;
        public Settings.SongMarkerBehaviourOption SongMarkerBehaviour { get; set; } = DefaultSongMarkerBehaviour;
        public string[] DefaultSongMarkerImages { get; set; } = new string[0];
        public string[] DefaultGossipStoneImages { get; set; } = new string[0];
        public string[] DefaultPathGoalImages { get; set; } = new string[0];
        public int DefaultPathGoalCount { get; set; } = 0;
        public int DefaultWothGossipStoneCount { get; set; } = 4;
        public string[] DefaultWothColors { get; set; } = new string[]
        {
            "White",
            "Orange",
            "Crimson",
        };
        public string[] DefaultBarrenColors { get; set; } = new string[]
        {
            "White",
            "Gold",
        };
        public int DefaultWothColorIndex { get; set; } = 0;
        public bool EnableDuplicateWoth { get; set; } = true;
        public bool EnableLastWoth { get; set; } = false;
        public bool EnableBarrenColors { get; set; } = true;
        public KnownColor LastWothColor { get; set; } = KnownColor.BlueViolet;
        public Color GoalBackColor { get; set; } = Color.Transparent;
        public float HighDpiFontBoost { get; set; } = 5;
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
        public MedallionLabel DefaultDungeonNames { get; set; } = new MedallionLabel()
        {
            TextCollection = new string[] { "????", "FREE", "DEKU", "DC", "JABU", "FOREST", "FIRE", "WATER", "SHADOW", "SPIRIT" },
            DefaultValue = 0,
            Wraparound = true,
            FontName = "Consolas",
            FontSize = 8,
            FontStyle = FontStyle.Bold,
            HighDpiFontBoost = 15,
        };
    }
}
