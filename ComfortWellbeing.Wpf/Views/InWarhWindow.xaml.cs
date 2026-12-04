using System.ComponentModel;
using System.Windows;
using ComfortWellbeing.Desktop.ViewModels;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Views;

/// <summary>입고관리 (pam.wb_inwarh)</summary>
public partial class InWarhWindow : FluentWindow
{
    private readonly InWarhViewModel _vm = new();
    private bool _closeConfirmed;

    public InWarhWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    /// <summary>입고가 저장·삭제되어 메인화면 재고를 다시 불러와야 하는지</summary>
    public bool StockChanged => _vm.StockChanged;

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await _vm.InitializeAsync();
    }

    /// <summary>저장하지 않은 입고수량이 있으면 닫기 전에 확인</summary>
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_closeConfirmed || !_vm.IsDirty) return;

        ItemGrid.CommitEdit();
        e.Cancel = true;
        if (await _vm.ConfirmDiscardAsync())
        {
            _closeConfirmed = true;
            // 확인 창이 닫히는 도중이라 바로 Close() 하면 예외가 난다 → 확인 창이 다 닫힌 뒤에 닫는다
            _ = Dispatcher.BeginInvoke(Close);
        }
    }
}
