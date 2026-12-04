using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ComfortWellbeing.Desktop.Data;
using ComfortWellbeing.Desktop.Models;
using ComfortWellbeing.Desktop.Services;

namespace ComfortWellbeing.Desktop.ViewModels;

/// <summary>재고관리 월 선택 항목</summary>
public sealed record StockMonth(DateTime Month)
{
    public string Key => Month.ToString("yyyyMM");
    public string DisplayName => Month.ToString("yyyy년 M월");
    public override string ToString() => DisplayName;
}

/// <summary>
/// 재고관리 (pam.wb_stockdaily): 일일재고집계 결과의 재고수량을 사용자가 고친다.
/// 신규/삭제는 없고, 고친 재고수량과 계산 재고의 차이를 조정수량으로 저장한다.
/// </summary>
public partial class StockDailyViewModel : ViewModelBase
{
    private readonly StockRepository _repo = new();
    private bool _suppress;

    public ObservableCollection<StockMonth> Months { get; } = new();
    public ObservableCollection<StockDate> Dates { get; } = new();
    public ObservableCollection<StockItem> Items { get; } = new();

    [ObservableProperty] private StockMonth? _selectedMonth;
    [ObservableProperty] private StockDate? _selectedDate;

    /// <summary>오른쪽에 불러온 재고일자 (yyyyMMdd, 없으면 빈 값)</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LoadedDateText))]
    [NotifyPropertyChangedFor(nameof(IsTodayLoaded))]
    private string _loadedDate = string.Empty;

    [ObservableProperty] private bool _isDirty;

    /// <summary>재고가 저장되어 메인화면 재고를 다시 불러와야 하는지</summary>
    public bool Changed { get; private set; }

    public string LoadedDateText => string.IsNullOrEmpty(LoadedDate) ? "재고일자를 선택하세요" : FormatYmd(LoadedDate);

    public bool IsTodayLoaded => LoadedDate == DateTime.Today.ToString("yyyyMMdd");

    public long ChangedCount => Items.Count(i => i.IsChanged);

    public async Task InitializeAsync()
    {
        DateTime? first = null;
        if (!await RunAsync(async () =>
            {
                await _repo.EnsureDailyStockAsync(); // 오늘 재고가 없으면 먼저 집계
                first = await _repo.FindFirstDateAsync();
            })) return;

        // 월 목록: 첫 집계월 ~ 이번 달 (최신순). 기본은 이번 달
        var current = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var start = first is DateTime f ? new DateTime(f.Year, f.Month, 1) : current;
        if (start > current) start = current;
        for (var m = current; m >= start; m = m.AddMonths(-1)) Months.Add(new StockMonth(m));

        SelectedMonth = Months[0];
    }

    async partial void OnSelectedMonthChanged(StockMonth? value)
    {
        if (value is null) return;
        await RunAsync(() => LoadDatesAsync(selectLatest: string.IsNullOrEmpty(LoadedDate)));
    }

    [RelayCommand]
    private void PrevMonth() => MoveMonth(+1);

    [RelayCommand]
    private void NextMonth() => MoveMonth(-1);

    private void MoveMonth(int offset)
    {
        if (SelectedMonth is null) return;
        var index = Months.IndexOf(SelectedMonth) + offset; // 목록은 최신순
        if (index >= 0 && index < Months.Count) SelectedMonth = Months[index];
    }

    async partial void OnSelectedDateChanged(StockDate? oldValue, StockDate? newValue)
    {
        if (_suppress || newValue is null || newValue.AplDate == LoadedDate) return;

        if (!await ConfirmDiscardAsync())
        {
            // 이동 취소: 불러온 일자 선택으로 되돌린다
            _suppress = true;
            SelectedDate = Dates.FirstOrDefault(d => d.AplDate == LoadedDate);
            _suppress = false;
            return;
        }
        await RunAsync(() => LoadItemsAsync(newValue.AplDate));
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var changed = Items.Where(i => i.IsChanged).ToList();
        if (string.IsNullOrEmpty(LoadedDate) || changed.Count == 0)
        {
            await Dialog.InfoAsync("변경된 재고수량이 없습니다.");
            return;
        }

        var date = DateTime.ParseExact(LoadedDate, "yyyyMMdd", CultureInfo.InvariantCulture);
        var detail = string.Join("\n", changed.Take(10).Select(i =>
            $"[{i.HerbCd}] {i.HerbNm}: {i.OriginalStockCnt:N0} → {i.StockCnt:N0}"));
        if (changed.Count > 10) detail += $"\n… 외 {changed.Count - 10}건";

        var later = date < DateTime.Today ? "\n\n이후 일자의 이월재고와 현재 재고에도 반영됩니다." : "";
        if (!await Dialog.ConfirmAsync($"{date:yyyy-MM-dd} 재고수량을 저장하시겠습니까?\n\n{detail}{later}")) return;

        var targets = changed.ToDictionary(i => i.HerbCd, i => i.StockCnt);
        var ok = await RunAsync(async () =>
        {
            await _repo.SaveStockAsync(date, targets);
            Changed = true;
            await LoadDatesAsync(selectLatest: false);
            await LoadItemsAsync(LoadedDate);
        });

        if (ok) await Dialog.InfoAsync($"{date:yyyy-MM-dd} 재고 저장 완료");
    }

    /// <summary>저장하지 않은 수정이 있으면 버릴지 묻는다. 계속 진행해도 되면 true.</summary>
    public async Task<bool> ConfirmDiscardAsync()
    {
        if (!IsDirty) return true;
        return await Dialog.ConfirmAsync(
            $"{FormatYmd(LoadedDate)} 재고수량 수정 내용이 저장되지 않았습니다.\n저장하지 않고 진행하시겠습니까?");
    }

    private async Task LoadDatesAsync(bool selectLatest)
    {
        Dates.Clear();
        if (SelectedMonth is null) return;
        foreach (var d in await _repo.FindDatesAsync(SelectedMonth.Key)) Dates.Add(d);

        _suppress = true;
        SelectedDate = Dates.FirstOrDefault(d => d.AplDate == LoadedDate);
        _suppress = false;

        // 처음 열 때: 이번 달 최신 재고일자(보통 오늘)를 바로 보여준다
        if (selectLatest && Dates.Count > 0) await LoadItemsAsync(Dates[0].AplDate);
    }

    private async Task LoadItemsAsync(string aplDate)
    {
        foreach (var i in Items) i.PropertyChanged -= OnItemChanged;
        Items.Clear();

        foreach (var i in await _repo.FindItemsAsync(aplDate))
        {
            i.PropertyChanged += OnItemChanged;
            Items.Add(i);
        }

        LoadedDate = aplDate;
        _suppress = true;
        SelectedDate = Dates.FirstOrDefault(d => d.AplDate == aplDate);
        _suppress = false;

        IsDirty = false;
        OnPropertyChanged(nameof(ChangedCount));
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(StockItem.StockCnt)) return;
        IsDirty = Items.Any(i => i.IsChanged);
        OnPropertyChanged(nameof(ChangedCount));
    }

    private static string FormatYmd(string ymd)
        => DateTime.TryParseExact(ymd, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.ToString("yyyy-MM-dd")
            : ymd;
}
