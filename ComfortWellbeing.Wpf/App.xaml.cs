using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using ComfortWellbeing.Desktop.Services;

namespace ComfortWellbeing.Desktop;

public partial class App : Application
{
    static App()
    {
        // 날짜/숫자 표시를 한국어 형식으로 (DatePicker: yyyy-MM-dd)
        var ko = new CultureInfo("ko-KR");
        CultureInfo.DefaultThreadCurrentCulture = ko;
        CultureInfo.DefaultThreadCurrentUICulture = ko;
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(ko.IetfLanguageTag)));
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnUnhandledException;

        // 저장된 테마 적용 (환경설정에서 변경 가능)
        var (mode, accent) = ThemeService.Load();
        ThemeService.Apply(mode, accent);

        base.OnStartup(e);
    }

    private async void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        await Dialog.ErrorAsync(e.Exception.Message, "예기치 않은 오류");
    }
}
