using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using ScreenTask.Localization;
using ScreenTask.UI;

namespace ScreenTask
{
    static class Program
    {
        private static frmMain? _mainForm;
        private static int _isHandlingCrash;

        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Any(a => a.Equals("--verify-i18n", StringComparison.OrdinalIgnoreCase)))
            {
                var errors = LocalizationService.VerifyBundledLocales();
                if (errors.Count > 0)
                {
                    foreach (var err in errors)
                    {
                        Console.Error.WriteLine(err);
                    }
                    return 1;
                }

                Console.WriteLine($"i18n-ok:{string.Join(",", LocalizationService.SupportedLanguages.Select(l => l.Code))}");
                return 0;
            }

            LocalizationService.ApplyCulture(AppSettings.LoadStartupLanguage());

            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

            Application.ThreadException += OnUiThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledDomainException;

            _mainForm = new frmMain();
            Application.Run(_mainForm);
            return 0;
        }

        private static void OnUiThreadException(object sender, ThreadExceptionEventArgs e)
        {
            ShowCrashRecoveryDialog(e.Exception);
        }

        private static void OnUnhandledDomainException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
            {
                ShowCrashRecoveryDialog(ex);
            }
        }

        internal static void ShowCrashRecoveryDialog(Exception ex)
        {
            if (Interlocked.Exchange(ref _isHandlingCrash, 1) == 1)
            {
                return;
            }

            try
            {
                _mainForm?.Log($"Unhandled error: {ex.GetType().Name} - {ex.Message}");
                FeedbackDiagnosticsSnapshot? snapshot = null;
                try
                {
                    if (_mainForm is { IsDisposed: false })
                    {
                        snapshot = _mainForm.BuildFeedbackDiagnosticsSnapshot();
                    }
                }
                catch (Exception)
                {
                    // Ignore diagnostics snapshot failures while showing crash recovery dialog
                }

                using var dialog = FeedbackForm.CreateCrashReportDialog(ex, snapshot);
                if (_mainForm is { IsDisposed: false, Visible: true })
                {
                    dialog.ShowDialog(_mainForm);
                }
                else
                {
                    dialog.StartPosition = FormStartPosition.CenterScreen;
                    dialog.ShowDialog();
                }
            }
            catch (Exception)
            {
                try
                {
                    MessageBox.Show(
                        LocalizationService.Format(
                            StringKeys.DialogCrashFallbackMsg,
                            Constants.AppDisplayName,
                            ex.Message,
                            Constants.GitHubIssuesUrl,
                            Constants.SupportEmail),
                        LocalizationService.Format(StringKeys.DialogCrashFallbackTitle, Constants.AppDisplayName),
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                catch (Exception)
                {
                    // Last-resort fallback failed; allow process to unwind
                }
            }
            finally
            {
                Interlocked.Exchange(ref _isHandlingCrash, 0);
            }
        }
    }
}
