using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AliHaFFMPEG
{
    static class Program
    {
        private static bool _handlingFatal;

        [STAThread]
        static void Main()
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) => ReportUnhandledException(e.Exception, fatal: false);
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                ReportUnhandledException(e.ExceptionObject as Exception, fatal: e.IsTerminating);
            TaskScheduler.UnobservedTaskException += (_, e) => e.SetObserved();
            Application.SetColorMode(SystemInformation.HighContrast ? SystemColorMode.Classic : SystemColorMode.Dark);
            Application.Run(new MainForm());
        }

        private static void ReportUnhandledException(Exception ex, bool fatal)
        {
            if (ex == null || _handlingFatal)
            {
                return;
            }
            _handlingFatal = true;
            try
            {
                var prefix = fatal ? "A fatal error occurred:\n\n" : "An unexpected error occurred:\n\n";
                MessageBox.Show(prefix + ex.Message, "AliHa FFMPEG",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch
            {
            }
            finally
            {
                _handlingFatal = false;
            }
        }
    }
}