using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ComfortWellbeing.Desktop.Data;
using ComfortWellbeing.Desktop.Models;
using ComfortWellbeing.Desktop.Services;

namespace ComfortWellbeing.Desktop.ViewModels;

/// <summary>감액율관리 (pam.wb_bbasminusrate)</summary>
public partial class MinusRateViewModel : ViewModelBase
{
    private readonly MinusRateRepository _repo = new();
    private readonly List<long> _deleted = new();

    public ObservableCollection<MinusRate> Rates { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    private MinusRate? _selectedRate;

    [ObservableProperty] private bool _isDirty;

    /// <summary>저장되어 메인화면 콤보박스를 다시 불러와야 하는지</summary>
    public bool Changed { get; private set; }

    /// <summary>추가 후 새 행 편집을 시작하도록 View 에 알린다</summary>
    public event Action<MinusRate>? RowAdded;

    public Task InitializeAsync() => RunAsync(LoadAsync);

    [RelayCommand]
    private void Add()
    {
        var row = new MinusRate
        {
            SortSeq = Rates.Count == 0 ? 1 : Rates.Max(r => r.SortSeq) + 1,
            IsUse = true,
        };
        Track(row);
        Rates.Add(row);
        SelectedRate = row;
        IsDirty = true;
        RowAdded?.Invoke(row);
    }

    private bool CanDelete() => SelectedRate is not null;

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private void Delete()
    {
        var row = SelectedRate;
        if (row is null) return;

        var index = Rates.IndexOf(row);
        if (row.SeqNo > 0) _deleted.Add(row.SeqNo);
        row.PropertyChanged -= OnRowChanged;
        Rates.Remove(row);
        SelectedRate = Rates.Count == 0 ? null : Rates[Math.Min(index, Rates.Count - 1)];
        IsDirty = true;
    }

    /// <summary>
    /// 저장. 버튼은 항상 누를 수 있다(셀 편집 중이면 버튼을 누를 때 값이 반영되어 그때 변경 여부가 정해진다).
    /// </summary>
    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!IsDirty)
        {
            await Dialog.InfoAsync("변경된 내용이 없습니다.");
            return;
        }

        var error = Validate();
        if (error is not null)
        {
            await Dialog.InfoAsync(error);
            return;
        }

        var ok = await RunAsync(async () =>
        {
            await _repo.SaveAsync(Rates.ToList(), _deleted.ToList());
            Changed = true;
            await LoadAsync();
        });

        if (ok) await Dialog.InfoAsync("감액율 저장 완료");
    }

    private string? Validate()
    {
        foreach (var r in Rates)
        {
            var label = string.IsNullOrWhiteSpace(r.RateNm) ? $"{r.Rate:0.##}%" : r.RateNm;
            if (r.Rate <= 0 || r.Rate > 100)
                return $"[{label}] 감액율은 0 보다 크고 100 이하여야 합니다.";
            if (decimal.Round(r.Rate, 2) != r.Rate)
                return $"[{label}] 감액율은 소수점 둘째 자리까지 입력할 수 있습니다.";
            if (r.RateNm.Trim().Length > 50)
                return $"[{label}] 명칭은 50자 이하로 입력하세요.";
        }

        var dup = Rates.GroupBy(r => (r.RateNm.Trim(), r.Rate)).FirstOrDefault(g => g.Count() > 1);
        return dup is null ? null : $"명칭과 감액율이 같은 행이 있습니다: {dup.Key.Item1} {dup.Key.Rate:0.##}%";
    }

    /// <summary>저장하지 않은 변경이 있으면 버릴지 묻는다. 계속 진행해도 되면 true.</summary>
    public async Task<bool> ConfirmDiscardAsync()
    {
        if (!IsDirty) return true;
        return await Dialog.ConfirmAsync("감액율 변경 내용이 저장되지 않았습니다.\n저장하지 않고 닫으시겠습니까?");
    }

    private async Task LoadAsync()
    {
        foreach (var r in Rates) r.PropertyChanged -= OnRowChanged;
        Rates.Clear();
        _deleted.Clear();

        foreach (var r in await _repo.FindAllAsync())
        {
            Track(r);
            Rates.Add(r);
        }

        SelectedRate = null;
        IsDirty = false;
    }

    private void Track(MinusRate row) => row.PropertyChanged += OnRowChanged;

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e) => IsDirty = true;
}
