using System;
using System.Drawing;
using System.Windows.Forms;

namespace GSTHD
{
    public class Medallion : TransparentPictureBox, IUpdatableFromSettings, IProgressibleElement, IDraggableAutocheckElement<int>, IKeepsState
    {
        private readonly Settings Settings;
        private readonly ProgressibleElementBehaviour ProgressBehaviour;
        private readonly DraggableAutocheckElementBehaviour<int> DragBehaviour;

        private string[] ImageNames;
        private string[] DungeonNames;
        private int ImageIndex = 0;

        private int DefaultDungeonIndex;
        private int DungeonIndex;

        public Label SelectedDungeon;

        public Medallion(ObjectPointMedallion data, Settings settings)
        {
            Settings = settings;

            if (data.ImageCollection == null)
                ImageNames = new string[0];
            else
                ImageNames = data.ImageCollection;

            DungeonNames = data.Label.TextCollection;
            DefaultDungeonIndex = data.Label.DefaultValue.Value;
            DungeonIndex = DefaultDungeonIndex;

            Name = data.Name;
            BackColor = Color.Transparent;

            if (ImageNames.Length > 0)
            {
                UpdateImage();
                SizeMode = PictureBoxSizeMode.StretchImage;
                Size = data.Size;
            }

            ProgressBehaviour = new ProgressibleElementBehaviour(this);
            DragBehaviour = new DraggableAutocheckElementBehaviour<int>(this, Settings);

            Location = new Point(data.X, data.Y);
            TabStop = false;
            AllowDrop = false;
            DragBehaviour.Attach(this, ProgressBehaviour);

            SelectedDungeon = new TransparentLabel
            {
                Font = Dpi.CreateFont(data.Label.FontName,data.Label.FontSize.Value, data.Label.FontStyle.Value),
                Text = DungeonNames[DefaultDungeonIndex],
                BackColor = Color.Transparent,
                ForeColor = Color.White,
                AutoSize = true,
                BackdropOpacity = 128,
            };

            SelectedDungeon.Location = new Point(Location.X + Size.Width / 2, (int)(Location.Y + Size.Height * 0.75));

            DragBehaviour.Attach(SelectedDungeon, ProgressBehaviour);

            UpdateFromSettings();
        }

        public void UpdateFromSettings()
        {
            MouseWheel -= HandleMouseWheel;
            MouseWheel -= Mouse_Wheel_WithWraparound;
            SelectedDungeon.MouseWheel -= HandleMouseWheel;
            SelectedDungeon.MouseWheel -= Mouse_Wheel_WithWraparound;

            if (Settings.WraparoundDungeonNames)
            {
                MouseWheel += Mouse_Wheel_WithWraparound;
                SelectedDungeon.MouseWheel += Mouse_Wheel_WithWraparound;
            }
            else
            {
                MouseWheel += HandleMouseWheel;
                SelectedDungeon.MouseWheel += HandleMouseWheel;
            }
        }

        public void SetSelectedDungeonLocation()
        {
            SelectedDungeon.Location = new Point(Location.X + Size.Width / 2 - SelectedDungeon.Width / 2, (int)(Location.Y + Size.Height * 0.75));
        }

        public void HandleMouseWheel(object sender, MouseEventArgs e)
        {
            if (e.Delta != 0)
            {
                var scrolls = e.Delta / SystemInformation.MouseWheelScrollDelta;
                DungeonIndex += (Settings.InvertScrollWheel ? scrolls : -scrolls);
                if (DungeonIndex < 0) DungeonIndex = 0;
                else if (DungeonIndex >= DungeonNames.Length) DungeonIndex = DungeonNames.Length - 1;
                SelectedDungeon.Text = DungeonNames[DungeonIndex];
                SetSelectedDungeonLocation();
            }
        }

        private void Mouse_Wheel_WithWraparound(object sender, MouseEventArgs e)
        {
            if (e.Delta != 0)
            {
                var scrolls = e.Delta / SystemInformation.MouseWheelScrollDelta;
                var newIndex = DungeonIndex + (Settings.InvertScrollWheel ? scrolls : -scrolls);
                DungeonIndex = Util.Math.EMod(newIndex, DungeonNames.Length);
                SelectedDungeon.Text = DungeonNames[DungeonIndex];
                SetSelectedDungeonLocation();
            }
        }

        private void UpdateImage()
        {
            if (ImageNames.Length == 0) return;
            Image = ImageCache.Get(ImageNames[ImageIndex]);
            SelectedDungeon?.Invalidate();
        }

        public int GetState()
        {
            return ImageIndex;
        }

        public void SetState(int state)
        {
            ImageIndex = state;
            UpdateImage();
        }

        public object SaveState() => (ImageIndex, DungeonIndex);

        public void RestoreState(object state)
        {
            if (!(state is ValueTuple<int, int> saved)) return;
            if (saved.Item1 < ImageNames.Length) SetState(saved.Item1);
            if (saved.Item2 < DungeonNames.Length)
            {
                DungeonIndex = saved.Item2;
                SelectedDungeon.Text = DungeonNames[DungeonIndex];
                SetSelectedDungeonLocation();
            }
        }

        public void IncrementState()
        {
            if (ImageIndex < ImageNames.Length - 1) ImageIndex += 1;
            UpdateImage();
        }

        public void DecrementState()
        {
            if (ImageIndex > 0) ImageIndex -= 1;
            UpdateImage();
        }

        public void ResetState()
        {
            DungeonIndex = DefaultDungeonIndex;
            SelectedDungeon.Text = DungeonNames[DungeonIndex];
            SetSelectedDungeonLocation();
        }

        public void StartDragDrop()
        {
            if (ImageNames.Length == 0) return;

            var dropContent = new DragDropContent(DragBehaviour.AutocheckDragDrop, ImageNames[System.Math.Min(1, ImageNames.Length - 1)]);
            DoDragDrop(dropContent, DragDropEffects.Copy);
        }

        public void SaveChanges() { }
        public void CancelChanges() { }
    }
}
