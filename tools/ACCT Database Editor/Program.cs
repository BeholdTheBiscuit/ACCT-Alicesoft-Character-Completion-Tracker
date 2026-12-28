using System;
using System.Drawing;
using System.Windows.Forms;

namespace AcctDatabaseEditor
{
    internal static class Program
    {
        private static bool showingUnexpectedError;

        [STAThread]
        private static void Main(string[] args)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (sender, e) => ShowUnexpectedError(e.Exception);
            try { Application.Run(new MainForm(args.Length > 0 ? args[0] : null)); }
            catch (Exception ex) { ShowUnexpectedError(ex); }
        }

        private static void ShowUnexpectedError(Exception exception)
        {
            if (showingUnexpectedError) return;
            showingUnexpectedError = true;
            try
            {
                EditorDialogs.Notice(Form.ActiveForm, "The editor could not complete the operation.\r\n\r\n" + exception.Message,
                    "ACCT Database Editor", SystemIcons.Warning);
            }
            finally { showingUnexpectedError = false; }
        }
    }
}
