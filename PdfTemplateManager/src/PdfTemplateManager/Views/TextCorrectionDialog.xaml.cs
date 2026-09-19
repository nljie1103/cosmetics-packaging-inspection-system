using System.Windows;

namespace PdfTemplateManager.Views;

public partial class TextCorrectionDialog : Window
{
    private readonly string _rawText;

    public TextCorrectionDialog(string rawText, string standardText)
    {
        InitializeComponent();
        _rawText = rawText ?? string.Empty;
        RawTextBlock.Text = _rawText;
        StandardTextBox.Text = string.IsNullOrWhiteSpace(standardText) ? _rawText : standardText;
        Loaded += (_, _) =>
        {
            StandardTextBox.Focus();
            StandardTextBox.SelectAll();
        };
    }

    public string StandardText => StandardTextBox.Text.Trim();

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        StandardTextBox.Text = _rawText;
        StandardTextBox.Focus();
        StandardTextBox.SelectAll();
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(StandardTextBox.Text))
        {
            MessageBox.Show(this, "标准文字不能为空。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
