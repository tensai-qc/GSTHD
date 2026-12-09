using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace GSTHD
{
    class Chronometer : Stopwatch, IKeepsState
    {
        public Label ChronoLabel;
        bool ChronoRunning = false;
        TimeSpan offset;   // time before a reload (Stopwatch cannot be set)
        readonly Timer ChronoTimer;

        public Chronometer(GenericTextBox data)
        {
            this.ChronoTimer = new Timer
            {
                Interval = 10
            };
            this.ChronoTimer.Tick += new EventHandler(this.Timer_Tick);
            this.ChronoTimer.Start();

            ChronoLabel = new TransparentLabel
            {
                BackColor = Color.Transparent,
                AutoSize = true,
                Font = Dpi.CreateFont(data.FontName, data.FontSize, data.FontStyle),
                ForeColor = data.FontColor,
                Location = new Point(data.X, data.Y),
                Name = "label_Chrono",
                Size = new Size(data.Width, data.Height),
                TabStop = false,
                Text = "00:00:00.00",
                TextAlign = ContentAlignment.MiddleRight
            };
            this.ChronoLabel.MouseClick += Label_Chrono_MouseClick;

            ChronoLabel.Disposed += (s, e) =>
            {
                ChronoTimer.Stop();
                ChronoTimer.Dispose();
            };
        }

        private void Label_Chrono_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (ChronoRunning)
                {
                    this.Stop();
                }
                else
                {
                    this.Start();
                }
                ChronoRunning = !ChronoRunning;
            }
            if (e.Button == MouseButtons.Right)
            {
                ChronoRunning = false;
                this.Reset();
                offset = TimeSpan.Zero;
            }
        }

        public object SaveState() => (Elapsed + offset, ChronoRunning);

        public void RestoreState(object state)
        {
            if (!(state is ValueTuple<TimeSpan, bool> saved)) return;
            Reset();
            offset = saved.Item1;
            ChronoRunning = saved.Item2;
            if (ChronoRunning) Start();
            Timer_Tick(this, EventArgs.Empty);
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            TimeSpan time = this.Elapsed + offset;
            ChronoLabel.Text = time.ToString(@"hh\:mm\:ss\.ff");
        }
    }
}