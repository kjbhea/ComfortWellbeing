using CommunityToolkit.Mvvm.ComponentModel;

namespace ComfortWellbeing.Desktop.Models;

/// <summary>환자 (pam.pmcmptif)</summary>
public partial class Patient : ObservableObject
{
    [ObservableProperty] private string _ptNo = string.Empty;
    [ObservableProperty] private string _ptKorNm = string.Empty;

    /// <summary>생년월일 (yyyyMMdd)</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BirthText))]
    private string _birthDate = string.Empty;

    public string BirthText => PatientOption.FormatBirth(BirthDate);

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

    /// <summary>현재 재고 (일일재고 + 오늘 입고 - 오늘 사용)</summary>
    [ObservableProperty] private long _stockCnt;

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

/// <summary>약속처방 / 코드관리 목록 (영양제 코드 적용분)</summary>
public partial class SetCode : ObservableObject
{
    public string HerbCd { get; init; } = string.Empty;
    public string AplFrDate { get; init; } = string.Empty;
    public string AplToDate { get; init; } = string.Empty;
    public string HerbNm { get; init; } = string.Empty;
    public string Company { get; init; } = string.Empty;
    public long BasAmt { get; init; }

    /// <summary>정렬순번 (0 = 미지정, 맨 뒤)</summary>
    public long SortSeq { get; init; }
    public string SortText => SortSeq > 0 ? SortSeq.ToString() : string.Empty;

    /// <summary>약병 이미지 PNG (없으면 기본 병 그림)</summary>
    public byte[]? BottleImg { get; init; }

    /// <summary>현재 재고 (일일재고 + 오늘 입고 - 오늘 사용)</summary>
    [ObservableProperty] private long _stockCnt;

    /// <summary>처방 가능 수량 = 현재 재고 - 처방내역에 담은 수량</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSoldOut))]
    [NotifyPropertyChangedFor(nameof(StockLevel))]
    private long _availCnt;

    public bool IsSoldOut => AvailCnt <= 0;

    /// <summary>재고 배지 단계: Ok(넉넉) / Low(5개 이하) / Out(품절)</summary>
    public string StockLevel => AvailCnt <= 0 ? "Out" : AvailCnt <= LowStock ? "Low" : "Ok";

    /// <summary>재고 부족(주황 배지) 기준 수량</summary>
    public const long LowStock = 5;
}

/// <summary>입고관리: 저장된 입고일자 (pam.wb_inwarh 일자별 합계)</summary>
public class InWarhDate
{
    public string AplDate { get; init; } = string.Empty;
    public long ItemCnt { get; init; }
    public long TotalQty { get; init; }
}

/// <summary>입고관리: 일자별 영양제 입고수량 입력 행</summary>
public partial class InWarhItem : ObservableObject
{
    public string HerbCd { get; init; } = string.Empty;
    public string HerbNm { get; init; } = string.Empty;

    [ObservableProperty] private long _qty;

    partial void OnQtyChanged(long value)
    {
        if (value < 0) Qty = 0; // 입고수량은 0 이상
    }
}

/// <summary>감액율 (pam.wb_bbasminusrate) 관리 그리드 행</summary>
public partial class MinusRate : ObservableObject
{
    /// <summary>일련번호 (0 이면 아직 저장하지 않은 신규 행)</summary>
    public long SeqNo { get; set; }

    [ObservableProperty] private string _rateNm = string.Empty;
    [ObservableProperty] private decimal _rate;
    [ObservableProperty] private int _sortSeq;
    [ObservableProperty] private bool _isUse = true;
}

/// <summary>수납정보 감액율 콤보박스 항목. Rate 가 null 이면 "직접 입력"(감액금액을 사용자가 입력)</summary>
public record MinusRateOption(long SeqNo, string Name, decimal? Rate)
{
    public static readonly MinusRateOption Manual = new(0, "직접 입력", null);

    public string DisplayName => Rate is decimal r
        ? (string.IsNullOrWhiteSpace(Name) ? $"{r:0.##}%" : $"{Name} ({r:0.##}%)")
        : Name;

    /// <summary>콤보박스 항목의 접근성/자동화 이름도 표시 문자열로</summary>
    public override string ToString() => DisplayName;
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

    /// <summary>정렬순번 (0 = 미지정). 코드 단위 값으로 같은 코드의 모든 이력에 저장된다.</summary>
    [ObservableProperty] private long _sortSeq;

    /// <summary>약병 이미지 PNG (null = 기본 병 그림). 코드 단위 값.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BottleImage))]
    [NotifyPropertyChangedFor(nameof(HasBottleImg))]
    private byte[]? _bottleImg;

    public System.Windows.Media.ImageSource? BottleImage => Services.HerbImages.ToImage(BottleImg);
    public bool HasBottleImg => BottleImg is { Length: > 0 };

    public static HerbCode New() => new()
    {
        AplFrDate = DateTime.Now.ToString("yyyyMMdd"),
        AplToDate = "99991231",
    };
}

/// <summary>영수증 출력 자료: 환자정보 + 영수정보 + 처방정보</summary>
public record ReceiptPrint(Patient Patient, Receipt Receipt, IReadOnlyList<OrderItem> Orders);

/// <summary>재고관리: 일일재고 일자 (pam.wb_stockdaily 일자별 요약)</summary>
public class StockDate
{
    public string AplDate { get; init; } = string.Empty;
    public long ItemCnt { get; init; }

    /// <summary>조정수량이 있는 품목 수</summary>
    public long AdjsItemCnt { get; init; }
}

/// <summary>
/// 재고관리: 일자·코드별 재고 행. 사용자는 재고수량을 고치고,
/// 계산 재고(이월 + 입고 - 사용)와의 차이가 조정수량으로 저장된다.
/// </summary>
public partial class StockItem : ObservableObject
{
    public string HerbCd { get; init; } = string.Empty;
    public string HerbNm { get; init; } = string.Empty;

    /// <summary>이월(시작) 재고</summary>
    public long CarrfrCnt { get; init; }
    public long IWarhCnt { get; init; }
    public long UseCnt { get; init; }

    /// <summary>불러올 때의 재고수량 (변경 여부 판단)</summary>
    public long OriginalStockCnt { get; init; }

    /// <summary>계산 재고 = 이월 + 입고 - 사용 (조정 전)</summary>
    public long BaseCnt => CarrfrCnt + IWarhCnt - UseCnt;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AdjsCnt))]
    [NotifyPropertyChangedFor(nameof(IsChanged))]
    private long _stockCnt;

    /// <summary>조정수량 = 재고수량 - 계산 재고</summary>
    public long AdjsCnt => StockCnt - BaseCnt;

    public bool IsChanged => StockCnt != OriginalStockCnt;

    private bool _initializing;

    /// <summary>불러온 재고수량 설정 (기존 음수 재고도 그대로 표시)</summary>
    public void InitStock(long value)
    {
        _initializing = true;
        StockCnt = value;
        _initializing = false;
    }

    partial void OnStockCntChanged(long value)
    {
        if (!_initializing && value < 0) StockCnt = 0; // 사용자가 입력하는 재고수량은 0 이상
    }
}

/// <summary>수입집계표 행 (탭마다 쓰는 열이 다르다)</summary>
public sealed class IncomeRow
{
    public string HerbCd { get; init; } = string.Empty;
    public string HerbNm { get; init; } = string.Empty;
    public string Company { get; init; } = string.Empty;
    public long BasAmt { get; init; }
    public string PtNo { get; init; } = string.Empty;
    public string PtNm { get; init; } = string.Empty;
    public string RcpDate { get; init; } = string.Empty;
    public long Qty { get; init; }
    public long Amt { get; init; }
}

/// <summary>수입집계표 코드별 조회의 처방코드 선택 항목</summary>
public partial class CodeOption : ObservableObject
{
    public string HerbCd { get; init; } = string.Empty;
    public string HerbNm { get; init; } = string.Empty;

    [ObservableProperty] private bool _isChecked;

    public string Display => $"{HerbCd}  {HerbNm}";
}

/// <summary>환자 검색 결과 (메인화면 환자 검색 팝업, 수입집계표 환자별 조회)</summary>
public sealed class PatientOption
{
    public string PtNo { get; init; } = string.Empty;
    public string PtNm { get; init; } = string.Empty;
    public string Tel { get; init; } = string.Empty;
    public string BirthDate { get; init; } = string.Empty;
    public string Addr { get; init; } = string.Empty;
    public string BirthText => FormatBirth(BirthDate);

    public static string FormatBirth(string ymd)
        => ymd.Length == 8 && ymd.All(char.IsDigit) ? $"{ymd[..4]}-{ymd.Substring(4, 2)}-{ymd[6..]}" : ymd;

    public string Display => $"{PtNo}  {PtNm}";
}
