using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace GSTHD.Tests
{
    /// <summary>
    /// The tested folder, copied once to a temporary folder (the original is never changed) that becomes the
    /// current directory, as the exe's folder does when the application runs.
    /// </summary>
    static class TestFolder
    {
        private static string copy;
        // Held open while this run uses its copy: another run (command line, VS Code) must not delete it
        private static FileStream copyLock;
        private const string LockName = ".running";

        public static string Source
        {
            get
            {
                string dir = TestContext.Parameters.Get("GsthdDir", "");
                if (string.IsNullOrWhiteSpace(dir))
                    dir = Environment.GetEnvironmentVariable("GSTHD_DIR");
                if (string.IsNullOrWhiteSpace(dir))
                    dir = Path.GetFullPath(Path.Combine(TestContext.CurrentContext.TestDirectory, @"..\..\..\..\GSTHD\bin\Debug"));
                return dir;
            }
        }

        // No longer in releases: taken from the GSTHD-Layouts working copy when there is one
        private static readonly string[] LayoutFiles = { "Layouts", "Templates", "Hints", "sometimes_hints.json" };

        /// <summary>The layouts, templates and hints tested: GSTHD-Layouts as on disk, otherwise the tested folder's.</summary>
        public static string LayoutsSource
        {
            get
            {
                string dir = TestContext.Parameters.Get("LayoutsRepo", "");
                if (string.IsNullOrWhiteSpace(dir))
                    dir = Path.GetFullPath(Path.Combine(TestContext.CurrentContext.TestDirectory, @"..\..\..\..\..\GSTHD-Layouts"));
                return File.Exists(Path.Combine(dir, "index.json")) ? dir : Source;
            }
        }

        public static string Root
        {
            get
            {
                if (copy == null)
                {
                    string source = Source;
                    if (!File.Exists(Path.Combine(source, "settings.json")))
                        Assert.Fail($"No GSTHD installation in \"{source}\" (no settings.json): set GsthdDir in GSTHD.Tests\\gsthd.runsettings.");

                    copy = Path.Combine(Path.GetTempPath(), "GSTHD.Tests", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
                    string layouts = LayoutsSource;
                    bool fromRepo = layouts != source;
                    CopyDirectory(source, copy, fromRepo ? LayoutFiles : null);
                    foreach (string name in fromRepo ? LayoutFiles : new string[0])
                    {
                        string from = Path.Combine(layouts, name);
                        if (Directory.Exists(from)) CopyDirectory(from, Path.Combine(copy, name));
                        else if (File.Exists(from)) File.Copy(from, Path.Combine(copy, name));
                    }
                    copyLock = new FileStream(Path.Combine(copy, LockName), FileMode.Create, FileAccess.ReadWrite, FileShare.None);
                }
                Directory.SetCurrentDirectory(copy);
                return copy;
            }
        }

        /// <summary>Deletes the copies: this run's and those an interrupted run left, not those of a run in progress.</summary>
        public static void Cleanup()
        {
            string parent = Path.Combine(Path.GetTempPath(), "GSTHD.Tests");
            Directory.SetCurrentDirectory(Path.GetTempPath());
            copyLock?.Dispose();
            copyLock = null;
            copy = null;
            if (!Directory.Exists(parent)) return;
            foreach (string dir in Directory.GetDirectories(parent))
            {
                try
                {
                    string lockPath = Path.Combine(dir, LockName);
                    if (File.Exists(lockPath))
                        new FileStream(lockPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();   // throws if in use
                    Directory.Delete(dir, true);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>Relative to Layouts, with "/". Sub-folders included, except "archive".</summary>
        public static IEnumerable<string> Layouts()
        {
            string dir = Path.Combine(LayoutsSource, "Layouts");
            if (!Directory.Exists(dir)) return new string[0];
            return Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories)
                .Select(f => f.Substring(dir.Length + 1).Replace('\\', '/'))
                .Where(f => !f.Split('/').Reverse().Skip(1).Any(folder => folder.Equals("archive", StringComparison.OrdinalIgnoreCase)))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase);
        }

        private static void CopyDirectory(string from, string to, string[] skip = null)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from))
            {
                if (skip != null && skip.Contains(Path.GetFileName(file), StringComparer.OrdinalIgnoreCase)) continue;
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext == ".exe" || ext == ".dll" || ext == ".pdb" || ext == ".config" || ext == ".manifest") continue;
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
            }
            foreach (string dir in Directory.GetDirectories(from))
            {
                string name = Path.GetFileName(dir);
                if (name.Equals("app.publish", StringComparison.OrdinalIgnoreCase)) continue;
                if (skip != null && skip.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
                CopyDirectory(dir, Path.Combine(to, name));
            }
        }

    }

    static class JsonText
    {
        /// <summary>As the application reads them: trailing commas and // comments tolerated.</summary>
        public static JObject Parse(string text)
        {
            return JObject.Parse(text, new JsonLoadSettings { CommentHandling = CommentHandling.Ignore });
        }
    }

    /// <summary>The main window, never activated (it does not take the focus) and placed off-screen.</summary>
    class TestMainForm : MainForm
    {
        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080;   // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW (no taskbar button)
                return cp;
            }
        }

        /// <summary>
        /// No limit to the screens' size: at a display scale higher than this computer's, the layout would not fit
        /// (it does on a screen using that scale).
        /// </summary>
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x24)   // WM_GETMINMAXINFO: ptMaxTrackSize
            {
                Marshal.WriteInt32(m.LParam, 32, 30000);
                Marshal.WriteInt32(m.LParam, 36, 30000);
            }
        }

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        // Form.SetBoundsCore limits the size to the screens too (SystemInformation.MaxWindowTrackSize)
        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
        {
            base.SetBoundsCore(x, y, width, height, specified);
            if (IsHandleCreated && (Width < width || Height < height))
                SetWindowPos(Handle, IntPtr.Zero, 0, 0, width, height, 0x0002 | 0x0004 | 0x0010);   // SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE
        }
    }

    /// <summary>Main window off-screen, message boxes captured.</summary>
    sealed class AppSession : IDisposable
    {
        public static readonly Point OffScreen = new Point(-12000, -12000);

        public TestMainForm Form { get; }
        public List<string> Messages { get; } = new List<string>();
        public Layout Layout => Form.CurrentLayout;

        /// <summary>Yes/No questions asked, answered with Answer.</summary>
        public List<string> Questions { get; } = new List<string>();
        public bool Answer { get; set; }

        private readonly Dialogs.ShowHandler previousHandler;
        private readonly Dialogs.AskHandler previousAskHandler;

        /// <param name="layoutScale">settings.json's Scale, in %.</param>
        /// <param name="beforeStart">After ActiveLayout and Scale are written: to change files the application reads at startup.</param>
        public AppSession(string activeLayout, double dpiScale, Action beforeStart = null, int layoutScale = 100)
        {
            string root = TestFolder.Root;
            WriteSettings(Path.Combine(root, "settings.json"), activeLayout, layoutScale);
            beforeStart?.Invoke();

            Dpi.Scale = dpiScale;
            previousHandler = Dialogs.Handler;
            Dialogs.Handler = (owner, text, caption, icon) => Messages.Add(caption + ": " + text);
            previousAskHandler = Dialogs.YesNoHandler;
            Dialogs.YesNoHandler = (owner, text, caption) =>
            {
                Questions.Add(caption + ": " + text);
                return Answer;
            };

            Form = new TestMainForm { StartPosition = FormStartPosition.Manual, Location = OffScreen };
            Form.Show();
            Pump();
            Form.Location = OffScreen;   // in case a saved window position was applied
            Pump();
        }

        private static void WriteSettings(string settingsPath, string layout, int layoutScale)
        {
            var settings = JObject.Parse(File.ReadAllText(settingsPath));
            settings["ActiveLayout"] = layout;
            settings["Scale"] = layoutScale;
            File.WriteAllText(settingsPath, settings.ToString());
        }

        /// <summary>Processes the pending window messages (BeginInvoke calls, posted keys...).</summary>
        public static void Pump()
        {
            for (int i = 0; i < 3; i++) Application.DoEvents();
        }

        public void Dispose()
        {
            try
            {
                Form.Close();
                Form.Dispose();
                Pump();
            }
            finally
            {
                Dialogs.Handler = previousHandler;
                Dialogs.YesNoHandler = previousAskHandler;
            }
        }
    }

    /// <summary>Mouse and keyboard as Windows delivers them, sent as messages to the windows (no real input).</summary>
    static class Input
    {
        private const int WM_NCHITTEST = 0x84, HTTRANSPARENT = -1;
        private const int WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202;
        private const int WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205;
        private const int WM_MBUTTONDOWN = 0x207, WM_MBUTTONUP = 0x208;
        private const int WM_MOUSEWHEEL = 0x20A;
        private const int WM_KEYDOWN = 0x100, WM_KEYUP = 0x101;
        private const int MK_LBUTTON = 0x1, MK_RBUTTON = 0x2, MK_MBUTTON = 0x10;
        private const uint GW_HWNDNEXT = 2, GW_CHILD = 5;

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint mapType);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private static IntPtr PackPoint(Point p) => (IntPtr)((p.Y << 16) | (p.X & 0xFFFF));

        /// <summary>
        /// The window a click at this screen point reaches, as Windows finds it: the topmost visible child
        /// containing the point, skipping those that answer WM_NCHITTEST with HTTRANSPARENT, then its own children.
        /// </summary>
        public static Control HitTest(Control root, Point screenPoint)
        {
            IntPtr hit = HitChild(root.Handle, screenPoint);
            return Control.FromHandle(hit != IntPtr.Zero ? hit : root.Handle);
        }

        // As Windows: the children first (z-order), the window itself only if none is hit; HTTRANSPARENT: not hit
        private static IntPtr HitChild(IntPtr window, Point screenPoint)
        {
            for (IntPtr child = GetWindow(window, GW_CHILD); child != IntPtr.Zero; child = GetWindow(child, GW_HWNDNEXT))
            {
                if (!IsWindowVisible(child)) continue;
                GetWindowRect(child, out RECT r);
                if (screenPoint.X < r.Left || screenPoint.X >= r.Right || screenPoint.Y < r.Top || screenPoint.Y >= r.Bottom) continue;
                IntPtr inner = HitChild(child, screenPoint);
                if (inner != IntPtr.Zero) return inner;
                if ((int)SendMessage(child, WM_NCHITTEST, IntPtr.Zero, PackPoint(screenPoint)) != HTTRANSPARENT)
                    return child;
            }
            return IntPtr.Zero;
        }

        public static void Click(Control target, Point screenPoint, MouseButtons button)
        {
            Point p = target.PointToClient(screenPoint);
            int down, up, flag;
            switch (button)
            {
                case MouseButtons.Left: down = WM_LBUTTONDOWN; up = WM_LBUTTONUP; flag = MK_LBUTTON; break;
                case MouseButtons.Right: down = WM_RBUTTONDOWN; up = WM_RBUTTONUP; flag = MK_RBUTTON; break;
                case MouseButtons.Middle: down = WM_MBUTTONDOWN; up = WM_MBUTTONUP; flag = MK_MBUTTON; break;
                default: throw new ArgumentException(nameof(button));
            }
            // WinForms ignores a button down (no MouseDown) when the real mouse buttons change while it is handled
            // (someone clicking elsewhere during the tests): sent again.
            bool fired = false;
            MouseEventHandler onDown = (s, e) => fired = true;
            target.MouseDown += onDown;
            try
            {
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    MouseButtons realBefore = Control.MouseButtons;
                    SendMessage(target.Handle, down, (IntPtr)flag, PackPoint(p));
                    if (fired || Control.MouseButtons == realBefore) break;
                }
            }
            finally
            {
                target.MouseDown -= onDown;
            }
            SendMessage(target.Handle, up, IntPtr.Zero, PackPoint(p));
            AppSession.Pump();
        }

        /// <summary>One notch of the wheel; delta -120 is towards the user ("down").</summary>
        public static void Wheel(Control target, Point screenPoint, int delta)
        {
            SendMessage(target.Handle, WM_MOUSEWHEEL, (IntPtr)(delta << 16), PackPoint(screenPoint));
            AppSession.Pump();
        }

        /// <summary>
        /// A key press posted to the window's queue, so that it goes through the message loop as a real one
        /// (ProcessCmdKey, PreviewKeyDown, KeyDown, KeyUp).
        /// </summary>
        public static void Key(Control target, Keys key)
        {
            uint scan = MapVirtualKey((uint)key, 0);
            PostMessage(target.Handle, WM_KEYDOWN, (IntPtr)(int)key, (IntPtr)(long)(1u | (scan << 16)));
            AppSession.Pump();
            PostMessage(target.Handle, WM_KEYUP, (IntPtr)(int)key, (IntPtr)(long)(1u | (scan << 16) | (3u << 30)));
            AppSession.Pump();
        }
    }
}
