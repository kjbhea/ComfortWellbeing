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
        Viewer.Document = document;
        Loaded += (_, _) => Viewer.FitToWidth();
    }

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new System.Windows.Controls.PrintDialog();
        // 가로 문서(수입집계표 등)는 용지 방향도 가로로
        var size = _document.DocumentPaginator.PageSize;
        if (size.Width > size.Height) dialog.PrintTicket.PageOrientation = System.Printing.PageOrientation.Landscape;
        if (dialog.ShowDialog() != true) return;
        dialog.PrintDocument(_document.DocumentPaginator, _jobName);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
