using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GSTHD
{
    class DoubleItem : TransparentPictureBox
    {
        // 0 to 3: neither half, left, right, both halves colored; 4 and 5: dragged with the left and right buttons
        readonly List<string> ListImageName;
        bool isMouseDown = false;
        bool isColoredLeft = false;
        bool isColoredRight = false;

        public DoubleItem(ObjectPoint data)
        {
            ListImageName = data.ImageCollection?.ToList() ?? new List<string>();

            if (ListImageName.Count > 0)
            {
                UpdateImage();
                this.SizeMode = PictureBoxSizeMode.StretchImage;
                this.Size = data.Size;
            }

            this.BackColor = Color.Transparent;
            this.Location = new Point(data.X, data.Y);
            this.TabStop = false;
            this.AllowDrop = false;
            this.MouseUp += this.Click_MouseUp;
            this.MouseDown += this.Click_MouseDown;
            this.MouseMove += this.Click_MouseMove;
        }

        private void UpdateImage()
        {
            int index = (isColoredLeft ? 1 : 0) + (isColoredRight ? 2 : 0);
            if (index >= ListImageName.Count) return;
            this.Image = ImageCache.Get(ListImageName[index]);
            this.Name = ListImageName[index];
        }

        private void Click_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                isColoredLeft = !isColoredLeft;
            else if (e.Button == MouseButtons.Right)
                isColoredRight = !isColoredRight;
            else
                return;
            UpdateImage();
        }

        private void Click_MouseDown(object sender, MouseEventArgs e)
        {
            isMouseDown = e.Clicks == 1;
        }

        private void Click_MouseMove(object sender, MouseEventArgs e)
        {
            if (!isMouseDown) return;

            int index = e.Button == MouseButtons.Left ? 4 : e.Button == MouseButtons.Right ? 5 : -1;
            if (index < 0) return;
            isMouseDown = false;
            if (index >= ListImageName.Count) return;

            // TODO change that bool to DragBehaviour.AutocheckDragDrop
            var dropContent = new DragDropContent(false, ListImageName[index]);
            this.DoDragDrop(dropContent, DragDropEffects.Copy);
        }
    }
}
