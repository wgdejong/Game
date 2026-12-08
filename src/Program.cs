using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TreinSnake
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            // Scherp tekenen op schermen met schaling (125%, 150%, ...).
            try { SetProcessDPIAware(); } catch { }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new GameForm());
        }
    }
}
