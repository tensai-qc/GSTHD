using System;
using System.Windows.Forms;

namespace GSTHD
{
    public static class ControlExtensions
    {
        public static void ClearAndDispose(this Control ctrl)
        {
            while (ctrl.Controls.Count != 0)
            {
                ClearAndDispose(ctrl.Controls[0]);
            }
            ctrl.Controls.Clear();
            ctrl.Dispose();
        }
    }
}
