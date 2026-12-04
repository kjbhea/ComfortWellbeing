using System.Globalization;
using ComfortWellbeing.Desktop.Models;
using ComfortWellbeing.Desktop.Services;

namespace ComfortWellbeing.Desktop.Data;

public class HerbCodeRepository
{
    /// <summary>코드별 최신 적용분 목록 (코드관리 목록 / 약속처방)</summary>
    public Task<List<SetCode>> FindLatestListAsync()
    {
        const string sql = """
            SELECT a.HerbCd, a.AplFrDate, a.AplToDate, a.HerbNm, a.Company, a.BasAmt, a.SortSeq, a.BottleColor
              FROM pam.wb_bherbcd a
             INNER JOIN (SELECT HerbCd, MAX(AplFrDate) AplFrDate
                           FROM pam.wb_bherbcd
                          GROUP BY HerbCd) b
                ON a.HerbCd = b.HerbCd
               AND a.AplFrDate = b.AplFrDate
             ORDER BY a.SortSeq IS NULL, a.SortSeq, a.HerbCd
            """;

        return Db.QueryAsync(sql, r => new SetCode
        {
            HerbCd = r.Str("HerbCd"),
            AplFrDate = r.Str("AplFrDate"),
            AplToDate = r.Str("AplToDate"),
            HerbNm = r.Str("HerbNm"),
            Company = r.Str("Company"),
            BasAmt = r.Long("BasAmt"),
            SortSeq = r.Long("SortSeq"),
            BottleColor = HerbBottles.Normalize(r.Str("BottleColor")),
        });
    }

    /// <summary>
    /// 모든 코드의 약병 색을 약병 아이콘 캐시(HerbBottles)에 등록한다.
    /// 종료된 코드도 포함 (구매내역·수입집계표에 지난 코드가 나올 수 있으므로).
    /// </summary>
    public async Task LoadBottleColorsAsync()
    {
        var rows = await Db.QueryAsync("""
            SELECT HerbCd, MAX(BottleColor) BottleColor
              FROM pam.wb_bherbcd
             GROUP BY HerbCd
            """, r => (Code: r.Str("HerbCd"), Color: r.Str("BottleColor")));

        foreach (var (code, color) in rows) HerbBottles.Set(code, color);
    }

    /// <summary>약속처방: 기준일자에 유효한(AplFrDate ~ AplToDate) 코드 목록</summary>
    public Task<List<SetCode>> FindValidListAsync(DateTime date)
    {
        const string sql = """
            SELECT a.HerbCd, a.AplFrDate, a.AplToDate, a.HerbNm, a.Company, a.BasAmt, a.SortSeq, a.BottleColor
              FROM pam.wb_bherbcd a
             INNER JOIN (SELECT HerbCd, MAX(AplFrDate) AplFrDate
                           FROM pam.wb_bherbcd
                          WHERE @D BETWEEN AplFrDate AND AplToDate
                          GROUP BY HerbCd) b
                ON a.HerbCd = b.HerbCd
               AND a.AplFrDate = b.AplFrDate
             ORDER BY a.SortSeq IS NULL, a.SortSeq, a.HerbCd
            """;

        return Db.QueryAsync(sql, r => new SetCode
        {
            HerbCd = r.Str("HerbCd"),
            AplFrDate = r.Str("AplFrDate"),
            AplToDate = r.Str("AplToDate"),
            HerbNm = r.Str("HerbNm"),
            Company = r.Str("Company"),
            BasAmt = r.Long("BasAmt"),
            SortSeq = r.Long("SortSeq"),
            BottleColor = HerbBottles.Normalize(r.Str("BottleColor")),
        }, ("@D", date.ToString("yyyyMMdd")));
    }

    /// <summary>코드의 적용시작일 이력 (최신순)</summary>
    public Task<List<string>> FindAplDatesAsync(string herbCd)
    {
        const string sql = """
            SELECT AplFrDate
              FROM pam.wb_bherbcd
             WHERE HerbCd = @HerbCd
             ORDER BY AplFrDate DESC
            """;

        return Db.QueryAsync(sql, r => r.Str("AplFrDate"), ("@HerbCd", herbCd));
    }

    public async Task<HerbCode?> FindAsync(string herbCd, string aplDate)
    {
        const string sql = """
            SELECT HerbCd, AplFrDate, AplToDate, HerbNm, BasAmt, Company,
                   Ingredient, TotalQty, Qty, Cnt, SortSeq, BottleColor
              FROM pam.wb_bherbcd
             WHERE HerbCd = @HerbCd
               AND AplFrDate = @AplFrDate
            """;

        var list = await Db.QueryAsync(sql, r => new HerbCode
        {
            HerbCd = r.Str("HerbCd"),
            AplFrDate = r.Str("AplFrDate"),
            AplToDate = r.Str("AplToDate"),
            AplDate = r.Str("AplFrDate"),
            HerbNm = r.Str("HerbNm"),
            BasAmt = r.Long("BasAmt"),
            Company = r.Str("Company"),
            Ingredient = r.Str("Ingredient"),
            TotalQty = r.Long("TotalQty"),
            Qty = r.Long("Qty"),
            Cnt = r.Long("Cnt"),
            SortSeq = r.Long("SortSeq"),
            BottleColor = HerbBottles.Normalize(r.Str("BottleColor")),
        }, ("@HerbCd", herbCd), ("@AplFrDate", aplDate));

        return list.FirstOrDefault();
    }

    /// <summary>
    /// 저장. 기존 WinForms 로직과 동일:
    ///  - 시작일이 바뀌었고 기존 레코드가 있으면: 기존 레코드 종료일 = 새 시작일-1, 새 이력 INSERT
    ///  - 신규면: INSERT
    ///  - 시작일이 같으면: UPDATE
    /// </summary>
    public async Task SaveAsync(HerbCode p)
    {
        var (date, time) = Db.Stamp();

        await using var conn = await Db.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        if (p.AplDate != p.AplFrDate)
        {
            if (!string.IsNullOrEmpty(p.AplDate))
            {
                var newFrom = DateTime.ParseExact(p.AplFrDate, "yyyyMMdd", CultureInfo.InvariantCulture);
                await Db.ExecuteAsync(conn, tx, """
                    UPDATE pam.wb_bherbcd
                       SET AplToDate = @AplToDate
                     WHERE HerbCd = @HerbCd
                       AND AplFrDate = @AplDate
                    """,
                    ("@AplToDate", newFrom.AddDays(-1).ToString("yyyyMMdd")),
                    ("@HerbCd", p.HerbCd),
                    ("@AplDate", p.AplDate));
            }

            await Db.ExecuteAsync(conn, tx, """
                INSERT INTO pam.wb_bherbcd
                      (HerbCd, AplFrDate, AplToDate, HerbNm, BasAmt, Company, Ingredient,
                       TotalQty, Qty, Cnt, RegDate, RegTime, ModifyDate, ModifyTime)
                VALUES (@HerbCd, @AplFrDate, @AplToDate, @HerbNm, @BasAmt, @Company, @Ingredient,
                       @TotalQty, @Qty, @Cnt, @Date, @Time, @Date, @Time)
                """,
                ("@HerbCd", p.HerbCd), ("@AplFrDate", p.AplFrDate), ("@AplToDate", p.AplToDate),
                ("@HerbNm", p.HerbNm), ("@BasAmt", p.BasAmt), ("@Company", p.Company),
                ("@Ingredient", p.Ingredient), ("@TotalQty", p.TotalQty), ("@Qty", p.Qty),
                ("@Cnt", p.Cnt), ("@Date", date), ("@Time", time));
        }
        else
        {
            await Db.ExecuteAsync(conn, tx, """
                UPDATE pam.wb_bherbcd
                   SET AplToDate = @AplToDate, HerbNm = @HerbNm, BasAmt = @BasAmt,
                       Company = @Company, Ingredient = @Ingredient, TotalQty = @TotalQty,
                       Qty = @Qty, Cnt = @Cnt, ModifyDate = @Date, ModifyTime = @Time
                 WHERE HerbCd = @HerbCd
                   AND AplFrDate = @AplDate
                """,
                ("@AplToDate", p.AplToDate), ("@HerbNm", p.HerbNm), ("@BasAmt", p.BasAmt),
                ("@Company", p.Company), ("@Ingredient", p.Ingredient), ("@TotalQty", p.TotalQty),
                ("@Qty", p.Qty), ("@Cnt", p.Cnt), ("@Date", date), ("@Time", time),
                ("@HerbCd", p.HerbCd), ("@AplDate", p.AplDate));
        }

        // 정렬순번·약병 색은 코드 단위 값: 같은 코드의 모든 이력에 맞춘다 (0/없음 = NULL)
        await Db.ExecuteAsync(conn, tx, """
            UPDATE pam.wb_bherbcd
               SET SortSeq = @SortSeq, BottleColor = @BottleColor
             WHERE HerbCd = @HerbCd
            """,
            ("@SortSeq", p.SortSeq > 0 ? p.SortSeq : null),
            ("@BottleColor", HerbBottles.Normalize(p.BottleColor) is { Length: > 0 } color ? color : null),
            ("@HerbCd", p.HerbCd));

        await tx.CommitAsync();
    }

    /// <summary>목록 순서대로 정렬순번을 1부터 다시 매긴다 (코드관리 목록 드래그 이동). 코드 단위 값이라 모든 이력에 맞춘다.</summary>
    public async Task SaveSortOrderAsync(IReadOnlyList<string> herbCds)
    {
        await using var conn = await Db.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        for (var i = 0; i < herbCds.Count; i++)
        {
            await Db.ExecuteAsync(conn, tx, """
                UPDATE pam.wb_bherbcd
                   SET SortSeq = @SortSeq
                 WHERE HerbCd = @HerbCd
                """, ("@SortSeq", i + 1), ("@HerbCd", herbCds[i]));
        }

        await tx.CommitAsync();
    }

    public async Task DeleteAsync(string herbCd, string aplDate)
    {
        await using var conn = await Db.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        await Db.ExecuteAsync(conn, tx, """
            DELETE FROM pam.wb_bherbcd
             WHERE HerbCd = @HerbCd
               AND AplFrDate = @AplDate
            """, ("@HerbCd", herbCd), ("@AplDate", aplDate));

        await tx.CommitAsync();
    }
}
