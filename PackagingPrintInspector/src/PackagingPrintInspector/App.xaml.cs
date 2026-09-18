using System.Windows;
using System.Windows.Threading;
using PackagingPrintInspector.Services;

namespace PackagingPrintInspector;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        base.OnStartup(e);
        AppLogger.Info("Packaging Print Inspector v0.1.3 started.");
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
        AppLogger.Error("WPF dispatcher unhandled exception.", e.Exception);
        MessageBox.Show(
            $"程序捕获到未处理错误，已写入日志：\n{e.Exception.Message}\n\n日志目录：{Utils.AppPaths.LogsDirectory}",
            "运行错误",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppLogger.Info("Packaging Print Inspector exited.");
        base.OnExit(e);
    }
}
