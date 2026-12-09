using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GSTHD
{
    class DoubleItem : TransparentPictureBox, IDraggableAutocheckElement<int>, IKeepsState
    {
        // 0 to 3: neither half, left, right, both halves colored; 4 and 5: the left and right items, to drag
        readonly List<string> ListImageName;
        readonly DraggableAutocheckElementBehaviour<int> DragBehaviour;
        bool isColoredLeft = false;
        bool isColoredRight = false;

        // The half under the cursor when a button was pressed: the item a drag takes
        bool grabbedLeft;
        bool dragged;

        public DoubleItem(ObjectPoint data, Settings settings)
        {
            ListImageName = data.ImageCollection?.ToList() ?? new List<string>();

            if (ListImageName.Count > 0)
            {
                UpdateImage();
                this.SizeMode = PictureBoxSizeMode.StretchImage;
                this.Size = data.Size;
            }

            DragBehaviour = new DraggableAutocheckElementBehaviour<int>(this, settings);

            this.BackColor = Color.Transparent;
            this.Location = new Point(data.X, data.Y);
            this.TabStop = false;
            this.AllowDrop = false;
            this.MouseDown += Click_MouseDown;
            this.MouseUp += Click_MouseUp;
            this.MouseMove += DragBehaviour.Mouse_Move_WithAutocheck;
        }

        private void UpdateImage()
        {
            int index = GetState();
            if (index >= ListImageName.Count) return;
            this.Image = ImageCache.Get(ListImageName[index]);
            this.Name = ListImageName[index];
        }

        private void Click_MouseDown(object sender, MouseEventArgs e)
        {
            grabbedLeft = e.X < Width / 2;
            dragged = false;
            DragBehaviour.Mouse_ClickDown(sender, e);
        }

        private void Click_MouseUp(object sender, MouseEventArgs e)
        {
            if (!dragged)
            {
                if (e.Button == MouseButtons.Left)
                    isColoredLeft = !isColoredLeft;
                else if (e.Button == MouseButtons.Right)
                    isColoredRight = !isColoredRight;
                UpdateImage();
            }
            DragBehaviour.Mouse_ClickUp(sender, e);
        }

        public int GetState()
        {
            return (isColoredLeft ? 1 : 0) + (isColoredRight ? 2 : 0);
        }

        public void SetState(int state)
        {
            isColoredLeft = (state & 1) != 0;
            isColoredRight = (state & 2) != 0;
            UpdateImage();
        }

        public object SaveState() => GetState();

        public void RestoreState(object state)
        {
            if (state is int halves) SetState(halves & 3);
        }

        // Auto-check drag: the half dragged gets colored
        public void IncrementState()
        {
            SetGrabbedHalf(true);
        }

        public void DecrementState()
        {
            SetGrabbedHalf(false);
        }

        public void ResetState()
        {
            SetState(0);
        }

        private void SetGrabbedHalf(bool colored)
        {
            if (grabbedLeft) isColoredLeft = colored;
            else isColoredRight = colored;
            UpdateImage();
        }

        public void StartDragDrop()
        {
            dragged = true;
            int index = grabbedLeft ? 4 : 5;
            if (index >= ListImageName.Count) return;

            var dropContent = new DragDropContent(DragBehaviour.AutocheckDragDrop, ListImageName[index]);
            DoDragDrop(dropContent, DragDropEffects.Copy);
        }

        public void SaveChanges() { }
        public void CancelChanges() { }
    }
}
