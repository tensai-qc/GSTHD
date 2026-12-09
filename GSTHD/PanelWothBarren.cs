using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GSTHD
{
    abstract class PanelWothBarren : Panel, IUpdatableFromSettings, IFocusEntry, IKeepsState
    {
        protected readonly Settings Settings;
        public readonly PlaceTextBox Entry;
        internal readonly int NbMaxRows;
        protected readonly Label LabelSettings;
        private readonly int ScrollStep;

        protected abstract int EntryCount { get; }
        protected abstract void AddEntry(string text);
        public abstract void UpdateFromSettings();
        protected abstract object SaveEntries();
        protected abstract void RestoreEntries(object entries);

        public object SaveState() => (SaveEntries(), Entry.Text);

        public void RestoreState(object state)
        {
            if (!(state is ValueTuple<object, string> saved)) return;
            RestoreEntries(saved.Item1);
            if (EntryCount >= NbMaxRows)
                Entry.SetSuggestionsContainerDisabled(true);
            Entry.RestoreState(saved.Item2);
        }

        protected PanelWothBarren(ObjectPanel data, Settings settings, double scale, Dictionary<string, string> placesWithTag,
            int labelWidth, int textBoxWidth)
        {
            Settings = settings;

            this.BackColor = data.BackColor;
            this.Location = new Point(data.X, data.Y);
            this.Name = data.Name;
            this.Size = new Size(data.Width, data.Height);
            this.TabStop = false;
            if (data.IsScrollable)
                this.MouseWheel += Panel_MouseWheel;
            ScrollStep = System.Math.Max(1, (int)System.Math.Round(15 * scale));
            NbMaxRows = data.NbMaxRows;

            LabelSettings = new Label
            {
                ForeColor = data.LabelColor,
                BackColor = data.LabelBackColor,
                Font = Dpi.CreateFittedFont(data.LabelFontName, data.LabelFontSize, data.LabelFontStyle, LabelTexts(placesWithTag)),
                Width = labelWidth,
                Height = data.LabelHeight,
            };

            Entry = new PlaceTextBox
            (
                placesWithTag,
                data.TextBoxBackColor,
                Dpi.CreateFittedFont(data.TextBoxFontName, data.TextBoxFontSize, data.TextBoxFontStyle, placesWithTag.Keys),
                data.TextBoxName,
                new Size(textBoxWidth, data.TextBoxHeight),
                data.TextBoxText,
                TextBox_KeyDown
            );
            Entry.KeyUp += TextBox_KeyUp;
            Entry.MouseClick += TextBox_MouseClick;
            this.Controls.Add(Entry);
        }

        // The places as the labels show them (see AddEntry); the text boxes show them as listed
        private static IEnumerable<string> LabelTexts(Dictionary<string, string> placesWithTag)
        {
            return placesWithTag.Keys.Select(place => place.ToUpper().Trim());
        }

        private void Panel_MouseWheel(object sender, MouseEventArgs e)
        {
            int dy = e.Delta < 0 ? -ScrollStep : (e.Delta > 0 ? ScrollStep : 0);

            if (dy != 0)
            {
                foreach (var element in this.Controls)
                {
                    if (element is Label label)
                        label.Location = new Point(label.Location.X, label.Location.Y + dy);
                    if (element is GossipStone stone)
                        stone.Location = new Point(stone.Location.X, stone.Location.Y + dy);
                    if (element is TextBox box)
                        box.Location = new Point(box.Location.X, box.Location.Y + dy);
                }
            }
            SetSuggestionContainer();
        }

        public void SetSuggestionContainer()
        {
            Entry.SetSuggestionsContainerLocation(this.Location);
            Entry.SuggestionContainer.BringToFront();
        }

        public void FocusEntry()
        {
            Entry.Focus();
        }

        private void TextBox_MouseClick(object sender, MouseEventArgs e)
        {
            ((TextBox)sender).Text = string.Empty;
        }

        private void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;

            e.Handled = true;
            e.SuppressKeyPress = true;
            var textbox = (TextBox)sender;
            if (EntryCount < NbMaxRows)
                AddEntry(textbox.Text);
            textbox.Text = string.Empty;
        }

        private void TextBox_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;

            e.Handled = true;
            e.SuppressKeyPress = true;
            if (EntryCount == NbMaxRows)
            {
                Entry.SetSuggestionsContainerDisabled(true);
                TabNavigation.FocusNext((Control)sender);
            }
        }

        /// <summary>Shows a new entry's label, removed with a middle click, and moves the text box below it.</summary>
        protected void AddEntryLabel(Label label, Action remove)
        {
            this.Controls.Add(label);
            label.MouseClick += (sender, e) =>
            {
                if (e.Button != MouseButtons.Middle) return;
                remove();
                Entry.SetSuggestionsContainerDisabled(false);
            };
            Entry.NewLocation(new Point(0, label.Location.Y + label.Height), this.Location);
        }
    }

    class WothPanel : PanelWothBarren
    {
        public readonly List<WotH> ListWotH = new List<WotH>();

        private readonly int GossipStoneCount;
        private readonly string[] GossipStoneImages;
        private readonly int GossipStoneSpacing;
        private readonly Size GossipStoneSize;
        private readonly int PathGoalCount;
        private readonly string[] PathGoalImages;
        private readonly int PathGoalSpacing;
        private readonly string[] WothColors;
        private readonly Color GoalBackColor;
        private readonly int WothLeftOffset;

        public WothPanel(ObjectPanelWotH data, Settings settings, double scale, Dictionary<string, string> placesWithTag)
            : base(data, settings, scale, placesWithTag, data.Width, data.Width)
        {
            GossipStoneCount = data.GossipStoneCount.GetValueOrDefault(settings.DefaultWothGossipStoneCount);
            GossipStoneImages = data.GossipStoneImageCollection ?? settings.DefaultGossipStoneImages;
            GossipStoneSpacing = data.GossipStoneSpacing;
            GossipStoneSize = data.GossipStoneSize;
            PathGoalCount = data.PathGoalCount.GetValueOrDefault(settings.DefaultPathGoalCount);
            PathGoalImages = data.PathGoalImageCollection ?? settings.DefaultPathGoalImages;
            PathGoalSpacing = data.PathGoalSpacing;
            WothColors = data.WothColors ?? settings.DefaultWothColors;
            GoalBackColor = data.GoalBackColor;
            WothLeftOffset = (int)System.Math.Round(2 * scale);
        }

        protected override int EntryCount => ListWotH.Count;

        public override void UpdateFromSettings()
        {
            foreach (var woth in ListWotH)
                woth.UpdateFromSettings();
        }

        protected override void AddEntry(string text)
        {
            if (text == string.Empty) return;

            var selectedPlace = text.ToUpper().Trim();
            if (!Settings.EnableDuplicateWoth && ListWotH.Any(x => x.Name == selectedPlace)) return;

            var lastLocation = ListWotH.Count > 0
                ? ListWotH.Last().LabelPlace.Location
                : new Point(WothLeftOffset, -LabelSettings.Height);
            var woth = new WotH(Settings, selectedPlace,
                GossipStoneCount, GossipStoneImages, GossipStoneSpacing,
                PathGoalCount, PathGoalImages, PathGoalSpacing,
                lastLocation, LabelSettings, GossipStoneSize, WothColors, GoalBackColor);
            ListWotH.Add(woth);
            AddEntryLabel(woth.LabelPlace, () => RemoveWotH(woth));
            foreach (var gossipStone in woth.listGossipStone)
                this.Controls.Add(gossipStone);
        }

        // Per entry: its place, color and stones
        protected override object SaveEntries() =>
            ListWotH.Select(w => (w.Name, w.ColorIndex, w.listGossipStone.Select(g => g.GetState()).ToArray())).ToList();

        protected override void RestoreEntries(object state)
        {
            if (!(state is List<(string, int, GossipStoneState[])> entries)) return;
            foreach (var (place, color, stones) in entries)
            {
                if (EntryCount >= NbMaxRows) break;
                AddEntry(place);
                var woth = ListWotH.LastOrDefault();
                if (woth == null || woth.Name != place) continue;
                woth.ColorIndex = color;
                for (int i = 0; i < System.Math.Min(stones.Length, woth.listGossipStone.Count); i++)
                    woth.listGossipStone[i].RestoreState(stones[i]);
            }
        }

        private void RemoveWotH(WotH woth)
        {
            ListWotH.Remove(woth);

            this.Controls.Remove(woth.LabelPlace);
            foreach (var gossipStone in woth.listGossipStone)
            {
                this.Controls.Remove(gossipStone);
            }

            for (int i = 0; i < ListWotH.Count; i++)
            {
                var wothLabel = ListWotH[i].LabelPlace;
                var newY = i * wothLabel.Height;
                wothLabel.Location = new Point(wothLabel.Left, newY);

                foreach (var gossipStone in ListWotH[i].listGossipStone)
                    gossipStone.Location = new Point(gossipStone.Location.X, newY);
            }
            Entry.NewLocation(new Point(WothLeftOffset, ListWotH.Count * woth.LabelPlace.Height), this.Location);
        }
    }

    class BarrenPanel : PanelWothBarren
    {
        public readonly List<Barren> ListBarren = new List<Barren>();

        public BarrenPanel(ObjectPanelBarren data, Settings settings, double scale, Dictionary<string, string> placesWithTag)
            : base(data, settings, scale, placesWithTag, data.LabelWidth, data.TextBoxWidth) { }

        protected override int EntryCount => ListBarren.Count;

        public override void UpdateFromSettings()
        {
            foreach (var barren in ListBarren)
                barren.UpdateFromSettings();
        }

        protected override void AddEntry(string text)
        {
            var selectedPlace = text.ToUpper().Trim();
            if (ListBarren.Any(x => x.Name == selectedPlace)) return;

            var lastLocation = ListBarren.Count > 0
                ? ListBarren.Last().LabelPlace.Location
                : new Point(0, -LabelSettings.Height);
            var barren = new Barren(Settings, selectedPlace, lastLocation, LabelSettings);
            ListBarren.Add(barren);
            AddEntryLabel(barren.LabelPlace, () => RemoveBarren(barren));
        }

        protected override object SaveEntries() => ListBarren.Select(b => (b.Name, b.ColorIndex)).ToList();

        protected override void RestoreEntries(object state)
        {
            if (!(state is List<(string, int)> entries)) return;
            foreach (var (place, color) in entries)
            {
                if (EntryCount >= NbMaxRows) break;
                AddEntry(place);
                var barren = ListBarren.LastOrDefault();
                if (barren != null && barren.Name == place) barren.ColorIndex = color;
            }
        }

        private void RemoveBarren(Barren barren)
        {
            ListBarren.Remove(barren);

            this.Controls.Remove(barren.LabelPlace);

            for (int i = 0; i < ListBarren.Count; i++)
            {
                var label = ListBarren[i].LabelPlace;
                label.Location = new Point(0, i * label.Height);
            }
            Entry.NewLocation(new Point(0, ListBarren.Count * barren.LabelPlace.Height), this.Location);
        }
    }
}
