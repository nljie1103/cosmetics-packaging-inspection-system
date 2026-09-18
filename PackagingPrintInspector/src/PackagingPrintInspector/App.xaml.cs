using System.Windows;
using PackagingPrintInspector.Services;

namespace PackagingPrintInspector;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        AppLogger.Info("Packaging Print Inspector started.");
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppLogger.Info("Packaging Print Inspector exited.");
        base.OnExit(e);
    }
}
