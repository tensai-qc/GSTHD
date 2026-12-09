using System.Drawing;
using System.Windows.Forms;

namespace GSTHD
{
    public struct GossipStoneState
    {
        public bool HoldsImage;
        public string HeldImageName;
        public int ImageIndex;
        public string[] HeldCollection;
        public int HeldIndex;
    }

    public class GossipStone : TransparentPictureBox, IProgressibleElement, IDraggableElement<GossipStoneState>, IKeepsState
    {
        private readonly Settings Settings;
        private readonly ProgressibleElementBehaviour ProgressBehaviour;
        private readonly DraggableElementBehaviour<GossipStoneState> DragBehaviour;

        private string[] ImageNames;
        private bool HoldsImage;
        private string HeldImageName;
        private int ImageIndex = 0;
        private bool RemoveImage;
        private bool Reversable;

        private string[] HeldCollection;
        private int HeldIndex;

        Size GossipStoneSize;

        public GossipStone(ObjectPoint data, Settings settings, bool reversable, Color backColor)
            : this(settings, data.Name, data.X, data.Y, data.ImageCollection, data.Size, reversable, backColor) { }

        public GossipStone(Settings settings, string name, int x, int y, string[] imageCollection, Size imageSize, bool reversable, Color backColor)
        {
            Settings = settings;

            if (imageCollection == null)
                ImageNames = Settings.DefaultGossipStoneImages;
            else
                ImageNames = imageCollection;

            Name = name;
            GossipStoneSize = imageSize;

            if (ImageNames.Length > 0)
            {
                UpdateImage();
                this.SizeMode = PictureBoxSizeMode.StretchImage;
                this.Size = GossipStoneSize;
            }

            ProgressBehaviour = new ProgressibleElementBehaviour(this);
            DragBehaviour = new DraggableElementBehaviour<GossipStoneState>(this, Settings);

            this.BackColor = backColor;
            this.Location = new Point(x, y);
            this.TabStop = false;
            this.AllowDrop = true;

            this.MouseUp += DragBehaviour.Mouse_ClickUp;
            this.MouseDown += ProgressBehaviour.Mouse_ClickDown;
            this.MouseDown += DragBehaviour.Mouse_ClickDown;
            this.MouseMove += Mouse_Move;
            this.DragEnter += Mouse_DragEnter;
            this.DragDrop += Mouse_DragDrop;
            this.MouseWheel += Mouse_Wheel;

            this.Reversable = reversable;
        }

        private void Mouse_DragEnter(object sender, DragEventArgs e)
        {
            e.Effect = e.AllowedEffect;
        }

        private void Mouse_DragDrop(object sender, DragEventArgs e)
        {
            ImageIndex = 0;
            HoldsImage = true;
            var dropContent = (DragDropContent)e.Data.GetData(typeof(DragDropContent));

            var collection = dropContent.ImageCollection;
            if (collection != null && collection.Length > 0)
            {
                HeldCollection = collection;
                HeldIndex = System.Math.Max(0, System.Math.Min(dropContent.ImageIndex, collection.Length - 1));
                HeldImageName = HeldCollection[HeldIndex];
            }
            else
            {
                HeldCollection = new[] { dropContent.ImageName };
                HeldIndex = 0;
                HeldImageName = dropContent.ImageName;
            }

            UpdateImage();
            DragBehaviour.SaveChanges();
        }

        public void Mouse_ClickUp(object sender, MouseEventArgs e)
        {
            DragBehaviour.Mouse_ClickUp(sender, e);
        }

        public void Mouse_Move(object sender, MouseEventArgs e)
        {
            if (HoldsImage)
            {
                DragBehaviour.Mouse_Move(sender, e);
            }
        }

        private void Mouse_Wheel(object sender, MouseEventArgs e)
        {
            HandleMouseWheel(sender, e);
            DragBehaviour.HandleMouseWheel(sender, e);

            if (e is HandledMouseEventArgs handled)
                handled.Handled = true;
        }

        public void HandleMouseWheel(object sender, MouseEventArgs e)
        {
            if (e.Delta == 0) return;

            var scrolls = e.Delta / SystemInformation.MouseWheelScrollDelta;
            int delta = Settings.InvertScrollWheel ? scrolls : -scrolls;
            if (delta == 0) return;

            if (HoldsImage && HeldCollection != null)
            {
                HeldIndex = System.Math.Max(0, System.Math.Min(HeldIndex + delta, HeldCollection.Length - 1));
                HeldImageName = HeldCollection[HeldIndex];
            }
            else
            {
                if (ImageNames.Length == 0) return;

                if (Reversable)
                    ImageIndex = ((ImageIndex + delta) % ImageNames.Length + ImageNames.Length) % ImageNames.Length;
                else
                    ImageIndex = System.Math.Max(0, System.Math.Min(ImageIndex + delta, ImageNames.Length - 1));
            }

            UpdateImage();
        }

        private void UpdateImage()
        {
            if (HoldsImage)
            {
                Image = ImageCache.Get(HeldImageName);
            }
            else
            {
                Image = ImageCache.Get(ImageNames[ImageIndex]);
            }
        }

        public GossipStoneState GetState()
        {
            return new GossipStoneState()
            {
                HoldsImage = HoldsImage,
                HeldImageName = HeldImageName,
                ImageIndex = ImageIndex,
                HeldCollection = HeldCollection,
                HeldIndex = HeldIndex,
            };
        }

        public void SetState(GossipStoneState state)
        {
            HoldsImage = state.HoldsImage;
            HeldImageName = state.HeldImageName;
            ImageIndex = state.ImageIndex;
            HeldCollection = state.HeldCollection;
            HeldIndex = state.HeldIndex;
        }

        public object SaveState() => GetState();

        public void RestoreState(object state)
        {
            if (!(state is GossipStoneState saved) || saved.ImageIndex >= ImageNames.Length) return;
            if (saved.HoldsImage && saved.HeldImageName == null) return;
            SetState(saved);
            UpdateImage();
        }

        public void IncrementState()
        {
            if (HoldsImage && HeldCollection != null)
            {
                if (HeldIndex < HeldCollection.Length - 1)
                {
                    HeldIndex += 1;
                    HeldImageName = HeldCollection[HeldIndex];
                    UpdateImage();
                }
                return;
            }

            RemoveImage = true;
            if (ImageIndex < ImageNames.Length - 1)
            {
                ImageIndex += 1;
            }
            else if (this.Reversable == true)
            {
                ImageIndex = 0;
            }
            UpdateImage();
        }

        public void DecrementState()
        {
            if (HoldsImage && HeldCollection != null)
            {
                if (HeldIndex > 0)
                {
                    HeldIndex -= 1;
                    HeldImageName = HeldCollection[HeldIndex];
                    UpdateImage();
                }
                else
                {
                    RemoveImage = true;
                }
                return;
            }

            RemoveImage = true;
            if (ImageIndex > 0)
            {
                ImageIndex -= 1;
            }
            else if (this.Reversable == true)
            {
                ImageIndex = ImageNames.Length - 1;
            }
            UpdateImage();
        }

        public void ResetState()
        {
            RemoveImage = true;
            ImageIndex = 0;
            UpdateImage();
        }

        public void StartDragDrop()
        {
            var dropContent = new DragDropContent(false, HeldImageName)
            {
                ImageCollection = HeldCollection,
                ImageIndex = HeldIndex,
            };

            HoldsImage = false;
            HeldCollection = null;
            HeldIndex = 0;
            UpdateImage();

            DoDragDrop(dropContent, DragDropEffects.Copy);
            SaveChanges();
        }

        public void SaveChanges()
        {
            if (RemoveImage)
            {
                HoldsImage = false;
                HeldCollection = null;
                HeldIndex = 0;
                RemoveImage = false;
                UpdateImage();
            }
        }

        public void CancelChanges() { }
    }
}
