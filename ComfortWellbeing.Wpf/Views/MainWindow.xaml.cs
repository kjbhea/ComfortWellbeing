using System.Windows;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Views;

public partial class MainWindow : FluentWindow
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private async void OpenHerbCode_Click(object sender, RoutedEventArgs e)
    {
        var window = new HerbCodeWindow { Owner = this };
        window.ShowDialog();
        if (window.Changed) await MainView.RefreshStockAsync(); // 약속처방 정렬·이미지 반영
    }

    private async void OpenInWarh_Click(object sender, RoutedEventArgs e)
    {
        var window = new InWarhWindow { Owner = this };
        window.ShowDialog();

        // 입고가 바뀌었으면 약속처방 재고를 다시 불러온다
        if (window.StockChanged) await MainView.RefreshStockAsync();
    }

    private void OpenIncome_Click(object sender, RoutedEventArgs e)
        => new IncomeWindow { Owner = this }.ShowDialog();

    private async void OpenStock_Click(object sender, RoutedEventArgs e)
    {
        var window = new StockDailyWindow { Owner = this };
        window.ShowDialog();

        // 재고수량이 수정되었으면 약속처방 재고를 다시 불러온다
        if (window.StockChanged) await MainView.RefreshStockAsync();
    }

    private async void OpenMinusRate_Click(object sender, RoutedEventArgs e)
    {
        var window = new MinusRateWindow { Owner = this };
        window.ShowDialog();

        // 감액율이 바뀌었으면 수납정보 감액율 목록을 다시 불러온다
        if (window.Changed) await MainView.RefreshMinusRatesAsync();
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        var window = new SettingsWindow { Owner = this };
        window.ShowDialog();
    }
}
