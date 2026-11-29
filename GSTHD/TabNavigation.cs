using System.Linq;
using System.Windows.Forms;

namespace GSTHD
{
    interface IFocusEntry
    {
        void FocusEntry();
    }

    static class TabNavigation
    {
        public static void FocusNext(Control from)
        {
            Control layout = from;
            while (layout != null && !(layout is Layout))
                layout = layout.Parent;
            if (layout == null) return;

            Control current = from;
            while (current != null && current.Parent != layout)
                current = current.Parent;
            if (current == null) return;

            var entries = layout.Controls.Cast<Control>()
                .Where(c => c is IFocusEntry)
                .OrderBy(c => c.TabIndex)
                .ToList();

            int index = entries.IndexOf(current);
            if (index >= 0 && index < entries.Count - 1)
                ((IFocusEntry)entries[index + 1]).FocusEntry();
        }
    }
}