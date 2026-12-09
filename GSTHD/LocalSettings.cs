using System;
using System.Drawing;

namespace GSTHD
{
    public class LocalSettings : CategoryDefaults
    {
        public static string LocalSettingsFileName = @"settings.json";

        private const Settings.SongMarkerBehaviourOption DefaultSongMarkerBehaviour = Settings.SongMarkerBehaviourOption.DropAndCheck;

        public string ActiveLayout { get; set; } = string.Empty;
        public int Scale { get; set; } = 100;
        public bool ResizeByEdges { get; set; } = true;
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
        public MedallionLabel DefaultDungeonNames { get; set; } = new MedallionLabel()
        {
            TextCollection = new string[] { "????", "FREE", "DEKU", "DC", "JABU", "FOREST", "FIRE", "WATER", "SHADOW", "SPIRIT" },
            DefaultValue = 0,
            Wraparound = true,
            FontName = "Consolas",
            FontSize = TextSize.Points(8),
            FontStyle = FontStyle.Bold,
        };
    }
}
