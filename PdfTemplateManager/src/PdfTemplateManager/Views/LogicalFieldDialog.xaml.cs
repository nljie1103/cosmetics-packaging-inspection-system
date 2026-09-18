using System.Windows;

namespace PdfTemplateManager.Views;

public partial class LogicalFieldDialog : Window
{
    public LogicalFieldDialog(string defaultText)
    {
        InitializeComponent();
        FieldTextBox.Text = defaultText;
        Loaded += (_, _) =>
        {
            FieldTextBox.Focus();
            FieldTextBox.SelectAll();
        };
    }

    public string FieldText => FieldTextBox.Text.Trim();

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(FieldTextBox.Text))
        {
            MessageBox.Show(this, "字段名称不能为空。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
