using System.Diagnostics;
using System.IO;
using System.Windows;
using ComfortWellbeing.Desktop.Services;
using ComfortWellbeing.Desktop.ViewModels;
using Microsoft.Win32;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Views;

/// <summary>수입집계표 (수납일자 기준 판매수량/판매금액)</summary>
public partial class IncomeWindow : FluentWindow
{
    private readonly IncomeViewModel _vm = new();

    public IncomeWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        _vm.PickPatient = (keyword, results) =>
        {
            var window = new PatientSearchWindow(keyword, results) { Owner = this };
            return window.ShowDialog() == true ? window.Selected : null;
        };
        Loaded += async (_, _) => await _vm.InitializeAsync();
    }

    private async void Excel_Click(object sender, RoutedEventArgs e)
    {
        var report = _vm.BuildReport();
        if (report is null)
        {
            await Dialog.InfoAsync("먼저 조회하세요.");
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "엑셀로 저장",
            Filter = "Excel 통합 문서 (*.xlsx)|*.xlsx",
            FileName = _vm.ReportFileName(),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            XlsxWriter.Save(report, dialog.FileName, _vm.SheetName);
        }
        catch (IOException ex)
        {
            await Dialog.ErrorAsync($"엑셀 파일을 저장하지 못했습니다. 파일이 열려 있으면 닫고 다시 시도하세요.\n\n{ex.Message}");
            return;
        }

        if (await Dialog.ConfirmAsync($"엑셀 저장 완료\n{dialog.FileName}\n\n파일을 여시겠습니까?"))
        {
            Process.Start(new ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
        }
    }

    private async void Print_Click(object sender, RoutedEventArgs e)
    {
        var report = _vm.BuildReport();
        if (report is null)
        {
            await Dialog.InfoAsync("먼저 조회하세요.");
            return;
        }

        var document = ReportDocument.Create(report, DateTime.Now);
        new PrintPreviewWindow(document, report.Title) { Owner = this }.ShowDialog();
    }

    private void CloseCodePopup_Click(object sender, RoutedEventArgs e) => _vm.IsCodePopupOpen = false;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
