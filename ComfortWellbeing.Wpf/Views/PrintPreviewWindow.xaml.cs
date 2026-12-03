using System.Windows;
using System.Windows.Documents;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Views;

/// <summary>인쇄 미리보기 (기존 DevExpress ReportPrintTool.ShowPreview 대체)</summary>
public partial class PrintPreviewWindow : FluentWindow
{
    private readonly FixedDocument _document;
    private readonly string _jobName;

    public PrintPreviewWindow(FixedDocument document, string title)
    {
        InitializeComponent();
        _document = document;
        _jobName = title;

        Title = title;
        TitleBarControl.Title = title;
        HeaderText.Text = title;
        Viewer.Document = document;
        Loaded += (_, _) => Viewer.FitToWidth();
    }

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new System.Windows.Controls.PrintDialog();
        if (dialog.ShowDialog() != true) return;
        dialog.PrintDocument(_document.DocumentPaginator, _jobName);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
