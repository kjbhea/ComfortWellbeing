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
    private string? _lookupHerbCd;

    public ObservableCollection<SetCode> Codes { get; } = new();
    public ObservableCollection<string> AplDates { get; } = new();

    [ObservableProperty] private SetCode? _selectedCode;
    [ObservableProperty] private string? _selectedAplDate;
    [ObservableProperty] private HerbCode _current = HerbCode.New();

    /// <summary>코드조회 모드: 목록·편집 없이 한 코드의 내용만 보여준다.</summary>
    public bool IsLookup => _lookupHerbCd is not null;

    /// <summary>약병 색 선택 항목 (기본색 + 6색)</summary>
    public IReadOnlyList<BottleOption> BottleOptions => HerbBottles.Options;

    /// <summary>저장/삭제가 있었는지 (메인화면 약속처방 새로고침)</summary>
    public bool Changed { get; private set; }

    /// <summary>신규 후 코드 입력란으로 포커스</summary>
    public event Action? FocusCodeRequested;

    [RelayCommand]
    private Task SearchAsync() => RunAsync(async () =>
    {
        Codes.Clear();
        foreach (var c in await _repo.FindLatestListAsync())
        {
            HerbBottles.Set(c.HerbCd, c.BottleColor);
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

    /// <summary>코드조회 모드로 해당 코드의 적용일자 목록과 최신 내용을 불러온다.</summary>
    public Task LoadLookupAsync(string herbCd)
    {
        _lookupHerbCd = herbCd;
        OnPropertyChanged(nameof(IsLookup));
        return LoadAplDatesAsync(herbCd);
    }

    async partial void OnSelectedCodeChanged(SetCode? value)
    {
        if (value is null) return;
        await LoadAplDatesAsync(value.HerbCd);
    }

    private async Task LoadAplDatesAsync(string herbCd)
    {
        await RunAsync(async () =>
        {
            var dates = await _repo.FindAplDatesAsync(herbCd);
            if (dates.Count == 0 && IsLookup)
            {
                await Dialog.InfoAsync($"[{herbCd}] 코드 정보가 없습니다.");
                return;
            }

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
        var herbCd = _lookupHerbCd ?? SelectedCode?.HerbCd;
        if (_suppressAplDateLoad || value is null || herbCd is null) return;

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

        Changed = true;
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

        Changed = true;
        await Dialog.InfoAsync("삭제 완료");
        New();
        await SearchAsync();
    }

    /// <summary>
    /// 목록에서 끌어 놓은 코드를 newIndex 자리로 옮기고, 목록 순서대로 정렬순번(1, 2, 3 …)을 다시 저장한다.
    /// </summary>
    public async Task MoveCodeAsync(SetCode code, int newIndex)
    {
        var oldIndex = Codes.IndexOf(code);
        if (oldIndex < 0) return;
        newIndex = Math.Clamp(newIndex, 0, Codes.Count - 1);
        if (oldIndex == newIndex) return;

        Codes.Move(oldIndex, newIndex);
        var order = Codes.Select(c => c.HerbCd).ToList();

        var ok = await RunAsync(() => _repo.SaveSortOrderAsync(order));
        if (!ok)
        {
            await SearchAsync(); // 저장 실패: DB 순서로 되돌린다
            return;
        }

        for (var i = 0; i < Codes.Count; i++)
        {
            Codes[i].SortSeq = i + 1;
            if (Codes[i].HerbCd == Current.HerbCd) Current.SortSeq = i + 1;
        }
        SelectedCode = code;
        Changed = true;
    }

    private static bool IsYmd(string s)
        => DateTime.TryParseExact(s, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}
