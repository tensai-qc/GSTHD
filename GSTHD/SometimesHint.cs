using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GSTHD
{
    class SometimesHint : TextBox, IFocusEntry
    {
        readonly SortedSet<string> ListSometimesHints;

        public SometimesHint(SortedSet<string> listSometimesHints, AutoFillTextBox textInput)
        {
            this.BackColor = textInput.BackColor;
            this.Font = Dpi.CreateFont(textInput.FontName, textInput.FontSize, textInput.FontStyle, textInput.HighDpiFontBoost);
            this.ForeColor = textInput.FontColor;
            this.Name = textInput.Name;
            this.ListSometimesHints = listSometimesHints;

            this.AutoCompleteCustomSource = new AutoCompleteStringCollection();
            this.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            this.AutoCompleteSource = AutoCompleteSource.CustomSource;
            this.AutoCompleteCustomSource.AddRange(listSometimesHints.ToArray());

            this.KeyDown += TextBox_KeyDown;
            this.KeyUp += TextBox_KeyUp;
        }

        public void FocusEntry()
        {
            Focus();
        }

        private bool HasActiveSuggestion =>
            Text.Length > 0 &&
            (SelectionLength > 0 ||
             ListSometimesHints.Any(h => h.StartsWith(Text, StringComparison.OrdinalIgnoreCase)));

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // Select all here: left to the native autocomplete, Ctrl+A clears a text that matches a hint exactly
            if (keyData == (Keys.Control | Keys.A))
            {
                SelectAll();
                return true;
            }

            if (keyData == Keys.Tab && HasActiveSuggestion)
            {
                ValidateEntry();
                TabNavigation.FocusNext(this);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ValidateEntry();
            }
        }

        private void ValidateEntry()
        {
            Control host = Parent is BorderedTextBox ? Parent.Parent : Parent;
            var array = host.Controls.Find(this.Name + "_GossipStone", false);

            foreach (string hint in ListSometimesHints.ToArray())
            {
                if (Text.Equals(hint, StringComparison.OrdinalIgnoreCase))
                {
                    Text = hint;
                    break;
                }
            }

            if (array.Length > 0)
            {
                ((GossipStone)array[0]).Mouse_ClickUp(this, new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0));
            }

            SelectionStart = Text.Length;
            SelectionLength = 0;
        }

        private void TextBox_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;

                TabNavigation.FocusNext(this);
            }
        }
    }
}