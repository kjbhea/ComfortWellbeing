using ComfortWellbeing.Desktop.Models;

namespace ComfortWellbeing.Desktop.Data;

public record PaymentRequest(
    string PtNo,
    string OrdDate,
    IReadOnlyList<OrderItem> Items,
    long CalcAmt,
    long MinusAmt,
    long CardAmt,
    long CashAmt,
    long OnLineAmt);

public class ReceiptRepository
{
    /// <summary>환자의 수납내역 (최신순)</summary>
    public Task<List<Receipt>> FindReceiptsAsync(string ptNo)
    {
        const string sql = """
            SELECT RcpNo, RcpDate, PtNo, OrdDate, CalcAmt, MinusAmt,
                   CardAmt, CashAmt, OnlineAmt, StsCls
              FROM pam.wb_aarcp
             WHERE PtNo = @PtNo
             ORDER BY RcpNo DESC
            """;

        return Db.QueryAsync(sql, r => new Receipt
        {
            RcpNo = r.Long("RcpNo"),
            RcpDate = r.Str("RcpDate"),
            PtNo = r.Str("PtNo"),
            OrdDate = r.Str("OrdDate"),
            CalcAmt = r.Long("CalcAmt"),
            MinusAmt = r.Long("MinusAmt"),
            CardAmt = r.Long("CardAmt"),
            CashAmt = r.Long("CashAmt"),
            OnLineAmt = r.Long("OnlineAmt"),
            StsCls = r.Str("StsCls"),
        }, ("@PtNo", ptNo));
    }

    /// <summary>영수번호별 구매(처방)내역</summary>
    public Task<List<OrderItem>> FindOrdersAsync(long rcpNo)
    {
        const string sql = """
            SELECT a.RcpNo, a.RcpDate, a.OrdDate, a.HerbCd, b.HerbNm,
                   a.BasAmt, a.Qty, a.CalcAmt, a.FreeYn
              FROM pam.wb_aaord a
             INNER JOIN pam.wb_bherbcd b
                ON a.HerbCd = b.HerbCd
               AND a.OrdDate BETWEEN b.AplFrDate AND b.AplToDate
             WHERE a.RcpNo = @RcpNo
            """;

        return Db.QueryAsync(sql, r => new OrderItem
        {
            RcpNo = r.Long("RcpNo"),
            RcpDate = r.Str("RcpDate"),
            OrdDate = r.Str("OrdDate"),
            HerbCd = r.Str("HerbCd"),
            HerbNm = r.Str("HerbNm"),
            BasAmt = r.Long("BasAmt"),
            Qty = r.Long("Qty"),
            IsFree = r.Str("FreeYn") == "1",
            // 과거 기록은 DB에 저장된 금액을 그대로 표시 (Qty/IsFree 재계산보다 뒤에 설정)
            CalcAmt = r.Long("CalcAmt"),
        }, ("@RcpNo", rcpNo));
    }

    /// <summary>
    /// 환자의 처방일자별·영양제별 구매수량 합계 (구매내역 탭).
    /// 수납취소분은 음수 수량으로 저장되므로 합산하면 상계되고, 합계가 0 인 건은 제외한다.
    /// </summary>
    public Task<List<PurchaseQty>> FindPurchaseSummaryAsync(string ptNo)
    {
        const string sql = """
            SELECT a.HerbCd, MAX(b.HerbNm) AS HerbNm, a.OrdDate, SUM(a.Qty) AS Qty
              FROM pam.wb_aaord a
              LEFT JOIN pam.wb_bherbcd b
                ON a.HerbCd = b.HerbCd
               AND a.OrdDate BETWEEN b.AplFrDate AND b.AplToDate
             WHERE a.PtNo = @PtNo
             GROUP BY a.HerbCd, a.OrdDate
            HAVING SUM(a.Qty) <> 0
             ORDER BY a.HerbCd, a.OrdDate
            """;

        return Db.QueryAsync(sql, r => new PurchaseQty(
            r.Str("HerbCd"),
            r.Str("HerbNm"),
            r.Str("OrdDate"),
            r.Long("Qty")), ("@PtNo", ptNo));
    }

    /// <summary>수납: 영수(AARCP) 1건 + 처방(AAORD) n건을 한 트랜잭션으로 저장</summary>
    public async Task<long> PayAsync(PaymentRequest req)
    {
        var (date, time) = Db.Stamp();

        await using var conn = await Db.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        var rcpNo = await Db.NextReceiptNoAsync(conn, tx);

        await Db.ExecuteAsync(conn, tx, """
            INSERT INTO pam.wb_aarcp
                  (RcpNo, RcpDate, PtNo, OrdDate, CalcAmt, MinusAmt, CardAmt, CashAmt, OnLineAmt,
                   StsCls, RegDate, RegTime, ModifyDate, ModifyTime)
            VALUES (@RcpNo, @Date, @PtNo, @OrdDate, @CalcAmt, @MinusAmt, @CardAmt, @CashAmt, @OnLineAmt,
                   '0', @Date, @Time, @Date, @Time)
            """,
            ("@RcpNo", rcpNo), ("@Date", date), ("@Time", time), ("@PtNo", req.PtNo),
            ("@OrdDate", req.OrdDate), ("@CalcAmt", req.CalcAmt), ("@MinusAmt", req.MinusAmt),
            ("@CardAmt", req.CardAmt), ("@CashAmt", req.CashAmt), ("@OnLineAmt", req.OnLineAmt));

        foreach (var item in req.Items)
        {
            await Db.ExecuteAsync(conn, tx, """
                INSERT INTO pam.wb_aaord
                      (RcpNo, RcpDate, PtNo, OrdDate, HerbCd, BasAmt, Qty, CalcAmt, FreeYn,
                       StsCls, RegDate, RegTime, ModifyDate, ModifyTime)
                VALUES (@RcpNo, @Date, @PtNo, @OrdDate, @HerbCd, @BasAmt, @Qty, @CalcAmt, @FreeYn,
                       '0', @Date, @Time, @Date, @Time)
                """,
                ("@RcpNo", rcpNo), ("@Date", date), ("@Time", time), ("@PtNo", req.PtNo),
                ("@OrdDate", req.OrdDate), ("@HerbCd", item.HerbCd), ("@BasAmt", item.BasAmt),
                ("@Qty", item.Qty), ("@CalcAmt", item.CalcAmt), ("@FreeYn", item.IsFree ? "1" : "0"));
        }

        await tx.CommitAsync();
        return rcpNo;
    }

    /// <summary>
    /// 수납취소: 원 영수/처방을 음수로 복사한 취소분(StsCls=1)을 새 영수번호로 INSERT 하고
    /// 원 영수의 상태를 1 로 변경한다. (기존 WinForms 로직과 동일)
    /// </summary>
    public async Task CancelAsync(IEnumerable<long> rcpNos)
    {
        var (date, time) = Db.Stamp();

        await using var conn = await Db.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        foreach (var orgRcpNo in rcpNos)
        {
            var newRcpNo = await Db.NextReceiptNoAsync(conn, tx);

            await Db.ExecuteAsync(conn, tx, """
                INSERT INTO pam.wb_aarcp
                      (RcpNo, RcpDate, PtNo, OrdDate, CalcAmt, MinusAmt, CardAmt, CashAmt, OnLineAmt,
                       StsCls, RegDate, RegTime, ModifyDate, ModifyTime)
                SELECT @NewRcpNo, @Date, PtNo, OrdDate, CalcAmt * -1, MinusAmt * -1, CardAmt * -1,
                       CashAmt * -1, OnLineAmt * -1, '1', @Date, @Time, @Date, @Time
                  FROM pam.wb_aarcp
                 WHERE RcpNo = @OrgRcpNo
                """, ("@NewRcpNo", newRcpNo), ("@Date", date), ("@Time", time), ("@OrgRcpNo", orgRcpNo));

            await Db.ExecuteAsync(conn, tx, """
                INSERT INTO pam.wb_aaord
                      (RcpNo, RcpDate, PtNo, OrdDate, HerbCd, BasAmt, Qty, CalcAmt, FreeYn,
                       StsCls, RegDate, RegTime, ModifyDate, ModifyTime)
                SELECT @NewRcpNo, @Date, PtNo, OrdDate, HerbCd, BasAmt, Qty * -1, CalcAmt * -1, FreeYn,
                       '1', @Date, @Time, @Date, @Time
                  FROM pam.wb_aaord
                 WHERE RcpNo = @OrgRcpNo
                """, ("@NewRcpNo", newRcpNo), ("@Date", date), ("@Time", time), ("@OrgRcpNo", orgRcpNo));

            await Db.ExecuteAsync(conn, tx, """
                UPDATE pam.wb_aarcp
                   SET StsCls = '1', ModifyDate = @Date, ModifyTime = @Time
                 WHERE RcpNo = @OrgRcpNo
                """, ("@Date", date), ("@Time", time), ("@OrgRcpNo", orgRcpNo));
        }

        await tx.CommitAsync();
    }
}
