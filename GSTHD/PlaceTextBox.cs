using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GSTHD
{
    /// <summary>The WotH/Barren panels' entry: suggestions from the places' names and tags, in a list below it.</summary>
    class PlaceTextBox : LayoutTextBox
    {
        public readonly ListBox SuggestionContainer;
        readonly Dictionary<string, string> ListSuggestion;
        bool SuggestionContainerIsFocus = false;
        bool SuggestionContainerIsDisabled = false;
        readonly KeyEventHandler KeyDownAction;

        bool TabValidated = false;

        // keyDown: the panel's handler, also run when a suggestion is accepted (as Enter)
        public PlaceTextBox(Dictionary<string, string> listSuggestion, Color color, Font font, string name, Size size, string text, KeyEventHandler keyDown)
        {
            ListSuggestion = listSuggestion;
            KeyDownAction = keyDown;

            BorderStyle = BorderStyle.None;
            BackColor = color;
            CausesValidation = false;
            Font = font;
            ForeColor = Color.White;
            Name = name;
            Size = size;
            Text = text;
            KeyUp += TextBox_KeyUp;
            PreviewKeyDown += TextBox_PreviewKeyDown;
            KeyDown += TextBox_KeyDown;
            LostFocus += TextBox_LostFocus;
            KeyDown += keyDown;
            SelectionStart = TextLength;

            SuggestionContainer = new ListBox
            {
                Visible = false,
                Location = new Point(Location.X, Location.Y + Height + Dpi.Px(5)),
                IntegralHeight = false,
                Width = Dpi.Px(155),
                Sorted = true,
                TabStop = false
            };
            SuggestionContainer.Items.AddRange(listSuggestion.Keys.ToArray());
            SuggestionContainer.PreviewKeyDown += SuggestionContainer_PreviewKeyDown;
            SuggestionContainer.KeyDown += SuggestionContainer_KeyDown;
            SuggestionContainer.KeyUp += SuggestionContainer_KeyUp;
            SuggestionContainer.LostFocus += SuggestionContainer_LostFocus;
            SuggestionContainer.MouseEnter += SuggestionContainer_MouseEnter;
            SuggestionContainer.MouseLeave += SuggestionContainer_MouseLeave;
            SuggestionContainer.MouseDoubleClick += SuggestionContainer_MouseDoubleClick;
        }

        private bool HasSuggestion =>
            Text.Length > 0 && SuggestionContainer.Items.Count > 0;

        private void CompleteWithFirstSuggestion()
        {
            if (!SuggestionContainer.Items.Contains(Text) && SuggestionContainer.Items.Count > 0)
                Text = SuggestionContainer.Items[0].ToString();
        }

        private void SuggestionContainer_LostFocus(object sender, EventArgs e)
        {
            SuggestionContainer.Hide();
        }

        private void TextBox_LostFocus(object sender, EventArgs e)
        {
            TabValidated = false;
            if (!SuggestionContainerIsFocus) SuggestionContainer.Hide();
        }

        private void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Tab && !e.Shift && !e.Control && !e.Alt && HasSuggestion)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                TabValidated = true;
                KeyDownAction(this, new KeyEventArgs(Keys.Enter));
                return;
            }

            if (e.Control && e.KeyCode == Keys.R)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private void TextBox_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
        {
            if (e.KeyCode == Keys.Tab && !e.Shift && !e.Control && !e.Alt && HasSuggestion)
            {
                e.IsInputKey = true;
                CompleteWithFirstSuggestion();
            }

            if (e.KeyCode == Keys.Enter)
            {
                CompleteWithFirstSuggestion();
            }

            if (e.KeyCode == Keys.Down)
            {
                SuggestionContainerIsFocus = true;
            }
        }

        private void SuggestionContainer_MouseEnter(object sender, EventArgs e)
        {
            SuggestionContainerIsFocus = true;
        }

        private void SuggestionContainer_MouseLeave(object sender, EventArgs e)
        {
            SuggestionContainerIsFocus = false;
        }

        private void SuggestionContainer_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
                return;

            int index = SuggestionContainer.IndexFromPoint(e.Location);
            if (index == ListBox.NoMatches || SuggestionContainer.SelectedItem == null)
                return;

            AcceptSuggestionFromList();
        }

        private void SuggestionContainer_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
        {
            if (e.KeyCode == Keys.Tab)
                e.IsInputKey = true;
        }

        private void SuggestionContainer_KeyDown(object sender, KeyEventArgs e)
        {
            SuggestionContainerIsFocus = true;
        }

        private void AcceptSuggestionFromList()
        {
            if (SuggestionContainer.SelectedItem == null)
                return;

            string selectedText = SuggestionContainer.SelectedItem.ToString();

            SuggestionContainerIsFocus = false;
            SuggestionContainer.Hide();

            Text = selectedText;
            SelectionStart = Text.Length;
            SelectionLength = 0;
            Focus();

            KeyDownAction(this, new KeyEventArgs(Keys.Enter));
        }

        private void SuggestionContainer_KeyUp(object sender, KeyEventArgs e)
        {
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Tab) && SuggestionContainer.SelectedItem != null)
            {
                e.Handled = true;
                AcceptSuggestionFromList();
            }
        }

        private void TextBox_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down)
            {
                if (SuggestionContainer.Items.Count > 0)
                {
                    SuggestionContainer.Focus();
                    SuggestionContainer.SelectedIndex = 0;
                }
            }
            else if (e.KeyCode == Keys.Tab)
            {
                if (TabValidated)
                {
                    TabValidated = false;
                    SuggestionContainer.Hide();
                }
            }
            else
            {
                var textbox = (TextBox)sender;
                SuggestionContainer.Items.Clear();

                var listTagFiltered = ListSuggestion.Where(x => x.Value.Contains(textbox.Text.ToLower())).Select(y => y.Key);
                SuggestionContainer.Items.AddRange(listTagFiltered.ToArray());

                var listPlacesFiltered = ListSuggestion.Keys.Where(x => x.ToLower().Contains(textbox.Text.ToLower()));
                foreach (var element in listPlacesFiltered.ToArray())
                {
                    if (!SuggestionContainer.Items.Contains(element))
                        SuggestionContainer.Items.Add(element);
                }
                if (Text.Length > 0 && SuggestionContainer.Items.Count > 0 && !this.SuggestionContainerIsDisabled)
                {
                    SuggestionContainer.Show();
                }
                else
                {
                    SuggestionContainer.Hide();
                }
            }
        }

        public void SetSuggestionsContainerLocation(Point location)
        {
            SuggestionContainer.Location = new Point
            (
                location.X + Location.X,
                location.Y + Location.Y + Height
            );
        }

        public void SetSuggestionsContainerDisabled(bool disabled)
        {
            this.SuggestionContainerIsDisabled = disabled;
        }

        public void NewLocation(Point newLocation, Point panelLocation)
        {
            Location = newLocation;
            SetSuggestionsContainerLocation(panelLocation);
        }
    }
}
