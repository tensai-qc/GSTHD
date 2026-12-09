using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GSTHD
{
    class WotH
    {
        public Settings Settings;

        public LabelExtended LabelPlace;
        public List<GossipStone> listGossipStone = new List<GossipStone>();
        public string Name;

        private readonly Color[] Colors;
        private int colorIndex;
        private int MinIndex;

        public int ColorIndex
        {
            get => colorIndex;
            set
            {
                colorIndex = System.Math.Max(0, System.Math.Min(value, Colors.Length - 1));
                UpdateColor();
            }
        }

        public WotH(Settings settings,
            string selectedPlace,
            int gossipStoneCount, string[] wothItemImageList, int gossipStoneSpacing,
            int pathGoalCount, string[] pathGoalImageList, int pathGoalSpacing,
            Point lastLabelLocation, Label labelSettings, Size gossipStoneSize, string[] wothColors, Color goalBackColor)
        {
            Settings = settings;
            Name = selectedPlace;

            var labelStartX = 0;

            if (pathGoalCount > 0)
            {
                labelStartX += pathGoalCount * (gossipStoneSize.Width + pathGoalSpacing) - pathGoalSpacing;
            }
            int panelWidth = labelSettings.Width;
            int labelWidth = panelWidth - labelStartX - gossipStoneCount * (gossipStoneSize.Width + gossipStoneSpacing) + gossipStoneSpacing;

            var gossipStoneStartX = panelWidth - gossipStoneCount * (gossipStoneSize.Width + gossipStoneSpacing) + gossipStoneSpacing;

            LabelPlace = new LabelExtended
            {
                Name = Guid.NewGuid().ToString(),
                Text = selectedPlace,
                ForeColor = labelSettings.ForeColor,
                BackColor = labelSettings.BackColor,
                Font = labelSettings.Font,
                Width = labelWidth,
                Height = labelSettings.Height,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
            };
            LabelPlace.Location = new Point(labelStartX, lastLabelLocation.Y + LabelPlace.Height);
            LabelPlace.MouseDown += new MouseEventHandler(Mouse_ClickDown);

            if (wothItemImageList.Length > 0)
            {
                for (int i = 0; i < gossipStoneCount; i++)
                {
                    GossipStone newGossipStone = new GossipStone(Settings, Name + "_GossipStone" + i, 0, 0, wothItemImageList, gossipStoneSize, false, goalBackColor);
                    newGossipStone.Location =
                        new Point(gossipStoneStartX + (newGossipStone.Width + gossipStoneSpacing) * i, LabelPlace.Location.Y);
                    listGossipStone.Add(newGossipStone);
                }
            }

            if (pathGoalImageList != null && pathGoalImageList.Length > 0)
            {
                for (int i = 0; i < pathGoalCount; i++)
                {
                    GossipStone newGossipStone = new GossipStone(Settings, Name + "_GoalGossipStone" + i, 0, 0, pathGoalImageList, gossipStoneSize, true, goalBackColor);
                    newGossipStone.Location =
                        new Point((newGossipStone.Width + pathGoalSpacing) * i, LabelPlace.Location.Y);
                    listGossipStone.Add(newGossipStone);
                }
            }

            Colors = new Color[wothColors.Length + 1];
            for (int i = 0; i < wothColors.Length; i++)
            {
                Colors[i + 1] = Color.FromName(wothColors[i]);
            }
            colorIndex = Settings.DefaultWothColorIndex + 1;
            UpdateFromSettings();
        }

        public void UpdateFromSettings()
        {
            MinIndex = Settings.EnableLastWoth ? 0 : 1;
            Colors[0] = Color.FromKnownColor(Settings.LastWothColor);
            UpdateColor();
        }

        public void UpdateColor()
        {
            LabelPlace.ForeColor = Colors[colorIndex];
        }

        private void Mouse_ClickDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && colorIndex < Colors.Length - 1)
            {
                colorIndex++;
            }
            else if (e.Button == MouseButtons.Right && colorIndex > MinIndex)
            {
                colorIndex--;
            }
            UpdateColor();
        }
    }
}
