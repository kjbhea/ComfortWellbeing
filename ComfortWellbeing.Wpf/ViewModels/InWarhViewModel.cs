using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ComfortWellbeing.Desktop.Data;
using ComfortWellbeing.Desktop.Models;
using ComfortWellbeing.Desktop.Services;

namespace ComfortWellbeing.Desktop.ViewModels;

/// <summary>입고관리 (pam.wb_inwarh)</summary>
public partial class InWarhViewModel : ViewModelBase
{
    private readonly InWarhRepository _repo = new();
    private readonly StockRepository _stockRepo = new();
    private bool _suppressDateChange;

    public ObservableCollection<InWarhDate> Dates { get; } = new();
    public ObservableCollection<InWarhItem> Items { get; } = new();

    /// <summary>왼쪽 저장된 입고일자 목록의 선택</summary>
    [ObservableProperty] private InWarhDate? _selectedDate;

    /// <summary>입력 중인 입고일자</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSavedDate))]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    private DateTime _workDate = DateTime.Today;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isDirty;

    /// <summary>입고가 저장·삭제되어 재고를 다시 불러와야 하는지 (창을 닫은 뒤 메인화면이 확인)</summary>
    public bool StockChanged { get; private set; }

    private string WorkYmd => WorkDate.ToString("yyyyMMdd");

    /// <summary>입력 중인 일자가 저장된 일자인지 (삭제 가능)</summary>
    public bool IsSavedDate => Dates.Any(d => d.AplDate == WorkYmd);

    public long TotalQty => Items.Sum(i => i.Qty);

    public async Task InitializeAsync()
    {
        await RunAsync(LoadDatesAsync);
        await RunAsync(LoadItemsAsync);
    }

    partial void OnSelectedDateChanged(InWarhDate? value)
    {
        if (value is null || _suppressDateChange) return;
        if (DateTime.TryParseExact(value.AplDate, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var d))
        {
            WorkDate = d; // 일자 변경 → 해당 일자 입고내역 조회 (수정/삭제)
        }
    }

    private DateTime _loadedDate = DateTime.Today;

    async partial void OnWorkDateChanged(DateTime oldValue, DateTime newValue)
    {
        if (_suppressDateChange || newValue == _loadedDate) return;

        if (!await ConfirmDiscardAsync())
        {
            // 이동 취소: 원래 일자로 되돌린다
            _suppressDateChange = true;
            WorkDate = _loadedDate;
            SelectedDate = Dates.FirstOrDefault(d => d.AplDate == _loadedDate.ToString("yyyyMMdd"));
            _suppressDateChange = false;
            return;
        }

        await RunAsync(LoadItemsAsync);
    }

    [RelayCommand]
    private async Task NewAsync()
    {
        if (!await ConfirmDiscardAsync()) return;

        _suppressDateChange = true;
        SelectedDate = null;
        WorkDate = DateTime.Today;
        _suppressDateChange = false;
        await RunAsync(LoadItemsAsync);
    }

    [RelayCommand(CanExecute = nameof(IsDirty))]
    private async Task SaveAsync()
    {
        var date = WorkDate;
        var ok = await RunAsync(async () =>
        {
            await _repo.SaveAsync(WorkYmd, Items.ToList());
            await _stockRepo.RebuildFromAsync(date);
            StockChanged = true;
            await LoadDatesAsync();
            await LoadItemsAsync();
        });

        if (ok) await Dialog.InfoAsync($"{date:yyyy-MM-dd} 입고 저장 완료");
    }

    [RelayCommand(CanExecute = nameof(IsSavedDate))]
    private async Task DeleteAsync()
    {
        var date = WorkDate;
        if (!await Dialog.ConfirmAsync($"{date:yyyy-MM-dd} 입고내역을 모두 삭제하시겠습니까?")) return;

        var ok = await RunAsync(async () =>
        {
            await _repo.DeleteAsync(WorkYmd);
            await _stockRepo.RebuildFromAsync(date);
            StockChanged = true;
            await LoadDatesAsync();
            await LoadItemsAsync();
        });

        if (ok) await Dialog.InfoAsync($"{date:yyyy-MM-dd} 입고 삭제 완료");
    }

    /// <summary>저장하지 않은 입력이 있으면 버릴지 묻는다. 계속 진행해도 되면 true.</summary>
    public async Task<bool> ConfirmDiscardAsync()
    {
        if (!IsDirty) return true;
        return await Dialog.ConfirmAsync(
            $"{_loadedDate:yyyy-MM-dd} 입고수량이 저장되지 않았습니다.\n저장하지 않고 진행하시겠습니까?");
    }

    private async Task LoadDatesAsync()
    {
        var keep = WorkYmd;
        Dates.Clear();
        foreach (var d in await _repo.FindDatesAsync()) Dates.Add(d);

        _suppressDateChange = true;
        SelectedDate = Dates.FirstOrDefault(d => d.AplDate == keep);
        _suppressDateChange = false;

        OnPropertyChanged(nameof(IsSavedDate));
        DeleteCommand.NotifyCanExecuteChanged();
    }

    private async Task LoadItemsAsync()
    {
        foreach (var i in Items) i.PropertyChanged -= OnItemChanged;
        Items.Clear();

        foreach (var i in await _repo.FindItemsAsync(WorkYmd))
        {
            i.PropertyChanged += OnItemChanged;
            Items.Add(i);
        }

        _loadedDate = WorkDate;
        _suppressDateChange = true;
        SelectedDate = Dates.FirstOrDefault(d => d.AplDate == WorkYmd);
        _suppressDateChange = false;

        IsDirty = false;
        OnPropertyChanged(nameof(TotalQty));
        OnPropertyChanged(nameof(IsSavedDate));
        DeleteCommand.NotifyCanExecuteChanged();
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(InWarhItem.Qty)) return;
        IsDirty = true;
        OnPropertyChanged(nameof(TotalQty));
    }
}
