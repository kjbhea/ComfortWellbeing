using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ComfortWellbeing.Desktop.Data;
using ComfortWellbeing.Desktop.Models;
using ComfortWellbeing.Desktop.Services;

namespace ComfortWellbeing.Desktop.ViewModels;

/// <summary>
/// 수입집계표 (수납일자 기준): 기간별 / 코드별 / 환자별 탭, 엑셀 저장, 출력.
/// </summary>
public partial class IncomeViewModel : ViewModelBase
{
    public const int TabPeriod = 0, TabCode = 1, TabPatient = 2;
    private static readonly string[] TabNames = { "기간별", "코드별", "환자별" };

    private readonly IncomeRepository _repo = new();

    public IncomeViewModel()
    {
        var first = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        _periodFrom = _codeFrom = _patientFrom = first;
        _periodTo = _codeTo = _patientTo = DateTime.Today;

        CodesView = CollectionViewSource.GetDefaultView(Codes);
        CodesView.Filter = o => o is CodeOption c && (string.IsNullOrWhiteSpace(CodeFilter)
            || c.HerbCd.Contains(CodeFilter.Trim(), StringComparison.OrdinalIgnoreCase)
            || c.HerbNm.Contains(CodeFilter.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    [ObservableProperty] private int _selectedTab;

    public async Task InitializeAsync()
    {
        await RunAsync(async () =>
        {
            foreach (var c in await _repo.FindCodesAsync())
            {
                c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(CodeOption.IsChecked)) OnPropertyChanged(nameof(CodeSummary)); };
                Codes.Add(c);
            }
        });
        await SearchAsync(); // 기간별: 이번 달 바로 조회
    }

    // ---------------------------------------------------------------- 기간별

    [ObservableProperty] private DateTime _periodFrom;
    [ObservableProperty] private DateTime _periodTo;
    public ObservableCollection<IncomeRow> PeriodRows { get; } = new();

    // ---------------------------------------------------------------- 코드별

    [ObservableProperty] private DateTime _codeFrom;
    [ObservableProperty] private DateTime _codeTo;
    public ObservableCollection<IncomeRow> CodeRows { get; } = new();

    public ObservableCollection<CodeOption> Codes { get; } = new();
    public ICollectionView CodesView { get; }

    [ObservableProperty] private string _codeFilter = string.Empty;
    [ObservableProperty] private bool _isCodePopupOpen;

    partial void OnCodeFilterChanged(string value) => CodesView.Refresh();

    /// <summary>선택한 처방코드 요약 (선택 없음 = 전체)</summary>
    public string CodeSummary
    {
        get
        {
            var picked = Codes.Where(c => c.IsChecked).ToList();
            return picked.Count switch
            {
                0 => "전체 처방코드",
                1 => picked[0].Display,
                _ => $"{picked[0].HerbCd} 외 {picked.Count - 1}건",
            };
        }
    }

    [RelayCommand]
    private void CheckAllCodes()
    {
        foreach (var c in CodesView.Cast<CodeOption>()) c.IsChecked = true;
    }

    [RelayCommand]
    private void ClearCodes()
    {
        foreach (var c in Codes) c.IsChecked = false;
    }

    // ---------------------------------------------------------------- 환자별

    [ObservableProperty] private DateTime _patientFrom;
    [ObservableProperty] private DateTime _patientTo;
    public ObservableCollection<IncomeRow> PatientRows { get; } = new();

    [ObservableProperty] private string _patientKeyword = string.Empty;
    [ObservableProperty] private bool _isPatientPopupOpen;
    public ObservableCollection<PatientOption> PatientResults { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PatientText))]
    private PatientOption? _selectedPatient;

    public string PatientText => SelectedPatient is null ? "환자를 검색해 선택하세요" : SelectedPatient.Display;

    partial void OnSelectedPatientChanged(PatientOption? value)
    {
        if (value is null) return;
        IsPatientPopupOpen = false;
        PatientKeyword = string.Empty;
    }

    [RelayCommand]
    private async Task SearchPatientAsync()
    {
        if (string.IsNullOrWhiteSpace(PatientKeyword))
        {
            await Dialog.InfoAsync("환자번호 또는 환자이름을 입력하세요.");
            return;
        }

        List<PatientOption> found = new();
        if (!await RunAsync(async () => found = await _repo.SearchPatientsAsync(PatientKeyword))) return;

        if (found.Count == 0)
        {
            await Dialog.InfoAsync($"'{PatientKeyword.Trim()}' 에 해당하는 환자가 없습니다.");
            return;
        }
        if (found.Count == 1)
        {
            SelectedPatient = found[0];
            return;
        }

        PatientResults.Clear();
        foreach (var p in found) PatientResults.Add(p);
        IsPatientPopupOpen = true; // 여러 명이면 목록에서 선택
    }

    // ---------------------------------------------------------------- 조회 / 합계

    public long TotalQty => CurrentRows.Sum(r => r.Qty);
    public long TotalAmt => CurrentRows.Sum(r => r.Amt);
    public int RowCount => CurrentRows.Count;

    private ObservableCollection<IncomeRow> CurrentRows => SelectedTab switch
    {
        TabCode => CodeRows,
        TabPatient => PatientRows,
        _ => PeriodRows,
    };

    // 탭별 마지막 조회 조건 (엑셀/출력 머리말)
    private readonly string[][] _conditions = { Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>() };
    private readonly bool[] _searched = new bool[3];

    partial void OnSelectedTabChanged(int value) => NotifyTotals();

    private void NotifyTotals()
    {
        OnPropertyChanged(nameof(TotalQty));
        OnPropertyChanged(nameof(TotalAmt));
        OnPropertyChanged(nameof(RowCount));
    }

    [RelayCommand]
    private async Task SearchAsync()
    {
        var tab = SelectedTab;
        var (from, to) = tab switch
        {
            TabCode => (CodeFrom, CodeTo),
            TabPatient => (PatientFrom, PatientTo),
            _ => (PeriodFrom, PeriodTo),
        };
        if (from.Date > to.Date)
        {
            await Dialog.InfoAsync("시작일자가 종료일자보다 늦습니다.");
            return;
        }
        if (tab == TabPatient && SelectedPatient is null)
        {
            await Dialog.InfoAsync("조회할 환자를 선택하세요.");
            return;
        }

        var f = from.ToString("yyyyMMdd");
        var t = to.ToString("yyyyMMdd");
        var period = $"조회기간: {from:yyyy-MM-dd} ~ {to:yyyy-MM-dd} (수납일자 기준)";
        var picked = Codes.Where(c => c.IsChecked).ToList();
        var patient = SelectedPatient;

        await RunAsync(async () =>
        {
            var rows = tab switch
            {
                TabCode => await _repo.FindByCodeAsync(f, t, picked.Select(c => c.HerbCd).ToList()),
                TabPatient => await _repo.FindByPatientAsync(f, t, patient!.PtNo),
                _ => await _repo.FindByPeriodAsync(f, t),
            };

            var target = tab switch { TabCode => CodeRows, TabPatient => PatientRows, _ => PeriodRows };
            target.Clear();
            foreach (var r in rows) target.Add(r);

            _conditions[tab] = tab switch
            {
                TabCode => new[] { period, "처방코드: " + (picked.Count == 0 ? "전체" : string.Join(", ", picked.Select(c => c.Display))) },
                TabPatient => new[] { period, $"환자: {patient!.Display}" },
                _ => new[] { period },
            };
            _searched[tab] = true;
        });
        NotifyTotals();
    }

    // ---------------------------------------------------------------- 엑셀 / 출력

    /// <summary>현재 탭의 조회 결과로 만든 표. 아직 조회하지 않았으면 null.</summary>
    public ReportTable? BuildReport()
    {
        var tab = SelectedTab;
        if (!_searched[tab]) return null;

        var columns = tab == TabPeriod ? PeriodColumns : DetailColumns;
        return new ReportTable($"수입집계표 ({TabNames[tab]})", _conditions[tab], columns, CurrentRows.Cast<object>().ToList());
    }

    public string ReportFileName()
    {
        var (from, to) = SelectedTab switch
        {
            TabCode => (CodeFrom, CodeTo),
            TabPatient => (PatientFrom, PatientTo),
            _ => (PeriodFrom, PeriodTo),
        };
        return $"수입집계표_{TabNames[SelectedTab]}_{from:yyyyMMdd}_{to:yyyyMMdd}.xlsx";
    }

    public string SheetName => TabNames[SelectedTab];

    private static readonly ReportColumn[] PeriodColumns =
    {
        new("영양제코드", r => ((IncomeRow)r).HerbCd, 100),
        new("영양제명칭", r => ((IncomeRow)r).HerbNm, 230),
        new("제조사", r => ((IncomeRow)r).Company, 150),
        new("단가", r => ((IncomeRow)r).BasAmt, 90, IsNumber: true),
        new("판매수량", r => ((IncomeRow)r).Qty, 90, IsNumber: true, Sum: true),
        new("판매금액", r => ((IncomeRow)r).Amt, 120, IsNumber: true, Sum: true),
    };

    private static readonly ReportColumn[] DetailColumns =
    {
        new("영양제코드", r => ((IncomeRow)r).HerbCd, 90),
        new("영양제명칭", r => ((IncomeRow)r).HerbNm, 190),
        new("제조사", r => ((IncomeRow)r).Company, 130),
        new("환자번호", r => ((IncomeRow)r).PtNo, 90),
        new("환자이름", r => ((IncomeRow)r).PtNm, 90),
        new("수납일자", r => ReportTable.Ymd(((IncomeRow)r).RcpDate), 100),
        new("판매수량", r => ((IncomeRow)r).Qty, 80, IsNumber: true, Sum: true),
        new("판매금액", r => ((IncomeRow)r).Amt, 110, IsNumber: true, Sum: true),
    };
}
