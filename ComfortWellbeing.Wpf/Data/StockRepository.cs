using System.Globalization;
using MySql.Data.MySqlClient;

namespace ComfortWellbeing.Desktop.Data;

/// <summary>
/// 일일재고 (pam.wb_stockdaily).
///
/// 한 행(재고일자 D, 코드)의 의미:
///  - CarrfrCnt : D 의 시작 재고 (= D-1 의 최종 재고)
///  - IWarhCnt  : D 의 입고량 (wb_inwarh)          ┐ D 가 지난 뒤(다음 날 집계 때) 채운다.
///  - UseCnt    : D 의 사용량 (wb_aaord, 수납일자)  │ 오늘 행은 0 이며, 오늘 입고/사용은
///  - StockCnt  : D 의 최종 재고                    ┘ 현재 재고 조회 시 실시간으로 더한다.
///  - AdjsCnt   : 조정량 (실사 등, 집계 시 보존)
/// 최종 재고 = 시작 재고 + 입고 - 사용 + 조정
/// </summary>
public class StockRepository
{
    private const string LockName = "pam.wb_stockdaily";

    private static string Ymd(DateTime d) => d.ToString("yyyyMMdd");

    private static DateTime ParseYmd(string s) => DateTime.ParseExact(s, "yyyyMMdd", CultureInfo.InvariantCulture);

    /// <summary>
    /// 일일재고집계. 오늘 데이터가 있으면 아무것도 하지 않는다.
    /// 없으면 마지막 집계일부터 어제까지 마감하고 오늘 시작 재고를 만든다
    /// (프로그램을 켜지 않은 날이 있어도 빠짐없이 채운다).
    /// </summary>
    public async Task EnsureDailyStockAsync()
    {
        var today = DateTime.Today;

        await using var conn = await Db.OpenAsync();
        if (await ExistsAsync(conn, null, today)) return;

        await WithLockAsync(conn, async () =>
        {
            // 다른 PC 가 먼저 만들었을 수 있다
            if (await ExistsAsync(conn, null, today)) return;

            var last = await ScalarStringAsync(conn, null,
                "SELECT MAX(AplDate) FROM pam.wb_stockdaily WHERE AplDate < @Today", ("@Today", Ymd(today)));

            var from = string.IsNullOrEmpty(last) ? today : ParseYmd(last);
            await RebuildCoreAsync(conn, from, today);
        });
    }

    /// <summary>
    /// 지난 날짜의 입고가 바뀌었을 때, 그 날짜부터 오늘까지 일일재고를 다시 계산한다.
    /// 집계 기록이 없으면 다음 집계 때 처음부터 계산되므로 할 일이 없다.
    /// </summary>
    public async Task RebuildFromAsync(DateTime changedDate)
    {
        var today = DateTime.Today;
        if (changedDate.Date >= today) return; // 오늘 이후 입고는 현재 재고 조회 시 바로 반영된다

        await using var conn = await Db.OpenAsync();
        await WithLockAsync(conn, async () =>
        {
            var first = await ScalarStringAsync(conn, null, "SELECT MIN(AplDate) FROM pam.wb_stockdaily");
            if (string.IsNullOrEmpty(first)) return;

            var firstDate = ParseYmd(first);
            // 첫 집계일보다 앞선 입고가 바뀌면 첫 집계일의 시작 재고부터 이력으로 다시 계산한다
            var beforeFirst = changedDate.Date < firstDate;
            var from = beforeFirst ? firstDate : changedDate.Date;
            await RebuildCoreAsync(conn, from, today, startFromHistory: beforeFirst);
        });
    }

    /// <summary>
    /// 코드별 현재 재고 = 오늘 시작 재고 + 조정 + 오늘 입고 - 오늘 사용.
    /// 오늘 집계가 없으면(자정이 지난 경우 등) 먼저 집계한다.
    /// </summary>
    public async Task<Dictionary<string, long>> GetCurrentStockAsync()
    {
        await EnsureDailyStockAsync();

        const string sql = """
            SELECT k.HerbCd,
                   IFNULL(s.CarrfrCnt, 0) + IFNULL(s.AdjsCnt, 0) + IFNULL(i.Cnt, 0) - IFNULL(u.Cnt, 0) AS StockCnt
              FROM (SELECT HerbCd FROM pam.wb_stockdaily WHERE AplDate = @Today
                    UNION
                    SELECT HerbCd FROM pam.wb_bherbcd WHERE @Today BETWEEN AplFrDate AND AplToDate) k
              LEFT JOIN pam.wb_stockdaily s
                ON s.AplDate = @Today AND s.HerbCd = k.HerbCd
              LEFT JOIN (SELECT HerbCd, SUM(IWarhCnt) Cnt FROM pam.wb_inwarh
                          WHERE AplDate = @Today GROUP BY HerbCd) i
                ON i.HerbCd = k.HerbCd
              LEFT JOIN (SELECT HerbCd, SUM(Qty) Cnt FROM pam.wb_aaord
                          WHERE RcpDate = @Today GROUP BY HerbCd) u
                ON u.HerbCd = k.HerbCd
            """;

        var rows = await Db.QueryAsync(sql, r => (HerbCd: r.Str("HerbCd"), Cnt: r.Long("StockCnt")),
            ("@Today", Ymd(DateTime.Today)));
        return rows.ToDictionary(x => x.HerbCd, x => x.Cnt);
    }

    /// <summary>
    /// from ~ today 를 하루씩 계산해 저장한다. from 의 시작 재고는
    ///  1) 전날 집계가 있으면 그 최종 재고
    ///  2) 없으면 from 에 이미 저장된 시작 재고 (startFromHistory 가 아니면)
    ///  3) 그것도 없으면 from 이전 전체 입고 - 전체 사용
    /// </summary>
    private static async Task RebuildCoreAsync(MySqlConnection conn, DateTime from, DateTime today,
        bool startFromHistory = false, IReadOnlyDictionary<string, long>? targets = null)
    {
        await using var tx = await conn.BeginTransactionAsync();
        var (stampDate, stampTime) = Db.Stamp();

        var carry = await QueryCountsAsync(conn, tx,
            "SELECT HerbCd, StockCnt AS Cnt FROM pam.wb_stockdaily WHERE AplDate = @D",
            ("@D", Ymd(from.AddDays(-1))));
        if (carry.Count == 0 && !startFromHistory)
        {
            carry = await QueryCountsAsync(conn, tx,
                "SELECT HerbCd, CarrfrCnt AS Cnt FROM pam.wb_stockdaily WHERE AplDate = @D",
                ("@D", Ymd(from)));
        }
        if (carry.Count == 0)
        {
            carry = Merge(
                await QueryCountsAsync(conn, tx,
                    "SELECT HerbCd, SUM(IWarhCnt) Cnt FROM pam.wb_inwarh WHERE AplDate < @D GROUP BY HerbCd", ("@D", Ymd(from))),
                await QueryCountsAsync(conn, tx,
                    "SELECT HerbCd, SUM(Qty) Cnt FROM pam.wb_aaord WHERE RcpDate < @D GROUP BY HerbCd", ("@D", Ymd(from))),
                sign: -1);
        }

        // 기간 내 일자별 입고/사용/조정, 일자별 유효 코드
        var inwarh = await QueryDailyAsync(conn, tx,
            "SELECT AplDate D, HerbCd, SUM(IWarhCnt) Cnt FROM pam.wb_inwarh WHERE AplDate BETWEEN @F AND @T GROUP BY AplDate, HerbCd",
            from, today);
        var use = await QueryDailyAsync(conn, tx,
            "SELECT RcpDate D, HerbCd, SUM(Qty) Cnt FROM pam.wb_aaord WHERE RcpDate BETWEEN @F AND @T GROUP BY RcpDate, HerbCd",
            from, today);
        var adjust = await QueryDailyAsync(conn, tx,
            "SELECT AplDate D, HerbCd, AdjsCnt Cnt FROM pam.wb_stockdaily WHERE AplDate BETWEEN @F AND @T",
            from, today);

        for (var d = from; d <= today; d = d.AddDays(1))
        {
            var ymd = Ymd(d);
            var isToday = d == today;

            // 생성 대상: 그날 유효한 코드 + 재고/입고/사용이 남아 있는 코드
            var codes = new HashSet<string>(await QueryCodesAsync(conn, tx, ymd));
            codes.UnionWith(carry.Where(c => c.Value != 0).Select(c => c.Key));
            codes.UnionWith(Day(inwarh, ymd).Keys);
            codes.UnionWith(Day(use, ymd).Keys);
            if (d == from && targets is not null) codes.UnionWith(targets.Keys); // 재고관리에서 고친 코드는 반드시 남긴다
            codes.Remove(string.Empty);

            // 다시 계산하는 날짜의 기존 행은 지우고 새로 만든다 (조정량은 위에서 읽어 보존)
            await Db.ExecuteAsync(conn, tx, "DELETE FROM pam.wb_stockdaily WHERE AplDate = @D", ("@D", ymd));

            var next = new Dictionary<string, long>();
            foreach (var code in codes.OrderBy(c => c, StringComparer.Ordinal))
            {
                var start = carry.GetValueOrDefault(code);
                var adj = Day(adjust, ymd).GetValueOrDefault(code);
                var iw = isToday ? 0 : Day(inwarh, ymd).GetValueOrDefault(code);
                var used = isToday ? 0 : Day(use, ymd).GetValueOrDefault(code);
                if (d == from && targets is not null && targets.TryGetValue(code, out var target))
                {
                    // 재고관리: 사용자가 정한 재고수량이 되도록 조정량을 다시 계산.
                    // 오늘은 실시간 입고/사용까지 더한 현재 재고 기준이다.
                    adj = target - (start + Day(inwarh, ymd).GetValueOrDefault(code) - Day(use, ymd).GetValueOrDefault(code));
                }
                var stock = start + iw - used + adj;

                await Db.ExecuteAsync(conn, tx, """
                    INSERT INTO pam.wb_stockdaily
                          (AplDate, HerbCd, IWarhCnt, UseCnt, AdjsCnt, StockCnt, CarrfrCnt,
                           RegDate, RegTime, ModifyDate, ModifyTime)
                    VALUES (@D, @HerbCd, @IWarh, @Use, @Adjs, @Stock, @Carr, @Date, @Time, @Date, @Time)
                    """,
                    ("@D", ymd), ("@HerbCd", code), ("@IWarh", iw), ("@Use", used), ("@Adjs", adj),
                    ("@Stock", stock), ("@Carr", start), ("@Date", stampDate), ("@Time", stampTime));

                next[code] = stock;
            }
            carry = next;
        }

        await tx.CommitAsync();
    }


    // ------------------------------------------------------------------ 재고관리

    /// <summary>일일재고 첫 집계일 (월 선택 목록의 시작). 없으면 null.</summary>
    public async Task<DateTime?> FindFirstDateAsync()
    {
        await using var conn = await Db.OpenAsync();
        var first = await ScalarStringAsync(conn, null, "SELECT MIN(AplDate) FROM pam.wb_stockdaily");
        return string.IsNullOrEmpty(first) ? null : ParseYmd(first);
    }

    /// <summary>해당 월(yyyyMM)의 재고일자 목록 (최신순)</summary>
    public Task<List<Models.StockDate>> FindDatesAsync(string yyyyMM)
    {
        const string sql = """
            SELECT AplDate, COUNT(*) AS ItemCnt, SUM(IFNULL(AdjsCnt, 0) <> 0) AS AdjsItemCnt
              FROM pam.wb_stockdaily
             WHERE AplDate LIKE CONCAT(@M, '%')
             GROUP BY AplDate
             ORDER BY AplDate DESC
            """;

        return Db.QueryAsync(sql, r => new Models.StockDate
        {
            AplDate = r.Str("AplDate"),
            ItemCnt = r.Long("ItemCnt"),
            AdjsItemCnt = r.Long("AdjsItemCnt"),
        }, ("@M", yyyyMM));
    }

    /// <summary>
    /// 재고일자의 코드별 재고. 지난 날짜는 마감된 입고/사용, 오늘은 지금까지의 입고/사용(실시간)을 보여주므로
    /// 오늘의 재고수량은 메인화면의 현재 재고와 같다.
    /// </summary>
    public Task<List<Models.StockItem>> FindItemsAsync(string aplDate)
    {
        const string sql = """
            SELECT s.HerbCd,
                   IFNULL((SELECT b.HerbNm
                             FROM pam.wb_bherbcd b
                            WHERE b.HerbCd = s.HerbCd
                            ORDER BY (@D BETWEEN b.AplFrDate AND b.AplToDate) DESC, b.AplFrDate DESC
                            LIMIT 1), '') AS HerbNm,
                   IFNULL(s.CarrfrCnt, 0) AS CarrfrCnt,
                   IF(@D = @Today, IFNULL(i.Cnt, 0), IFNULL(s.IWarhCnt, 0)) AS IWarhCnt,
                   IF(@D = @Today, IFNULL(u.Cnt, 0), IFNULL(s.UseCnt, 0)) AS UseCnt,
                   IFNULL(s.AdjsCnt, 0) AS AdjsCnt
              FROM pam.wb_stockdaily s
              LEFT JOIN (SELECT HerbCd, SUM(IWarhCnt) Cnt FROM pam.wb_inwarh WHERE AplDate = @D GROUP BY HerbCd) i
                ON i.HerbCd = s.HerbCd
              LEFT JOIN (SELECT HerbCd, SUM(Qty) Cnt FROM pam.wb_aaord WHERE RcpDate = @D GROUP BY HerbCd) u
                ON u.HerbCd = s.HerbCd
             WHERE s.AplDate = @D
             ORDER BY s.HerbCd
            """;

        return Db.QueryAsync(sql, r =>
        {
            var carr = r.Long("CarrfrCnt");
            var iw = r.Long("IWarhCnt");
            var used = r.Long("UseCnt");
            var stock = carr + iw - used + r.Long("AdjsCnt");
            var item = new Models.StockItem
            {
                HerbCd = r.Str("HerbCd"),
                HerbNm = r.Str("HerbNm"),
                CarrfrCnt = carr,
                IWarhCnt = iw,
                UseCnt = used,
                OriginalStockCnt = stock,
            };
            item.InitStock(stock);
            return item;
        }, ("@D", aplDate), ("@Today", Ymd(DateTime.Today)));
    }

    /// <summary>
    /// 재고관리 저장: 해당 일자의 재고수량이 targets 가 되도록 조정수량을 저장하고,
    /// 그 일자부터 오늘까지 다시 집계해 이후 일자의 이월재고(=메인화면 현재 재고)에 반영한다.
    /// </summary>
    public async Task SaveStockAsync(DateTime date, IReadOnlyDictionary<string, long> targets)
    {
        var today = DateTime.Today;
        if (date.Date > today) throw new InvalidOperationException("미래 일자의 재고는 수정할 수 없습니다.");

        await EnsureDailyStockAsync();

        await using var conn = await Db.OpenAsync();
        await WithLockAsync(conn, () => RebuildCoreAsync(conn, date.Date, today, targets: targets));
    }

    private static Dictionary<string, long> Day(Dictionary<string, Dictionary<string, long>> daily, string ymd)
        => daily.TryGetValue(ymd, out var m) ? m : Empty;

    private static readonly Dictionary<string, long> Empty = new();

    private static Dictionary<string, long> Merge(Dictionary<string, long> a, Dictionary<string, long> b, int sign)
    {
        var r = new Dictionary<string, long>(a);
        foreach (var (k, v) in b) r[k] = r.GetValueOrDefault(k) + sign * v;
        return r;
    }

    private static async Task<bool> ExistsAsync(MySqlConnection conn, MySqlTransaction? tx, DateTime date)
    {
        await using var cmd = Db.Command(conn,
            "SELECT EXISTS(SELECT 1 FROM pam.wb_stockdaily WHERE AplDate = @D)", tx, ("@D", Ymd(date)));
        return Convert.ToInt64(await cmd.ExecuteScalarAsync()) == 1;
    }

    private static async Task<string?> ScalarStringAsync(MySqlConnection conn, MySqlTransaction? tx, string sql,
        params (string, object?)[] p)
    {
        await using var cmd = Db.Command(conn, sql, tx, p);
        var v = await cmd.ExecuteScalarAsync();
        return v is null or DBNull ? null : v.ToString();
    }

    private static async Task<Dictionary<string, long>> QueryCountsAsync(MySqlConnection conn, MySqlTransaction tx,
        string sql, params (string, object?)[] p)
    {
        var map = new Dictionary<string, long>();
        await using var cmd = Db.Command(conn, sql, tx, p);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var code = r.Str("HerbCd");
            map[code] = map.GetValueOrDefault(code) + r.Long("Cnt");
        }
        return map;
    }

    private static async Task<Dictionary<string, Dictionary<string, long>>> QueryDailyAsync(MySqlConnection conn,
        MySqlTransaction tx, string sql, DateTime from, DateTime to)
    {
        var map = new Dictionary<string, Dictionary<string, long>>();
        await using var cmd = Db.Command(conn, sql, tx, ("@F", Ymd(from)), ("@T", Ymd(to)));
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var day = r.Str("D");
            if (!map.TryGetValue(day, out var m)) map[day] = m = new Dictionary<string, long>();
            var code = r.Str("HerbCd");
            m[code] = m.GetValueOrDefault(code) + r.Long("Cnt");
        }
        return map;
    }

    private static async Task<List<string>> QueryCodesAsync(MySqlConnection conn, MySqlTransaction tx, string ymd)
    {
        var list = new List<string>();
        await using var cmd = Db.Command(conn,
            "SELECT DISTINCT HerbCd FROM pam.wb_bherbcd WHERE @D BETWEEN AplFrDate AND AplToDate", tx, ("@D", ymd));
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(r.Str("HerbCd"));
        return list;
    }

    /// <summary>여러 PC 가 동시에 집계하지 않도록 MySQL 이름 잠금 안에서 실행한다.</summary>
    private static async Task WithLockAsync(MySqlConnection conn, Func<Task> action)
    {
        await using (var get = Db.Command(conn, "SELECT GET_LOCK(@N, 30)", null, ("@N", LockName)))
        {
            if (Convert.ToInt64(await get.ExecuteScalarAsync() ?? 0) != 1)
                throw new InvalidOperationException("다른 PC 에서 재고 집계 중입니다. 잠시 후 다시 시도하세요.");
        }

        try
        {
            await action();
        }
        finally
        {
            await using var release = Db.Command(conn, "SELECT RELEASE_LOCK(@N)", null, ("@N", LockName));
            await release.ExecuteScalarAsync();
        }
    }
}
