using System.Windows;
using ComfortWellbeing.Desktop.Services;
using ComfortWellbeing.Desktop.ViewModels;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Views;

public partial class HerbCodeWindow : FluentWindow
{
    private readonly HerbCodeViewModel _vm = new();

    public HerbCodeWindow()
    {
        InitializeComponent();
        DataContext = _vm;

        _vm.FocusCodeRequested += () => HerbCdBox.Focus();
        Loaded += OnLoaded;
    }

    /// <summary>코드조회 화면: 영양제 목록과 편집 버튼 없이 해당 코드의 내용만 읽기 전용으로 보여준다.</summary>
    public HerbCodeWindow(string herbCd) : this()
    {
        _lookupHerbCd = herbCd;
        Title = "코드조회";
        TitleBarControl.Title = $"코드조회 · {herbCd}";
        EditButtons.Visibility = Visibility.Collapsed;
        ImageButtons.Visibility = Visibility.Collapsed;
        ListCard.Visibility = Visibility.Collapsed;
        ListColumn.Width = new GridLength(0);
        GapColumn.Width = new GridLength(0);
        Width = 760;
        MinWidth = 600;
    }

    private readonly string? _lookupHerbCd;

    /// <summary>저장/삭제가 있었는지 (닫은 뒤 메인화면 약속처방 새로고침)</summary>
    public bool Changed => _vm.Changed;

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        if (_lookupHerbCd is not null)
        {
            await _vm.LoadLookupAsync(_lookupHerbCd);
            return;
        }
        await _vm.SearchCommand.ExecuteAsync(null);
    }

    /// <summary>약병 이미지 파일 선택 (저장을 눌러야 반영)</summary>
    private async void PickImage_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "약병 이미지 선택",
            Filter = HerbImages.FileFilter,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        if (dialog.ShowDialog(this) != true) return;

        await _vm.SetBottleImageAsync(dialog.FileName);
    }
}
