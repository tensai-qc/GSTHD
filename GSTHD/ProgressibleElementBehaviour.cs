using System.Windows.Forms;

namespace GSTHD
{
    public interface IProgressibleElement
    {
        void IncrementState();
        void DecrementState();
        void ResetState();
    }

    public class ProgressibleElementBehaviour
    {
        private readonly IProgressibleElement Element;

        public ProgressibleElementBehaviour(IProgressibleElement element)
        {
            Element = element;
        }

        public void Mouse_ClickDown(object sender, MouseEventArgs e)
        {
            switch (e.Button)
            {
                case MouseButtons.Left:
                    Element.IncrementState();
                    break;
                case MouseButtons.Middle:
                    Element.ResetState();
                    break;
                case MouseButtons.Right:
                    Element.DecrementState();
                    break;
            }
        }
    }
}
