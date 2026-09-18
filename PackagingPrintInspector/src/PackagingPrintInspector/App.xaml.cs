using System.Threading;
using System.Windows;
using System.Windows.Threading;
using PackagingPrintInspector.Services;

namespace PackagingPrintInspector;

public partial class App : Application
{
    private int _globalErrorDialogShown;

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        base.OnStartup(e);
        AppLogger.Info("Packaging Print Inspector v0.2.0 started.");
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
        // Always mark handled before doing anything that pumps the Dispatcher.
        // This prevents a secondary UI/binding exception from recursively opening
        // an unlimited number of MessageBox windows.
        e.Handled = true;
        AppLogger.Error("WPF dispatcher unhandled exception.", e.Exception);

        // WPF can surface binding-source write attempts as InvalidOperationException.
        // Those are programming errors, not actionable operator errors. Log them but
        // never interrupt an inspection with a modal dialog.
        if (IsBindingException(e.Exception))
            return;

        // For any other unexpected dispatcher exception, show at most one modal
        // error dialog during the process lifetime. Further errors are still logged.
        if (Interlocked.Exchange(ref _globalErrorDialogShown, 1) != 0)
            return;

        try
        {
            MessageBox.Show(
                $"程序捕获到未处理错误，已写入日志：\n{e.Exception.Message}\n\n日志目录：{Utils.AppPaths.LogsDirectory}",
                "运行错误",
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
        AppLogger.Info("Packaging Print Inspector exited.");
        base.OnExit(e);
    }
}
