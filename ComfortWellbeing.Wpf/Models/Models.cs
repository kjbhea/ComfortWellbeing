using CommunityToolkit.Mvvm.ComponentModel;

namespace ComfortWellbeing.Desktop.Models;

/// <summary>환자 (pam.pmcmptif)</summary>
public partial class Patient : ObservableObject
{
    [ObservableProperty] private string _ptNo = string.Empty;
    [ObservableProperty] private string _ptKorNm = string.Empty;
    [ObservableProperty] private string _tel = string.Empty;
    [ObservableProperty] private string _addr = string.Empty;
    [ObservableProperty] private string _addrDtl = string.Empty;
}

/// <summary>수납 (pam.wb_aarcp)</summary>
public partial class Receipt : ObservableObject
{
    [ObservableProperty] private bool _isChecked;

    public long RcpNo { get; init; }
    public string RcpDate { get; init; } = string.Empty;
    public string PtNo { get; init; } = string.Empty;
    public string OrdDate { get; init; } = string.Empty;
    public long CalcAmt { get; init; }
    public long MinusAmt { get; init; }
    public long CardAmt { get; init; }
    public long CashAmt { get; init; }
    public long OnLineAmt { get; init; }

    /// <summary>상태 (0: 정상, 그 외: 취소/취소분)</summary>
    public string StsCls { get; init; } = string.Empty;

    public bool IsCanceled => StsCls != "0";
}

/// <summary>처방 (pam.wb_aaord + 영양제명/재고)</summary>
public partial class OrderItem : ObservableObject
{
    public long RcpNo { get; init; }
    public string RcpDate { get; init; } = string.Empty;
    public string OrdDate { get; init; } = string.Empty;
    public string HerbCd { get; init; } = string.Empty;
    public string HerbNm { get; init; } = string.Empty;
    public long BasAmt { get; init; }
    public long StockCnt { get; init; }

    [ObservableProperty] private long _qty;
    [ObservableProperty] private bool _isFree;
    [ObservableProperty] private long _calcAmt;

    partial void OnQtyChanged(long value) => Recalculate();

    partial void OnIsFreeChanged(bool value) => Recalculate();

    /// <summary>계산금액 = 단가 × 수량 (무료면 0원)</summary>
    private void Recalculate() => CalcAmt = IsFree ? 0 : BasAmt * Qty;
}

/// <summary>처방일자·영양제별 구매수량 합계</summary>
public record PurchaseQty(string HerbCd, string HerbNm, string OrdDate, long Qty);

/// <summary>약속처방 (영양제 코드의 최신 적용분)</summary>
public class SetCode
{
    public string HerbCd { get; init; } = string.Empty;
    public string AplFrDate { get; init; } = string.Empty;
    public string AplToDate { get; init; } = string.Empty;
    public string HerbNm { get; init; } = string.Empty;
    public string Company { get; init; } = string.Empty;
    public long BasAmt { get; init; }
    public long StockCnt { get; init; }
}

/// <summary>영양제 코드 (pam.wb_bherbcd) 편집용</summary>
public partial class HerbCode : ObservableObject
{
    [ObservableProperty] private string _herbCd = string.Empty;

    /// <summary>현재 불러온 레코드의 적용시작일(키). 신규면 빈 값.</summary>
    [ObservableProperty] private string _aplDate = string.Empty;

    [ObservableProperty] private string _aplFrDate = string.Empty;
    [ObservableProperty] private string _aplToDate = string.Empty;
    [ObservableProperty] private string _herbNm = string.Empty;
    [ObservableProperty] private string _company = string.Empty;
    [ObservableProperty] private long _basAmt;
    [ObservableProperty] private long _totalQty;
    [ObservableProperty] private long _qty;
    [ObservableProperty] private long _cnt;
    [ObservableProperty] private string _ingredient = string.Empty;

    public static HerbCode New() => new()
    {
        AplFrDate = DateTime.Now.ToString("yyyyMMdd"),
        AplToDate = "99991231",
    };
}
