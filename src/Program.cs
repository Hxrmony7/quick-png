using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace QuickPNG
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        public static uint ShowWindowMessage { get; private set; }

        [STAThread]
        private static void Main(string[] args)
        {
            ShowWindowMessage = RegisterWindowMessage("QuickPNG_SingleInstance_Show");

            bool createdNew;
            using (var mutex = new Mutex(true, "Local\\QuickPNG_AppBuilder_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    PostMessage(HWND_BROADCAST, ShowWindowMessage, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                try
                {
                    if (!SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
                        SetProcessDPIAware();
                }
                catch
                {
                    try { SetProcessDPIAware(); } catch { }
                }

                bool startInTray = false;
                if (args != null)
                {
                    foreach (string arg in args)
                    {
                        if (string.Equals(arg, "--tray", StringComparison.OrdinalIgnoreCase))
                        {
                            startInTray = true;
                            break;
                        }
                    }
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(startInTray));
            }
        }
    }
}
