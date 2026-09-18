using System.Windows;

namespace PdfTemplateManager;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            try
            {
                Services.AppLogger.Error("Unhandled UI exception", args.Exception);
            }
            catch
            {
                // Best effort logging only.
            }

            MessageBox.Show(
                $"程序发生未处理错误：\n\n{args.Exception.Message}\n\n详细信息已写入 logs 目录。",
                "Pdf Template Manager",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            args.Handled = true;
        };
    }
}
