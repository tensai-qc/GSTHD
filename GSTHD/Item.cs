using System;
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

        private int Count;
        private readonly int CountMin;
        private readonly int CountMax;
        private readonly int CountDefault;
        private readonly int Step;
        private readonly int[] Steps;
        private int StepIndex = 0;

        private readonly Label ItemCount;
        private readonly bool HideMin;
        private readonly Color LabelColor;
        private readonly Color CountMaxLabelColor;

        private int ImageIndex
        {
            get
            {
                int countIndex = Steps != null
                    ? StepIndex
                    : (Count - CountMin) / Step;
                return System.Math.Max(0, System.Math.Min(countIndex, ImageNames.Length - 1));
            }
        }

        public Item(ObjectPointItem data, Settings settings, double scale = 1.0)
        {
            Settings = settings;

            ImageNames = data.ImageCollection ?? new string[0];

            if (data.IsCounter)
            {
                Steps = data.Steps != null && data.Steps.Length > 0 ? data.Steps : null;
                CountMin = Steps != null ? Steps[0] : data.CountMin ?? 0;
                CountMax = Steps != null ? Steps[Steps.Length - 1] : data.CountMax ?? 100;
                CountDefault = Steps != null ? Steps[0] : CountMin > 0 ? CountMin : data.DefaultValue ?? 0;
                int step = data.Step ?? 1;
                Step = step == 0 ? 1 : step;
                HideMin = data.HideMin;
                LabelColor = data.LabelColor;
                CountMaxLabelColor = data.CountMaxLabelColor;
            }
            else
            {
                CountMin = 0;
                CountMax = System.Math.Max(0, ImageNames.Length - 1);
                CountDefault = 0;
                Step = 1;
            }

            Count = Steps != null
                ? Steps[0]
                : System.Math.Min(System.Math.Max(CountMin, CountDefault), CountMax);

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

            if (data.IsCounter)
            {
                var countPosition = data.CountPosition.IsEmpty
                    ? new Size(0, -(int)System.Math.Round(7 * scale))
                    : data.CountPosition;

                int labelW = System.Math.Max(1, (int)System.Math.Round(40 * scale));
                int labelH = System.Math.Max(1, (int)System.Math.Round(30 * scale));

                ItemCount = new TransparentLabel
                {
                    BackColor = Color.Transparent,
                    BorderStyle = BorderStyle.None,
                    Text = HideMin && Count == CountMin ? "" : Count.ToString(),
                    Font = Dpi.CreateFont(
                        data.LabelFontName ?? SystemFonts.DefaultFont.Name,
                        // scale includes the display DPI, which a size in points already follows
                        data.LabelFontSize > 0 ? data.LabelFontSize : System.Math.Max(1, (int)System.Math.Round(10 * scale / Dpi.Scale)),
                        data.LabelFontStyle,
                        data.LabelHighDpiFontBoost),
                    ForeColor = data.LabelColor,
                    AutoSize = false,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Height = labelH,
                    Width = labelW,
                    Location = new Point(
                        (data.Size.Width / 2) + countPosition.Width - (int)System.Math.Round(19 * scale),
                        (data.Size.Height / 2) + countPosition.Height - (int)System.Math.Round(15 * scale)),
                };

                ItemCount.MouseDown += ProgressBehaviour.Mouse_ClickDown; // must add these lines because MouseDown/Up on PictureBox won't fire when hovering above Label
                ItemCount.MouseDown += DragBehaviour.Mouse_ClickDown;
                ItemCount.MouseUp += DragBehaviour.Mouse_ClickUp;
                ItemCount.MouseMove += DragBehaviour.Mouse_Move_WithAutocheck;
                // ItemCount.MouseWheel += ...; // must NOT add this line because both MouseWheels would fire when hovering above both PictureBox and Label

                Controls.Add(ItemCount);
            }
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
                if (Steps != null)
                {
                    StepIndex += Step * (Settings.InvertScrollWheel ? scrolls : -scrolls);
                    if (StepIndex < 0) StepIndex = 0;
                    if (StepIndex > Steps.Length - 1) StepIndex = Steps.Length - 1;
                    Count = Steps[StepIndex];
                }
                else
                {
                    Count += Step * (Settings.InvertScrollWheel ? scrolls : -scrolls);
                    if (Count < CountMin) Count = CountMin;
                    else if (Count > CountMax) Count = CountMax;
                }
                UpdateCount();
                UpdateImage();
            }
        }

        private void UpdateCount()
        {
            if (Steps != null)
            {
                StepIndex = Array.FindIndex(Steps, item => item == Count);
            }

            if (ItemCount == null) return;

            if (HideMin && Count == CountMin) ItemCount.Text = "";
            else ItemCount.Text = Count.ToString();
            if (Count == CountMax) ItemCount.ForeColor = CountMaxLabelColor;
            else ItemCount.ForeColor = LabelColor;
        }

        private void UpdateImage()
        {
            if (ImageNames.Length == 0) return;
            Image = ImageCache.Get(ImageNames[ImageIndex]);
        }

        public int GetState()
        {
            return Count;
        }

        public void SetState(int state)
        {
            Count = state;
            UpdateCount();
            UpdateImage();
        }

        public void IncrementState()
        {
            if (Steps != null)
            {
                if (StepIndex < Steps.Length - 1) StepIndex++;
                Count = Steps[StepIndex];
            }
            else
            {
                Count += Step;
                if (Count > CountMax) Count = CountMax;
            }
            UpdateCount();
            UpdateImage();
        }

        public void DecrementState()
        {
            if (Steps != null)
            {
                if (StepIndex > 0) StepIndex--;
                Count = Steps[StepIndex];
            }
            else
            {
                Count -= Step;
                if (Count < CountMin) Count = CountMin;
            }
            UpdateCount();
            UpdateImage();
        }

        public void ResetState()
        {
            Count = CountDefault;
            StepIndex = 0;
            UpdateCount();
            UpdateImage();
        }

        public void StartDragDrop()
        {
            if (ImageNames.Length == 0) return;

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
