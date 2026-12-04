using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ComfortWellbeing.Desktop.Data;
using ComfortWellbeing.Desktop.Models;
using ComfortWellbeing.Desktop.Services;

namespace ComfortWellbeing.Desktop.ViewModels;

public enum PayAccount
{
    Card,
    Cash,
    Online,
}

/// <summary>메인업무 (기존 HerbMain)</summary>
public partial class HerbMainViewModel : ViewModelBase
{
    private readonly PatientRepository _patientRepo = new();
    private readonly ReceiptRepository _receiptRepo = new();
    private readonly HerbCodeRepository _herbRepo = new();
    private readonly PatientMemoRepository _memoRepo = new();
    private readonly StockRepository _stockRepo = new();
    private readonly MinusRateRepository _minusRateRepo = new();

    /// <summary>프로그램 시작 시 1회: 일일재고집계 후 약속처방 조회, 감액율 목록 조회</summary>
    public async Task InitializeAsync()
    {
        await RunAsync(_stockRepo.EnsureDailyStockAsync);
        await LoadSetCodesCommand.ExecuteAsync(null);
        await LoadMinusRatesAsync();
    }

    public HerbMainViewModel()
    {
        Orders.CollectionChanged += OnOrdersChanged;
        SetCodesView = System.Windows.Data.CollectionViewSource.GetDefaultView(SetCodes);
        SetCodesView.Filter = MatchSetCodeFilter;
        SetCodes.CollectionChanged += (_, _) => NotifySetCodeCount();
    }

    /// <summary>환자번호 입력 후 포커스를 되돌릴 때 View 에서 구독</summary>
    public event Action? FocusPatientRequested;

    #region 환자정보

    [ObservableProperty] private string _ptNoInput = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPatient))]
    [NotifyPropertyChangedFor(nameof(IsMemoDirty))]
    [NotifyPropertyChangedFor(nameof(MemoPlaceholder))]
    [NotifyCanExecuteChangedFor(nameof(SaveMemoCommand))]
    private Patient _patient = new();

    public bool HasPatient => !string.IsNullOrEmpty(Patient.PtNo);

    /// <summary>
    /// 환자 검색 팝업을 띄워 선택 결과를 돌려준다 (View 가 설정). 인자: 검색어, 미리 보여줄 결과(없으면 null).
    /// </summary>
    public Func<string, IReadOnlyList<PatientOption>?, PatientOption?>? PickPatient { get; set; }

    /// <summary>
    /// 환자 조회 (환자번호 칸 Enter / 검색 버튼).
    ///  - 빈칸: 환자 검색 팝업
    ///  - 환자번호(숫자): 그 번호의 환자. 없으면 번호·생년월일·전화번호 검색으로 넘어간다
    ///  - 그 외(이름 등): 검색 결과가 1명이면 바로 조회, 2명 이상이면 팝업에서 선택
    /// </summary>
    [RelayCommand]
    private async Task SearchPatientAsync()
    {
        var input = (PtNoInput ?? string.Empty).Trim();
        if (input.Length == 0)
        {
            var picked = PickPatient?.Invoke(string.Empty, null);
            if (picked is not null) await LoadPatientAsync(picked.PtNo);
            return;
        }

        if (PatientRepository.IsPtNo(input))
        {
            Patient? exact = null;
            if (!await RunAsync(async () => exact = await _patientRepo.FindAsync(input))) return;
            if (exact is not null)
            {
                await LoadPatientAsync(exact.PtNo);
                return;
            }
        }

        List<PatientOption> found = new();
        if (!await RunAsync(async () => found = await _patientRepo.SearchAsync(input))) return;

        switch (found.Count)
        {
            case 0:
                if (!await ConfirmUnsavedMemoAsync()) return;
                ClearPatient();
                await Dialog.InfoAsync($"'{input}' 에 해당하는 환자가 없습니다.");
                break;
            case 1:
                await LoadPatientAsync(found[0].PtNo);
                break;
            default:
                var picked = PickPatient?.Invoke(input, found);
                if (picked is not null) await LoadPatientAsync(picked.PtNo);
                break;
        }
    }

    /// <summary>환자번호로 환자를 불러온다 (메모·수납기록 포함)</summary>
    private async Task LoadPatientAsync(string ptNo)
    {
        if (!await ConfirmUnsavedMemoAsync()) return;

        await RunAsync(async () =>
        {
            var found = await _patientRepo.FindAsync(ptNo);
            ClearPatient();
            if (found is null)
            {
                await Dialog.InfoAsync($"환자번호 '{ptNo}' 에 해당하는 환자가 없습니다.");
                return;
            }

            Patient = found;
            PtNoInput = found.PtNo;
            SetMemo(await _memoRepo.FindAsync(found.PtNo));
            await LoadReceiptsCoreAsync();
        });
    }

    private void ClearPatient()
    {
        ClearReceipts();
        ResetOrder();
        ClearMemo();
        Patient = new Patient();
    }

    [RelayCommand]
    private async Task ClearAllAsync()
    {
        if (!await ConfirmUnsavedMemoAsync()) return;

        Patient = new Patient();
        PtNoInput = string.Empty;
        ClearMemo();
        ClearReceipts();
        SetCodeFilter = string.Empty;
        ResetOrder();
        FocusPatientRequested?.Invoke();
    }

    #endregion

    #region 환자메모

    /// <summary>DB 에 저장된(마지막으로 불러오거나 저장한) 메모</summary>
    private string _savedMemo = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMemoDirty))]
    [NotifyCanExecuteChangedFor(nameof(SaveMemoCommand))]
    private string _memoText = string.Empty;

    /// <summary>"최초 등록 / 최종 수정" 안내 문구</summary>
    [ObservableProperty] private string _memoStampText = string.Empty;

    public string MemoPlaceholder => HasPatient
        ? "환자 메모를 입력하세요. (Ctrl+S 저장)"
        : "환자를 조회하면 메모를 입력할 수 있습니다.";

    /// <summary>환자 메모가 저장되지 않은 채 바뀌었는지</summary>
    public bool IsMemoDirty => HasPatient && MemoText != _savedMemo;

    [RelayCommand(CanExecute = nameof(IsMemoDirty))]
    private Task SaveMemoAsync() => SaveMemoCoreAsync();

    private Task<bool> SaveMemoCoreAsync()
    {
        var ptNo = Patient.PtNo;
        var memo = MemoText;
        return RunAsync(async () =>
        {
            await _memoRepo.SaveAsync(ptNo, memo);
            SetMemo(await _memoRepo.FindAsync(ptNo));
        });
    }

    private void SetMemo(PatientMemo? memo)
    {
        _savedMemo = memo?.Memo ?? string.Empty;
        MemoText = _savedMemo;
        MemoStampText = memo is null ? string.Empty
            : !string.IsNullOrEmpty(memo.ModifyDate) ? $"최종 수정 {FormatStamp(memo.ModifyDate, memo.ModifyTime)}"
            : $"최초 등록 {FormatStamp(memo.RegDate, memo.RegTime)}";
        OnPropertyChanged(nameof(IsMemoDirty));
        SaveMemoCommand.NotifyCanExecuteChanged();
    }

    private void ClearMemo() => SetMemo(null);

    private static string FormatStamp(string ymd, string hms)
        => DateTime.TryParseExact(ymd + hms, "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
            ? dt.ToString("yyyy-MM-dd HH:mm")
            : ymd;

    /// <summary>저장하지 않은 메모가 있으면 저장 여부를 묻는다. 계속 진행해도 되면 true.</summary>
    private async Task<bool> ConfirmUnsavedMemoAsync()
    {
        if (!IsMemoDirty) return true;

        if (!await Dialog.ConfirmAsync($"[{Patient.PtNo}] {Patient.PtKorNm} 환자의 메모가 저장되지 않았습니다.\n저장하시겠습니까?"))
        {
            return true; // 저장하지 않고 진행
        }
        return await SaveMemoCoreAsync(); // 저장 실패 시 현재 환자에 머문다
    }

    #endregion

    #region 수납기록 탭

    public ObservableCollection<Receipt> Receipts { get; } = new();
    public ObservableCollection<OrderItem> ReceiptOrders { get; } = new();

    [ObservableProperty] private Receipt? _selectedReceipt;

    async partial void OnSelectedReceiptChanged(Receipt? value)
    {
        ReceiptOrders.Clear();
        if (value is null) return;

        await RunAsync(async () =>
        {
            foreach (var o in await _receiptRepo.FindOrdersAsync(value.RcpNo))
            {
                ReceiptOrders.Add(o);
            }
        });
    }

    [RelayCommand]
    private Task LoadReceiptsAsync() => RunAsync(LoadReceiptsCoreAsync);

    private async Task LoadReceiptsCoreAsync()
    {
        ClearReceipts();
        if (!HasPatient) return;

        foreach (var r in await _receiptRepo.FindReceiptsAsync(Patient.PtNo))
        {
            Receipts.Add(r);
        }

        PurchaseTable = BuildPurchaseTable(await _receiptRepo.FindPurchaseSummaryAsync(Patient.PtNo));
    }

    private void ClearReceipts()
    {
        SelectedReceipt = null;
        Receipts.Clear();
        ReceiptOrders.Clear();
        PurchaseTable = null;
    }

    #endregion

    #region 구매내역 탭

    /// <summary>구매내역 피벗: 행 = 처방코드/처방명, 열 = 처방일자, 값 = 수량</summary>
    [ObservableProperty] private DataView? _purchaseTable;

    /// <summary>날짜 열 이름 접두어 (열 이름: D + yyyyMMdd, 표시 헤더: yyyy-MM-dd)</summary>
    public const string DateColumnPrefix = "D";

    private static DataView BuildPurchaseTable(IReadOnlyList<PurchaseQty> rows)
    {
        var table = new DataTable();
        table.Columns.Add(nameof(PurchaseQty.HerbCd), typeof(string)).Caption = "처방코드";
        table.Columns.Add(nameof(PurchaseQty.HerbNm), typeof(string)).Caption = "처방명";

        foreach (var date in rows.Select(r => r.OrdDate).Distinct().OrderBy(d => d, StringComparer.Ordinal))
        {
            var caption = DateTime.TryParseExact(date, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? d.ToString("yyyy-MM-dd")
                : date;
            table.Columns.Add(DateColumnPrefix + date, typeof(long)).Caption = caption;
        }

        foreach (var herb in rows.GroupBy(r => r.HerbCd).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var row = table.NewRow();
            row[nameof(PurchaseQty.HerbCd)] = herb.Key;
            row[nameof(PurchaseQty.HerbNm)] = herb.First().HerbNm;
            foreach (var p in herb)
            {
                row[DateColumnPrefix + p.OrdDate] = p.Qty; // 구매가 없는 날짜는 빈칸(DBNull)
            }
            table.Rows.Add(row);
        }

        return table.DefaultView;
    }

    [RelayCommand]
    private async Task CancelReceiptsAsync()
    {
        var targets = Receipts.Where(r => r.IsChecked && !r.IsCanceled).ToList();
        if (targets.Count == 0)
        {
            await Dialog.InfoAsync("수납취소할 정상 영수건을 체크하세요.");
            return;
        }

        if (!await Dialog.ConfirmAsync($"선택한 {targets.Count}건을 수납취소 하시겠습니까?")) return;

        var ok = await RunAsync(async () =>
        {
            await _receiptRepo.CancelAsync(targets.Select(t => t.RcpNo));
            await LoadReceiptsCoreAsync();
            await LoadSetCodesCoreAsync(); // 취소분 재고 복원 반영
        });

        if (ok) await Dialog.InfoAsync("수납취소 완료");
    }

    #endregion

    #region 약속처방 검색

    /// <summary>약속처방 그리드가 보는 뷰 (검색어로 거른다)</summary>
    public ICollectionView SetCodesView { get; }

    /// <summary>약속처방 검색어: 처방코드·처방명에 포함되면 표시 (대소문자 무시)</summary>
    [ObservableProperty] private string _setCodeFilter = string.Empty;

    partial void OnSetCodeFilterChanged(string value)
    {
        SetCodesView.Refresh();
        // 선택한 코드가 걸러졌으면 첫 번째 검색 결과를 선택 (Enter 로 바로 추가)
        if (SelectedSetCode is null || !MatchSetCodeFilter(SelectedSetCode))
        {
            SelectedSetCode = SetCodesView.Cast<SetCode>().FirstOrDefault();
        }
        NotifySetCodeCount();
    }

    private bool MatchSetCodeFilter(object item)
    {
        var keyword = SetCodeFilter.Trim();
        if (keyword.Length == 0) return true;
        return item is SetCode c
               && (c.HerbCd.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                   || c.HerbNm.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    private int SetCodeMatchCount => SetCodesView.Cast<object>().Count();

    public string SetCodeCountText => string.IsNullOrWhiteSpace(SetCodeFilter)
        ? $"전체 {SetCodes.Count:N0}건"
        : $"검색결과 {SetCodeMatchCount:N0}건 / 전체 {SetCodes.Count:N0}건";

    public bool HasNoSetCodeMatch => SetCodes.Count > 0 && SetCodeMatchCount == 0;

    private void NotifySetCodeCount()
    {
        OnPropertyChanged(nameof(SetCodeCountText));
        OnPropertyChanged(nameof(HasNoSetCodeMatch));
    }

    #endregion

    #region 구매 탭

    public ObservableCollection<SetCode> SetCodes { get; } = new();
    public ObservableCollection<OrderItem> Orders { get; } = new();

    [ObservableProperty] private SetCode? _selectedSetCode;
    [ObservableProperty] private DateTime _orderDate = DateTime.Today;

    [ObservableProperty] private long _calcAmt;
    [ObservableProperty] private long _minusAmt;
    [ObservableProperty] private long _payAmt;
    [ObservableProperty] private PayAccount _account = PayAccount.Card;

    /// <summary>약속처방(오늘 유효한 코드)과 현재 재고 조회</summary>
    [RelayCommand]
    private Task LoadSetCodesAsync() => RunAsync(LoadSetCodesCoreAsync);

    private async Task LoadSetCodesCoreAsync()
    {
        var selected = SelectedSetCode?.HerbCd;
        var codes = await _herbRepo.FindValidListAsync(DateTime.Today);
        var stock = await _stockRepo.GetCurrentStockAsync();
        await _herbRepo.LoadBottleColorsAsync(); // 병 아이콘(약속처방·처방내역·구매내역)이 행을 그릴 때 찾는다

        SetCodes.Clear();
        foreach (var c in codes)
        {
            c.StockCnt = stock.GetValueOrDefault(c.HerbCd);
            SetCodes.Add(c);
        }
        foreach (var o in Orders)
        {
            o.StockCnt = stock.GetValueOrDefault(o.HerbCd);
        }
        RefreshAvailability();
        SelectedSetCode = SetCodes.FirstOrDefault(c => c.HerbCd == selected);
    }

    /// <summary>처방내역에 담은 코드별 수량 합계</summary>
    private long OrderedQty(string herbCd, OrderItem? except = null)
        => Orders.Where(o => o.HerbCd == herbCd && o != except).Sum(o => o.Qty);

    /// <summary>약속처방 재고 표시 = 현재 재고 - 처방내역에 담은 수량</summary>
    private void RefreshAvailability()
    {
        foreach (var c in SetCodes)
        {
            c.AvailCnt = c.StockCnt - OrderedQty(c.HerbCd);
        }
    }

    /// <summary>약속처방 더블클릭 → 처방내역에 추가 (남은 재고가 없으면 처방 불가)</summary>
    [RelayCommand]
    private async Task AddSetCodeAsync()
    {
        var code = SelectedSetCode;
        if (code is null) return;

        if (code.AvailCnt <= 0)
        {
            await Dialog.InfoAsync(code.StockCnt <= 0
                ? $"[{code.HerbCd}] {code.HerbNm}\n재고가 없어 처방할 수 없습니다."
                : $"[{code.HerbCd}] {code.HerbNm}\n남은 재고 {code.StockCnt:N0}개를 모두 처방내역에 담았습니다.");
            return;
        }

        Orders.Add(new OrderItem
        {
            HerbCd = code.HerbCd,
            HerbNm = code.HerbNm,
            BasAmt = code.BasAmt,
            StockCnt = code.StockCnt,
            Qty = 1,
        });
    }

    private bool _limitingQty;

    /// <summary>수량 수정: 같은 코드의 처방내역 합계가 현재 재고를 넘지 않도록 제한</summary>
    private void LimitQty(OrderItem item)
    {
        if (_limitingQty) return;

        var allowed = Math.Max(item.StockCnt - OrderedQty(item.HerbCd, except: item), 0);
        if (item.Qty <= allowed) return;

        _limitingQty = true;
        item.Qty = allowed;
        _limitingQty = false;

        _ = Dialog.InfoAsync($"[{item.HerbCd}] {item.HerbNm}\n재고({item.StockCnt:N0}개)보다 많이 처방할 수 없습니다.\n" +
                             $"처방 가능 수량: {allowed:N0}개");
    }

    [RelayCommand]
    private void RemoveOrder(OrderItem? item)
    {
        if (item is not null) Orders.Remove(item);
    }

    /// <summary>처방내역 총 수량</summary>
    public long TotalQty => Orders.Sum(o => o.Qty);

    /// <summary>처방내역 전체 삭제</summary>
    [RelayCommand]
    private void ClearOrders() => Orders.Clear();

    /// <summary>수량 + (같은 코드 합계가 재고를 넘으면 LimitQty 가 재고까지로 되돌리고 안내)</summary>
    [RelayCommand]
    private void IncreaseQty(OrderItem? item)
    {
        if (item is not null) item.Qty++;
    }

    /// <summary>수량 − (1 미만으로는 줄이지 않는다. 빼려면 삭제)</summary>
    [RelayCommand]
    private void DecreaseQty(OrderItem? item)
    {
        if (item is not null && item.Qty > 1) item.Qty--;
    }

    #region 영수증 출력

    /// <summary>이번에 수납한 영수번호 (영수증 출력 기본 대상)</summary>
    private long _lastPaidRcpNo;

    /// <summary>
    /// 구매 탭 영수증 출력 대상: 이 화면에서 방금 수납한 영수, 없으면 환자의 가장 최근 정상 영수.
    /// 출력할 영수가 없으면 안내 후 null.
    /// </summary>
    public async Task<ReceiptPrint?> PrepareLatestReceiptPrintAsync()
    {
        if (!HasPatient)
        {
            await Dialog.InfoAsync("환자를 먼저 조회하세요.");
            return null;
        }

        var target = Receipts.FirstOrDefault(r => r.RcpNo == _lastPaidRcpNo && !r.IsCanceled)
                     ?? Receipts.FirstOrDefault(r => !r.IsCanceled);
        if (target is null)
        {
            await Dialog.InfoAsync("출력할 수납 내역이 없습니다.\n수납 후 영수증을 출력하세요.");
            return null;
        }
        return await PrepareReceiptPrintAsync(target);
    }

    /// <summary>수납기록 탭에서 선택한 영수 출력</summary>
    public async Task<ReceiptPrint?> PrepareSelectedReceiptPrintAsync()
    {
        if (SelectedReceipt is null)
        {
            await Dialog.InfoAsync("출력할 영수를 선택하세요.");
            return null;
        }
        return await PrepareReceiptPrintAsync(SelectedReceipt);
    }

    private async Task<ReceiptPrint?> PrepareReceiptPrintAsync(Receipt receipt)
    {
        List<OrderItem>? orders = null;
        if (!await RunAsync(async () => orders = await _receiptRepo.FindOrdersAsync(receipt.RcpNo))) return null;
        return new ReceiptPrint(Patient, receipt, orders!);
    }

    #endregion

    [RelayCommand]
    private async Task PayAsync()
    {
        if (!HasPatient)
        {
            await Dialog.InfoAsync("환자를 먼저 조회하세요.");
            return;
        }
        if (Orders.Count == 0)
        {
            await Dialog.InfoAsync("처방내역이 없습니다. 약속처방을 더블클릭해 추가하세요.");
            return;
        }
        if (Orders.Any(o => o.Qty <= 0))
        {
            await Dialog.InfoAsync("수량은 1 이상이어야 합니다.");
            return;
        }
        if (PayAmt < 0)
        {
            await Dialog.InfoAsync("감액금액은 총계산금액보다 클 수 없습니다.");
            return;
        }

        // 다른 PC 에서 먼저 수납했을 수 있으므로 수납 직전 재고를 다시 확인
        if (!await RunAsync(LoadSetCodesCoreAsync)) return;
        var shortage = Orders.GroupBy(o => o.HerbCd)
            .Select(g => (g.Key, g.First().HerbNm, Qty: g.Sum(o => o.Qty), Stock: g.First().StockCnt))
            .Where(x => x.Qty > x.Stock)
            .ToList();
        if (shortage.Count > 0)
        {
            await Dialog.InfoAsync("재고가 부족해 수납할 수 없습니다.\n\n" + string.Join("\n",
                shortage.Select(s => $"[{s.Key}] {s.HerbNm}: 처방 {s.Qty:N0}개 / 재고 {Math.Max(s.Stock, 0):N0}개")));
            return;
        }

        var req = new PaymentRequest(
            Patient.PtNo,
            OrderDate.ToString("yyyyMMdd"),
            Orders.ToList(),
            CalcAmt,
            MinusAmt,
            CardAmt: Account == PayAccount.Card ? PayAmt : 0,
            CashAmt: Account == PayAccount.Cash ? PayAmt : 0,
            OnLineAmt: Account == PayAccount.Online ? PayAmt : 0);

        var ok = await RunAsync(async () =>
        {
            _lastPaidRcpNo = await _receiptRepo.PayAsync(req);
            ResetOrder();
            await LoadReceiptsCoreAsync();
            await LoadSetCodesCoreAsync(); // 사용량 반영
        });

        if (ok) await Dialog.InfoAsync("수납 완료");
    }

    #region 감액율

    /// <summary>감액율 콤보박스 목록: "직접 입력" + 사용 중인 감액율 (wb_bbasminusrate)</summary>
    public ObservableCollection<MinusRateOption> MinusRates { get; } = new() { MinusRateOption.Manual };

    [ObservableProperty] private MinusRateOption _selectedMinusRate = MinusRateOption.Manual;

    /// <summary>감액율로 감액금액을 계산해 넣는 중 (사용자 직접 입력과 구분)</summary>
    private bool _applyingRate;

    public async Task LoadMinusRatesAsync()
    {
        var selectedSeq = SelectedMinusRate.SeqNo;
        List<MinusRateOption>? list = null;
        if (!await RunAsync(async () => list = await _minusRateRepo.FindOptionsAsync())) return;

        // 콤보박스가 선택한 항목을 목록에서 지우면 선택이 풀리므로, 먼저 "직접 입력"을 선택해 두고
        // 첫 항목("직접 입력")은 그대로 둔 채 나머지만 바꾼다
        _applyingRate = true;
        SelectedMinusRate = MinusRateOption.Manual;
        _applyingRate = false;
        while (MinusRates.Count > 1) MinusRates.RemoveAt(MinusRates.Count - 1);
        foreach (var o in list!) MinusRates.Add(o);

        // 선택했던 감액율이 남아 있으면 다시 선택(바뀐 감액율로 다시 계산), 없으면 직접 입력
        SelectedMinusRate = MinusRates.FirstOrDefault(o => o.SeqNo == selectedSeq) ?? MinusRateOption.Manual;
        Recalculate();
    }

    /// <summary>감액율 선택 → 감액금액 = 총계산금액 × 감액율 (원 미만 절사)</summary>
    partial void OnSelectedMinusRateChanged(MinusRateOption value)
    {
        if (value is null)
        {
            SelectedMinusRate = MinusRateOption.Manual; // 목록을 다시 채우는 동안 선택이 비는 경우
            return;
        }
        Recalculate();
    }

    private static long RateAmount(long calcAmt, decimal rate) => (long)Math.Floor(calcAmt * rate / 100m);

    #endregion

    partial void OnMinusAmtChanged(long value)
    {
        if (value < 0 || value > CalcAmt)
        {
            MinusAmt = 0;
            _ = Dialog.InfoAsync("감액금액은 총계산금액보다 클 수 없습니다.");
            return;
        }

        // 감액금액을 직접 입력하면 감액율 선택을 "직접 입력"으로 바꾼다
        if (!_applyingRate && SelectedMinusRate.Rate is not null && value != RateAmount(CalcAmt, SelectedMinusRate.Rate.Value))
        {
            SelectedMinusRate = MinusRateOption.Manual;
        }
        PayAmt = CalcAmt - MinusAmt;
    }

    private void ResetOrder()
    {
        Orders.Clear();
        OrderDate = DateTime.Today;
        SelectedMinusRate = MinusRateOption.Manual;
        MinusAmt = 0;
        Account = PayAccount.Card;
        Recalculate();
    }

    private void OnOrdersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
            foreach (OrderItem o in e.OldItems) o.PropertyChanged -= OnOrderItemChanged;
        if (e.NewItems is not null)
            foreach (OrderItem o in e.NewItems) o.PropertyChanged += OnOrderItemChanged;

        Recalculate();
        OnPropertyChanged(nameof(TotalQty));
        RefreshAvailability();
    }

    private void OnOrderItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OrderItem.CalcAmt)) Recalculate();
        if (e.PropertyName == nameof(OrderItem.Qty)) OnPropertyChanged(nameof(TotalQty));
        if (e.PropertyName == nameof(OrderItem.Qty) && sender is OrderItem item)
        {
            LimitQty(item);
            RefreshAvailability();
        }
    }

    /// <summary>수납금액 계산</summary>
    private void Recalculate()
    {
        CalcAmt = Orders.Sum(o => o.CalcAmt);

        if (SelectedMinusRate?.Rate is decimal rate)
        {
            // 감액율 선택 중: 처방내역이 바뀌어도 총계산금액에 맞춰 감액금액을 다시 계산
            _applyingRate = true;
            MinusAmt = RateAmount(CalcAmt, rate);
            _applyingRate = false;
        }
        else if (MinusAmt > CalcAmt)
        {
            MinusAmt = 0;
        }
        PayAmt = CalcAmt - MinusAmt;
    }

    #endregion
}
