using System;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    internal static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (PortableUpdater.TryRunHelper(args)) return;
            Application.Run(new Form1());
        }
    }
}
