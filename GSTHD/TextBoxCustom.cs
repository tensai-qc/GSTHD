using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;

namespace GSTHD
{
    class TextBoxCustom : Control
    {
        public TextBox TextBoxField;
        public ListBox SuggestionContainer;
        readonly Dictionary<string, string> ListSuggestion;
        bool SuggestionContainerIsFocus = false;
        bool SuggestionContainerIsDisabled = false;
        Action<object, KeyEventArgs> KeyDownAction = null;
        Action<object, KeyEventArgs> KeyUpAction = null;

        bool TabValidated = false;

        public TextBoxCustom(Dictionary<string, string> listSuggestion, Point location, Color color, Font font, string name, Size size, string text)
        {
            ListSuggestion = listSuggestion;

            TextBoxField = new CenteredTextBox
            {
                Location = location,
                BorderStyle = BorderStyle.None,
                BackColor = color,
                CausesValidation = false,
                Font = font,
                ForeColor = Color.White,
                Name = name,
                AutoSize = false,
                Size = size,
                Text = text
            };
            TextBoxField.KeyUp += TextBoxCustom_KeyUp;
            TextBoxField.PreviewKeyDown += TextBoxField_PreviewKeyDown;
            TextBoxField.KeyDown += TextBoxField_KeyDown;
            TextBoxField.LostFocus += TextBoxField_LostFocus;
            TextBoxField.SelectionStart = TextBoxField.TextLength;

            SuggestionContainer = new ListBox
            {
                Visible = false,
                Location = new Point(TextBoxField.Location.X, TextBoxField.Location.Y + TextBoxField.Height + Dpi.Px(5)),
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

        public void SetKeyDownAction(Action<object, KeyEventArgs> action)
        {
            KeyDownAction = action;
        }

        public void SetKeyUpAction(Action<object, KeyEventArgs> action)
        {
            KeyUpAction = action;
        }

        private bool HasSuggestion =>
            TextBoxField.Text.Length > 0 && SuggestionContainer.Items.Count > 0;

        private void CompleteWithFirstSuggestion()
        {
            if (!SuggestionContainer.Items.Contains(TextBoxField.Text) && SuggestionContainer.Items.Count > 0)
                TextBoxField.Text = SuggestionContainer.Items[0].ToString();
        }

        private void SuggestionContainer_LostFocus(object sender, EventArgs e)
        {
            SuggestionContainer.Hide();
        }

        private void TextBoxField_LostFocus(object sender, EventArgs e)
        {
            TabValidated = false;
            if (!SuggestionContainerIsFocus) SuggestionContainer.Hide();
        }

        private void TextBoxField_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Tab && !e.Shift && !e.Control && !e.Alt && HasSuggestion)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                TabValidated = true;
                KeyDownAction?.Invoke(TextBoxField, new KeyEventArgs(Keys.Enter));
                return;
            }

            if (e.Control && e.KeyCode == Keys.R)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private void TextBoxField_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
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

            TextBoxField.Text = selectedText;
            TextBoxField.SelectionStart = TextBoxField.Text.Length;
            TextBoxField.SelectionLength = 0;
            TextBoxField.Focus();

            var enterArgs = new KeyEventArgs(Keys.Enter);
            KeyDownAction?.Invoke(TextBoxField, enterArgs);
            KeyUpAction?.Invoke(TextBoxField, enterArgs);
        }

        private void SuggestionContainer_KeyUp(object sender, KeyEventArgs e)
        {
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Tab) && SuggestionContainer.SelectedItem != null)
            {
                e.Handled = true;
                AcceptSuggestionFromList();
            }
        }

        private void TextBoxCustom_KeyUp(object sender, KeyEventArgs e)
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
                    KeyUpAction?.Invoke(TextBoxField, new KeyEventArgs(Keys.Enter));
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
                if (TextBoxField.Text.Length > 0 && SuggestionContainer.Items.Count > 0 && !this.SuggestionContainerIsDisabled)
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
                location.X + TextBoxField.Location.X,
                location.Y + TextBoxField.Location.Y + TextBoxField.Height
            );
        }

        public void SetSuggestionsContainerDisabled(bool disabled)
        {
            this.SuggestionContainerIsDisabled = disabled;
        }

        public void NewLocation(Point newLocation, Point panelLocation)
        {
            TextBoxField.Location = newLocation;
            SetSuggestionsContainerLocation(panelLocation);
        }
    }
}
