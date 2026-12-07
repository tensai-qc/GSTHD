using System;

namespace GSTHD
{
    public class GSTHDException : Exception
    {
        public string Title;

        public GSTHDException(string title, string message)
            : base(message)
        {
            Title = title;
        }

        public GSTHDException(string title, string message, Exception inner)
            : base(message, inner)
        {
            Title = title;
        }
    }
}
