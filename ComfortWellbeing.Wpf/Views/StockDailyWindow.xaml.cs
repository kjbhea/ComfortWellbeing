using System.ComponentModel;
using System.Windows;
using ComfortWellbeing.Desktop.ViewModels;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Views;

/// <summary>재고관리 (pam.wb_stockdaily): 일일재고 재고수량 수정</summary>
public partial class StockDailyWindow : FluentWindow
{
    private readonly StockDailyViewModel _vm = new();
    private bool _closeConfirmed;

    public StockDailyWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    /// <summary>재고가 저장되어 메인화면 재고를 다시 불러와야 하는지</summary>
    public bool StockChanged => _vm.Changed;

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await _vm.InitializeAsync();
    }

    /// <summary>저장하지 않은 재고수량 수정이 있으면 닫기 전에 확인</summary>
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_closeConfirmed) return;
        ItemGrid.CommitEdit();
        if (!_vm.IsDirty) return;

        e.Cancel = true;
        if (await _vm.ConfirmDiscardAsync())
        {
            _closeConfirmed = true;
            // 확인 창이 닫히는 도중에 바로 Close() 하면 예외가 난다 → 확인 창이 다 닫힌 뒤에 닫는다
            _ = Dispatcher.BeginInvoke(Close);
        }
    }
}
