using System.Threading;
using System.Windows;
using System.Windows.Threading;
using PdfTemplateManager.Services;

namespace PdfTemplateManager;

public partial class App : Application
{
    private int _globalErrorDialogShown;

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        base.OnStartup(e);
        AppLogger.Info("PDF Template Manager v0.5.0 started.");
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        AppLogger.Error("Unobserved task exception.", e.Exception);
        e.SetObserved();
    }

    private static void OnDomainUnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        AppLogger.Error($"AppDomain unhandled exception. IsTerminating={e.IsTerminating}", e.ExceptionObject as Exception);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Mark handled before showing UI. A modal MessageBox pumps the Dispatcher; doing this
        // afterwards can recursively trigger the same exception and create an infinite dialog loop.
        e.Handled = true;
        AppLogger.Error("WPF dispatcher unhandled exception.", e.Exception);

        // A binding that tries to write to a read-only source property is a programming error.
        // Log it, but never interrupt an OCR operation with a modal dialog.
        if (IsBindingException(e.Exception))
            return;

        // Show at most one unexpected-error dialog for the process lifetime.
        if (Interlocked.Exchange(ref _globalErrorDialogShown, 1) != 0)
            return;

        try
        {
            MessageBox.Show(
                $"程序捕获到未处理错误，已写入日志：\n{e.Exception.Message}\n\n日志目录：{Utils.AppPaths.LogsDirectory}",
                "Pdf Template Manager",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        catch (Exception dialogException)
        {
            AppLogger.Error("Failed to display global error dialog.", dialogException);
        }
    }

    private static bool IsBindingException(Exception exception)
    {
        var message = exception.Message ?? string.Empty;
        return exception is InvalidOperationException
               && (message.Contains("TwoWay", StringComparison.OrdinalIgnoreCase)
                   || message.Contains("OneWayToSource", StringComparison.OrdinalIgnoreCase)
                   || message.Contains("只读属性", StringComparison.OrdinalIgnoreCase)
                   || message.Contains("read-only", StringComparison.OrdinalIgnoreCase));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppLogger.Info("PDF Template Manager exited.");
        base.OnExit(e);
    }
}
