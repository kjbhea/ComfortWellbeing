using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ComfortWellbeing.Desktop.Data;
using ComfortWellbeing.Desktop.Models;
using ComfortWellbeing.Desktop.Services;

namespace ComfortWellbeing.Desktop.ViewModels;

/// <summary>코드관리 (기존 BasHerbCd)</summary>
public partial class HerbCodeViewModel : ViewModelBase
{
    private readonly HerbCodeRepository _repo = new();
    private bool _suppressAplDateLoad;

    public ObservableCollection<SetCode> Codes { get; } = new();
    public ObservableCollection<string> AplDates { get; } = new();

    [ObservableProperty] private SetCode? _selectedCode;
    [ObservableProperty] private string? _selectedAplDate;
    [ObservableProperty] private HerbCode _current = HerbCode.New();

    /// <summary>신규 후 코드 입력란으로 포커스</summary>
    public event Action? FocusCodeRequested;

    [RelayCommand]
    private Task SearchAsync() => RunAsync(async () =>
    {
        Codes.Clear();
        foreach (var c in await _repo.FindLatestListAsync())
        {
            Codes.Add(c);
        }
    });

    [RelayCommand]
    private void New()
    {
        SelectedCode = null;
        _suppressAplDateLoad = true;
        AplDates.Clear();
        SelectedAplDate = null;
        _suppressAplDateLoad = false;
        Current = HerbCode.New();
        FocusCodeRequested?.Invoke();
    }

    async partial void OnSelectedCodeChanged(SetCode? value)
    {
        if (value is null) return;

        await RunAsync(async () =>
        {
            var dates = await _repo.FindAplDatesAsync(value.HerbCd);

            _suppressAplDateLoad = true;
            AplDates.Clear();
            foreach (var d in dates) AplDates.Add(d);
            SelectedAplDate = null;
            _suppressAplDateLoad = false;

            // 최신 적용분 선택 → 상세 조회
            SelectedAplDate = AplDates.FirstOrDefault();
        });
    }

    async partial void OnSelectedAplDateChanged(string? value)
    {
        if (_suppressAplDateLoad || value is null || SelectedCode is null) return;

        var herbCd = SelectedCode.HerbCd;
        await RunAsync(async () =>
        {
            Current = await _repo.FindAsync(herbCd, value) ?? HerbCode.New();
        });
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var c = Current;
        if (string.IsNullOrWhiteSpace(c.HerbCd) || string.IsNullOrWhiteSpace(c.HerbNm))
        {
            await Dialog.InfoAsync("코드와 한글명칭은 필수입니다.");
            return;
        }
        if (!IsYmd(c.AplFrDate) || !IsYmd(c.AplToDate) || string.CompareOrdinal(c.AplFrDate, c.AplToDate) > 0)
        {
            await Dialog.InfoAsync("시작일자/종료일자를 확인하세요. (시작일자 ≤ 종료일자)");
            return;
        }

        var ok = await RunAsync(() => _repo.SaveAsync(c));
        if (!ok) return;

        await Dialog.InfoAsync("저장 완료");
        New();
        await SearchAsync();
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        var c = Current;
        if (string.IsNullOrEmpty(c.AplDate))
        {
            await Dialog.InfoAsync("삭제할 코드를 목록에서 선택하세요.");
            return;
        }

        if (!await Dialog.ConfirmAsync($"[{c.HerbCd}] {c.HerbNm} ({c.AplDate} 적용분)을 삭제하시겠습니까?")) return;

        var ok = await RunAsync(() => _repo.DeleteAsync(c.HerbCd, c.AplDate));
        if (!ok) return;

        await Dialog.InfoAsync("삭제 완료");
        New();
        await SearchAsync();
    }

    private static bool IsYmd(string s)
        => DateTime.TryParseExact(s, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}
