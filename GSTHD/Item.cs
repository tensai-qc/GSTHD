using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GSTHD
{
    public class Item : TransparentPictureBox, IProgressibleElement<int>, IDraggableAutocheckElement<int>
    {
        private readonly Settings Settings;
        private readonly ProgressibleElementBehaviour<int> ProgressBehaviour;
        private readonly DraggableAutocheckElementBehaviour<int> DragBehaviour;

        private readonly string[] ImageNames;
        private int ImageIndex = 0;

        public Item(ObjectPoint data, Settings settings)
        {
            Settings = settings;

            if (data.ImageCollection == null)
                ImageNames = new string[0];
            else
                ImageNames = data.ImageCollection;

            Name = data.Name;
            BackColor = Color.Transparent;

            if (ImageNames.Length > 0)
            {
                UpdateImage();
                SizeMode = PictureBoxSizeMode.StretchImage;
                Size = data.Size;
            }

            ProgressBehaviour = new ProgressibleElementBehaviour<int>(this, Settings);
            DragBehaviour = new DraggableAutocheckElementBehaviour<int>(this, Settings);

            Location = new Point(data.X, data.Y);
            TabStop = false;
            AllowDrop = false;
            MouseUp += DragBehaviour.Mouse_ClickUp;
            MouseDown += ProgressBehaviour.Mouse_ClickDown;
            MouseDown += DragBehaviour.Mouse_ClickDown;
            MouseMove += DragBehaviour.Mouse_Move_WithAutocheck;
            MouseWheel += Mouse_Wheel;
        }

        private void Mouse_Wheel(object sender, MouseEventArgs e)
        {
            ProgressBehaviour.HandleMouseWheel(sender, e);
            DragBehaviour.HandleMouseWheel(sender, e);
        }

        public void HandleMouseWheel(object sender, MouseEventArgs e)
        {
            if (e.Delta != 0)
            {
                var scrolls = e.Delta / SystemInformation.MouseWheelScrollDelta;
                ImageIndex += Settings.InvertScrollWheel ? scrolls : -scrolls;
                if (ImageIndex < 0) ImageIndex = 0;
                else if (ImageIndex >= ImageNames.Length) ImageIndex = ImageNames.Length - 1;
                UpdateImage();
            }
        }

        private void UpdateImage()
        {
            Image = ImageCache.Get(ImageNames[ImageIndex]);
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
            ImageIndex = 0;
            UpdateImage();
        }

        public void StartDragDrop()
        {
            int first = ImageNames.Length > 1 ? 1 : 0;
            var dropContent = new DragDropContent(DragBehaviour.AutocheckDragDrop, ImageNames[first])
            {
                ImageCollection = ImageNames.Skip(first).ToArray(),
                ImageIndex = 0,
            };
            DoDragDrop(dropContent, DragDropEffects.Copy);
        }

        public void SaveChanges() { }
        public void CancelChanges() { }
    }
}
