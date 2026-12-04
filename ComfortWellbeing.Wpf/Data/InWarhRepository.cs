using ComfortWellbeing.Desktop.Models;

namespace ComfortWellbeing.Desktop.Data;

/// <summary>입고관리 (pam.wb_inwarh)</summary>
public class InWarhRepository
{
    /// <summary>저장된 입고일자 목록 (최신순)</summary>
    public Task<List<InWarhDate>> FindDatesAsync()
    {
        const string sql = """
            SELECT AplDate, COUNT(*) AS ItemCnt, SUM(IWarhCnt) AS TotalQty
              FROM pam.wb_inwarh
             GROUP BY AplDate
             ORDER BY AplDate DESC
            """;

        return Db.QueryAsync(sql, r => new InWarhDate
        {
            AplDate = r.Str("AplDate"),
            ItemCnt = r.Long("ItemCnt"),
            TotalQty = r.Long("TotalQty"),
        });
    }

    /// <summary>
    /// 입고 입력 행: 해당 일자에 유효한(AplFrDate~AplToDate) 모든 코드 + 그 일자에 이미 저장된 코드.
    /// 명칭은 해당 일자에 유효한 적용분, 없으면 최신 적용분.
    /// </summary>
    public Task<List<InWarhItem>> FindItemsAsync(string aplDate)
    {
        const string sql = """
            SELECT k.HerbCd,
                   IFNULL((SELECT b.HerbNm
                             FROM pam.wb_bherbcd b
                            WHERE b.HerbCd = k.HerbCd
                            ORDER BY (@D BETWEEN b.AplFrDate AND b.AplToDate) DESC, b.AplFrDate DESC
                            LIMIT 1), '') AS HerbNm,
                   IFNULL(i.IWarhCnt, 0) AS Qty
              FROM (SELECT HerbCd FROM pam.wb_bherbcd WHERE @D BETWEEN AplFrDate AND AplToDate
                    UNION
                    SELECT HerbCd FROM pam.wb_inwarh WHERE AplDate = @D) k
              LEFT JOIN pam.wb_inwarh i
                ON i.AplDate = @D
               AND i.HerbCd = k.HerbCd
             ORDER BY k.HerbCd
            """;

        return Db.QueryAsync(sql, r => new InWarhItem
        {
            HerbCd = r.Str("HerbCd"),
            HerbNm = r.Str("HerbNm"),
            Qty = r.Long("Qty"),
        }, ("@D", aplDate));
    }

    /// <summary>일자의 입고수량 저장. 수량이 0 인 코드는 저장하지 않는다(기존 행은 삭제).</summary>
    public async Task SaveAsync(string aplDate, IEnumerable<InWarhItem> items)
    {
        var (date, time) = Db.Stamp();

        await using var conn = await Db.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        foreach (var item in items)
        {
            if (item.Qty > 0)
            {
                await Db.ExecuteAsync(conn, tx, """
                    INSERT INTO pam.wb_inwarh
                          (AplDate, HerbCd, IWarhCnt, RegDate, RegTime, ModifyDate, ModifyTime)
                    VALUES (@D, @HerbCd, @Qty, @Date, @Time, @Date, @Time)
                    ON DUPLICATE KEY UPDATE
                           IWarhCnt = VALUES(IWarhCnt), ModifyDate = VALUES(ModifyDate), ModifyTime = VALUES(ModifyTime)
                    """,
                    ("@D", aplDate), ("@HerbCd", item.HerbCd), ("@Qty", item.Qty), ("@Date", date), ("@Time", time));
            }
            else
            {
                await Db.ExecuteAsync(conn, tx,
                    "DELETE FROM pam.wb_inwarh WHERE AplDate = @D AND HerbCd = @HerbCd",
                    ("@D", aplDate), ("@HerbCd", item.HerbCd));
            }
        }

        await tx.CommitAsync();
    }

    public async Task DeleteAsync(string aplDate)
    {
        await using var conn = await Db.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();
        await Db.ExecuteAsync(conn, tx, "DELETE FROM pam.wb_inwarh WHERE AplDate = @D", ("@D", aplDate));
        await tx.CommitAsync();
    }
}
