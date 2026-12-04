using ComfortWellbeing.Desktop.Models;

namespace ComfortWellbeing.Desktop.Data;

/// <summary>
/// 수입집계표: 수납일자(wb_aaord.RcpDate) 기준 판매수량·판매금액 집계.
/// 수납취소분은 취소일자에 음수로 저장되므로 기간 합계에서 자연히 상계된다. 합계가 0 인 행은 제외.
/// 판매금액은 처방별 계산금액(감액 전, 무료 0원) 합계다.
/// </summary>
public class IncomeRepository
{
    // 처방일자에 유효한 코드 이력의 명칭/제조사
    private const string HerbJoin = """
          LEFT JOIN pam.wb_bherbcd b
            ON b.HerbCd = a.HerbCd
           AND a.OrdDate BETWEEN b.AplFrDate AND b.AplToDate
        """;

    /// <summary>기간별: 코드·단가별 합계, 판매금액 많은 순</summary>
    public Task<List<IncomeRow>> FindByPeriodAsync(string from, string to)
    {
        var sql = $"""
            SELECT a.HerbCd, MAX(b.HerbNm) AS HerbNm, MAX(b.Company) AS Company, a.BasAmt,
                   SUM(a.Qty) AS Qty, SUM(a.CalcAmt) AS Amt
              FROM pam.wb_aaord a
            {HerbJoin}
             WHERE a.RcpDate BETWEEN @F AND @T
               AND a.HerbCd <> ''
             GROUP BY a.HerbCd, a.BasAmt
            HAVING SUM(a.Qty) <> 0 OR SUM(a.CalcAmt) <> 0
             ORDER BY Amt DESC, a.HerbCd, a.BasAmt
            """;

        return Db.QueryAsync(sql, r => new IncomeRow
        {
            HerbCd = r.Str("HerbCd"),
            HerbNm = r.Str("HerbNm"),
            Company = r.Str("Company"),
            BasAmt = r.Long("BasAmt"),
            Qty = r.Long("Qty"),
            Amt = r.Long("Amt"),
        }, ("@F", from), ("@T", to));
    }

    /// <summary>코드별: 선택 코드(없으면 전체)의 수납일자·환자별 합계, 수납일자·환자이름 순</summary>
    public Task<List<IncomeRow>> FindByCodeAsync(string from, string to, IReadOnlyCollection<string> herbCds)
    {
        var parameters = new List<(string, object?)> { ("@F", from), ("@T", to) };
        var filter = string.Empty;
        if (herbCds.Count > 0)
        {
            var names = herbCds.Select((c, i) => { parameters.Add(($"@C{i}", c)); return $"@C{i}"; });
            filter = $"AND a.HerbCd IN ({string.Join(", ", names)})";
        }

        return FindDetailAsync(filter, "a.RcpDate, PtNm, a.PtNo, a.HerbCd", parameters.ToArray());
    }

    /// <summary>환자별: 수납일자·처방명 순</summary>
    /// <summary>
    /// 환자별: 취소된 영수는 원 영수와 취소분(음수 복사)을 상계해 둘 다 제외한다.
    /// 수납취소 시 원 영수·취소분 영수 모두 wb_aarcp.StsCls = '1' 이 되므로 그 영수번호의 처방을 뺀다.
    /// (취소일이 다른 날이거나 조회기간 밖이어도 원 영수가 남아 보이지 않도록)
    /// </summary>
    public Task<List<IncomeRow>> FindByPatientAsync(string from, string to, string ptNo)
        => FindDetailAsync("""
            AND a.PtNo = @P
                           AND NOT EXISTS (SELECT 1 FROM pam.wb_aarcp r WHERE r.RcpNo = a.RcpNo AND r.StsCls <> '0')
            """, "a.RcpDate, HerbNm, a.HerbCd", ("@F", from), ("@T", to), ("@P", ptNo));

    private static Task<List<IncomeRow>> FindDetailAsync(string filter, string orderBy, params (string, object?)[] parameters)
    {
        var sql = $"""
            SELECT a.HerbCd, MAX(b.HerbNm) AS HerbNm, MAX(b.Company) AS Company,
                   a.PtNo, IFNULL(MAX(p.PtKorNm), '') AS PtNm, a.RcpDate,
                   SUM(a.Qty) AS Qty, SUM(a.CalcAmt) AS Amt
              FROM pam.wb_aaord a
            {HerbJoin}
              LEFT JOIN pam.pmcmptif p
                ON p.PtNo = a.PtNo
             WHERE a.RcpDate BETWEEN @F AND @T
               AND a.HerbCd <> ''
               {filter}
             GROUP BY a.HerbCd, a.PtNo, a.RcpDate
            HAVING SUM(a.Qty) <> 0 OR SUM(a.CalcAmt) <> 0
             ORDER BY {orderBy}
            """;

        return Db.QueryAsync(sql, r => new IncomeRow
        {
            HerbCd = r.Str("HerbCd"),
            HerbNm = r.Str("HerbNm"),
            Company = r.Str("Company"),
            PtNo = r.Str("PtNo"),
            PtNm = r.Str("PtNm"),
            RcpDate = r.Str("RcpDate"),
            Qty = r.Long("Qty"),
            Amt = r.Long("Amt"),
        }, parameters);
    }

    /// <summary>처방코드 선택 목록 (코드별 최신 명칭)</summary>
    public Task<List<CodeOption>> FindCodesAsync()
    {
        const string sql = """
            SELECT b.HerbCd, b.HerbNm
              FROM pam.wb_bherbcd b
             WHERE b.AplFrDate = (SELECT MAX(x.AplFrDate) FROM pam.wb_bherbcd x WHERE x.HerbCd = b.HerbCd)
             ORDER BY b.HerbCd
            """;

        return Db.QueryAsync(sql, r => new CodeOption { HerbCd = r.Str("HerbCd"), HerbNm = r.Str("HerbNm") });
    }

    /// <summary>환자 검색: 환자번호 또는 이름 일부 (최대 200명)</summary>
    public Task<List<PatientOption>> SearchPatientsAsync(string keyword)
    {
        const string sql = """
            SELECT PtNo, PtKorNm, HpNo
              FROM pam.pmcmptif
             WHERE PtNo LIKE CONCAT('%', @K, '%') OR PtKorNm LIKE CONCAT('%', @K, '%')
             ORDER BY PtKorNm, PtNo
             LIMIT 200
            """;

        return Db.QueryAsync(sql, r => new PatientOption
        {
            PtNo = r.Str("PtNo"),
            PtNm = r.Str("PtKorNm"),
            Tel = r.Str("HpNo"),
        }, ("@K", keyword.Trim()));
    }
}
