using System;
using System.Runtime.InteropServices;

namespace GSTHD
{
    static class NativeMenuTheme
    {
        [DllImport("uxtheme.dll", EntryPoint = "#135")]
        private static extern int SetPreferredAppMode(int mode);

        [DllImport("uxtheme.dll", EntryPoint = "#136")]
        private static extern void FlushMenuThemes();

        private const int ForceDark = 2;
        private const int ForceLight = 3;

        public static void Apply(bool dark)
        {
            try
            {
                SetPreferredAppMode(dark ? ForceDark : ForceLight);
                FlushMenuThemes();
            }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
        }
    }
}
