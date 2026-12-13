using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace GSTHD
{
    class GoMode : PictureBox, IKeepsState
    {
        Bitmap[] glowFrames;
        // Built once the layout is shown (Application.Idle), or when Go Mode is first set: long for a large image
        string glowPath;
        double glowScale;
        float glowIntensity;
        int frameIndex;
        Rectangle glowDirty;

        public Bitmap CurrentFrame => glowFrames?[frameIndex];
        Rectangle DirtyRectInParent =>
            new Rectangle(Left + glowDirty.X, Top + glowDirty.Y, glowDirty.Width, glowDirty.Height);

        readonly List<string> ListImageName;
        private new readonly string BackgroundImage;
        Point FirstLocation;
        readonly Timer tictac;
        int imageIndex = 0;

        public PictureBox GoModeImage = new PictureBox();
        Size GoModeImageSize;

        // A transparent control only shows its parent: the elements over the glow paint it behind themselves
        public static void PaintGlowBehind(Control c, PaintEventArgs e)
        {
            // Each layout's own: a layout loaded to be checked or previewed has one too
            var gm = (c.Parent as Layout)?.GoModeControl;
            var frame = gm?.CurrentFrame;
            if (frame == null || gm.Image == null || !gm.Visible || gm.Parent != c.Parent) return;

            var dest = new Rectangle(gm.Left - c.Left, gm.Top - c.Top, gm.Width, gm.Height);
            var area = Rectangle.Intersect(dest, c.ClientRectangle);
            if (area.IsEmpty) return;

            var src = new Rectangle(area.X - dest.X, area.Y - dest.Y, area.Width, area.Height);
            e.Graphics.DrawImage(frame, area, src, GraphicsUnit.Pixel);
        }

        // Checked when the layout loads; only the image's header is read
        private void PrepareFrames(string file, double scale, float intensity)
        {
            string path = ResourceFiles.Find(file);
            if (path == null)
            {
                LoadWarnings.MissingImage(file);
                return;
            }

            using (var stream = System.IO.File.OpenRead(path))
            using (var header = Image.FromStream(stream, false, false))
            {
                if (header.Width != header.Height)
                {
                    throw new InvalidLayoutFileException(
                        $"Go Mode background image \"{file}\" must be square (is {header.Width}x{header.Height})"
                    );
                }
            }

            glowPath = path;
            glowScale = scale;
            glowIntensity = intensity;
            Application.Idle += BuildFramesWhenIdle;
        }

        private void BuildFramesWhenIdle(object sender, EventArgs e)
        {
            Application.Idle -= BuildFramesWhenIdle;
            // Not for a preview (Download), which is never clicked
            if (FindForm() is MainForm) BuildFrames();
        }

        private void BuildFrames()
        {
            if (glowFrames != null || glowPath == null) return;
            double scale = glowScale;
            float intensity = glowIntensity;

            using (var src = Image.FromFile(glowPath))
            {
                int w = Math.Max(1, (int)Math.Round(src.Width * scale));
                int h = Math.Max(1, (int)Math.Round(src.Height * scale));
                var rect = new Rectangle(0, 0, w, h);

                glowFrames = new Bitmap[4];
                glowFrames[0] = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(glowFrames[0]))
                using (var attrs = new ImageAttributes())
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    attrs.SetColorMatrix(new ColorMatrix { Matrix33 = intensity });
                    g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, attrs);
                }

                for (int i = 1; i < 4; i++)
                {
                    glowFrames[i] = glowFrames[i - 1].Clone(rect, PixelFormat.Format32bppPArgb);
                    glowFrames[i].RotateFlip(RotateFlipType.Rotate90FlipNone);
                }
            }

            glowDirty = Rectangle.Empty;
            foreach (var f in glowFrames)
            {
                var b = OpaqueBounds(f, (byte)Math.Min(255, 40 * intensity));
                glowDirty = glowDirty.IsEmpty ? b : Rectangle.Union(glowDirty, b);
            }
        }

        static Rectangle OpaqueBounds(Bitmap bmp, byte minAlpha = 40)
        {
            var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height),
                                    ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            var buf = new byte[data.Stride * bmp.Height];
            Marshal.Copy(data.Scan0, buf, 0, buf.Length);
            bmp.UnlockBits(data);

            int minX = bmp.Width, minY = bmp.Height, maxX = -1, maxY = -1;
            for (int y = 0; y < bmp.Height; y++)
                for (int x = 0; x < bmp.Width; x++)
                    if (buf[y * data.Stride + x * 4 + 3] >= minAlpha)
                    {
                        if (x < minX) minX = x; if (x > maxX) maxX = x;
                        if (y < minY) minY = y; if (y > maxY) maxY = y;
                    }
            return maxX < 0 ? Rectangle.Empty : Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1);
        }

        public GoMode(ObjectPointGoMode data, double scale = 1.0)
        {
            tictac = new Timer
            {
                Interval = 95
            };
            tictac.Tick += Tictac_Tick;

            ListImageName = data.ImageCollection?.ToList() ?? new List<string>();

            GoModeImageSize = data.Size;
            this.Size = GoModeImageSize;

            this.FirstLocation = new Point(data.X, data.Y);

            if (ListImageName.Count > 0)
            {
                GoModeImage.Name = ListImageName[0];
                GoModeImage.Image = ImageCache.Get(ListImageName[0]);
                GoModeImage.SizeMode = PictureBoxSizeMode.StretchImage;
                GoModeImage.Size = this.GoModeImageSize;
            }
            GoModeImage.BackColor = Color.Transparent;
            GoModeImage.MouseDown += Click_MouseDown;

            if (!string.IsNullOrEmpty(data.BackgroundImage))
            {
                BackgroundImage = data.BackgroundImage;
                this.Name = data.BackgroundImage;
                PrepareFrames(data.BackgroundImage, scale, data.BackgroundImageIntensity > 0 ? data.BackgroundImageIntensity : 1f);
            }
            this.BackColor = Color.Transparent;
            this.Controls.Add(GoModeImage);
        }

        private void Tictac_Tick(object sender, EventArgs e)
        {
            if (glowFrames == null || Image == null || Parent == null) return;
            if (FindForm()?.WindowState == FormWindowState.Minimized) return;

            frameIndex = (frameIndex + 1) & 3;
            Parent.Invalidate(DirtyRectInParent, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var frame = CurrentFrame;
            if (Image == null || frame == null) return;
            e.Graphics.DrawImage(frame, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
        }

        private void Click_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                SetImageIndex(imageIndex + 1);
            else if (e.Button == MouseButtons.Right)
                SetImageIndex(imageIndex - 1);
        }

        public object SaveState() => imageIndex;

        public void RestoreState(object state)
        {
            if (state is int index) SetImageIndex(index);
        }

        private void SetImageIndex(int index)
        {
            if (ListImageName.Count == 0) return;
            var oldBounds = this.Bounds;

            imageIndex = Math.Max(0, Math.Min(index, ListImageName.Count - 1));
            tictac.Enabled = imageIndex > 0;
            if (imageIndex > 0) BuildFrames();

            GoModeImage.Image = ImageCache.Get(ListImageName[imageIndex]);
            GoModeImage.Name = ListImageName[imageIndex];
            GoModeImage.Size = GoModeImageSize;

            if (imageIndex <= 0 || glowFrames == null)
            {
                this.Name = "NoImage";
                this.Image = null;
                this.Size = GoModeImageSize;
            }
            else
            {
                this.Name = BackgroundImage;
                this.Image = glowFrames[0];
                this.Size = new Size(Math.Max(glowFrames[0].Width, GoModeImageSize.Width), Math.Max(glowFrames[0].Height, GoModeImageSize.Height));
            }

            SetLocation();

            Parent?.Invalidate(Rectangle.Union(oldBounds, this.Bounds), true);
        }

        public void SetLocation()
        {
            GoModeImage.Location = new Point(this.Width / 2 - GoModeImage.Width / 2, this.Height / 2 - GoModeImage.Height / 2);
            this.Location = new Point(this.FirstLocation.X - GoModeImage.Location.X, this.FirstLocation.Y - GoModeImage.Location.Y);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Application.Idle -= BuildFramesWhenIdle;
                glowPath = null;
                tictac?.Stop();
                tictac?.Dispose();
                if (glowFrames != null)
                    foreach (var f in glowFrames) f?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
