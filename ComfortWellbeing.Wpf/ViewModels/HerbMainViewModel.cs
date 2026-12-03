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

    public HerbMainViewModel()
    {
        Orders.CollectionChanged += OnOrdersChanged;
    }

    /// <summary>환자번호 입력 후 포커스를 되돌릴 때 View 에서 구독</summary>
    public event Action? FocusPatientRequested;

    #region 환자정보

    [ObservableProperty] private string _ptNoInput = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPatient))]
    private Patient _patient = new();

    public bool HasPatient => !string.IsNullOrEmpty(Patient.PtNo);

    [RelayCommand]
    private async Task SearchPatientAsync()
    {
        if (string.IsNullOrWhiteSpace(PtNoInput)) return;

        await RunAsync(async () =>
        {
            var found = await _patientRepo.FindAsync(PtNoInput);
            ClearReceipts();
            ResetOrder();

            if (found is null)
            {
                Patient = new Patient();
                await Dialog.InfoAsync($"환자번호 '{PtNoInput}' 에 해당하는 환자가 없습니다.");
                return;
            }

            Patient = found;
            PtNoInput = found.PtNo;
            await LoadReceiptsCoreAsync();
        });
    }

    [RelayCommand]
    private void ClearAll()
    {
        Patient = new Patient();
        PtNoInput = string.Empty;
        ClearReceipts();
        ResetOrder();
        FocusPatientRequested?.Invoke();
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
        });

        if (ok) await Dialog.InfoAsync("수납취소 완료");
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

    [RelayCommand]
    private Task LoadSetCodesAsync() => RunAsync(async () =>
    {
        SetCodes.Clear();
        foreach (var c in await _herbRepo.FindLatestListAsync())
        {
            SetCodes.Add(c);
        }
    });

    /// <summary>약속처방 더블클릭 → 처방내역에 추가</summary>
    [RelayCommand]
    private void AddSetCode()
    {
        var code = SelectedSetCode;
        if (code is null) return;

        Orders.Add(new OrderItem
        {
            HerbCd = code.HerbCd,
            HerbNm = code.HerbNm,
            BasAmt = code.BasAmt,
            StockCnt = code.StockCnt,
            Qty = 1,
        });
    }

    [RelayCommand]
    private void RemoveOrder(OrderItem? item)
    {
        if (item is not null) Orders.Remove(item);
    }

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
            await _receiptRepo.PayAsync(req);
            ResetOrder();
            await LoadReceiptsCoreAsync();
        });

        if (ok) await Dialog.InfoAsync("수납 완료");
    }

    partial void OnMinusAmtChanged(long value)
    {
        if (value < 0 || value > CalcAmt)
        {
            MinusAmt = 0;
            _ = Dialog.InfoAsync("감액금액은 총계산금액보다 클 수 없습니다.");
            return;
        }
        Recalculate();
    }

    private void ResetOrder()
    {
        Orders.Clear();
        OrderDate = DateTime.Today;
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
    }

    private void OnOrderItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OrderItem.CalcAmt)) Recalculate();
    }

    /// <summary>수납금액 계산</summary>
    private void Recalculate()
    {
        CalcAmt = Orders.Sum(o => o.CalcAmt);
        if (MinusAmt > CalcAmt) MinusAmt = 0;
        PayAmt = CalcAmt - MinusAmt;
    }

    #endregion
}
