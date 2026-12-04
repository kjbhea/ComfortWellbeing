using ComfortWellbeing.Desktop.Models;

namespace ComfortWellbeing.Desktop.Data;

public class PatientRepository
{
    /// <summary>검색 결과 최대 건수</summary>
    public const int SearchLimit = 300;

    /// <summary>환자번호로 환자 조회 (8자리 0 채움)</summary>
    public async Task<Patient?> FindAsync(string ptNo)
    {
        const string sql = """
            SELECT PtNo, PtKorNm, BrthDd, HpNo, Addr, DetlAddr
              FROM pam.pmcmptif
             WHERE PtNo = @PtNo
            """;

        var list = await Db.QueryAsync(sql, r => new Patient
        {
            PtNo = r.Str("PtNo"),
            PtKorNm = r.Str("PtKorNm"),
            BirthDate = r.Str("BrthDd"),
            Tel = r.Str("HpNo"),
            Addr = r.Str("Addr"),
            AddrDtl = r.Str("DetlAddr"),
        }, ("@PtNo", PadPtNo(ptNo)));

        return list.FirstOrDefault();
    }

    public static string PadPtNo(string ptNo) => ptNo.Trim().PadLeft(8, '0');

    /// <summary>입력이 숫자(환자번호)인지. 하이픈·점·공백은 무시하지 않는다 (전화번호/생년월일은 검색으로).</summary>
    public static bool IsPtNo(string keyword) => keyword.Trim().Length is > 0 and <= 8 && keyword.Trim().All(char.IsDigit);

    /// <summary>
    /// 환자 검색: 숫자면 환자번호·생년월일·전화번호(하이픈 무시) 일부, 그 외는 환자이름 일부.
    /// 예) "5855", "1986", "19860927", "860927", "5101-9364", "유진".
    /// </summary>
    public Task<List<PatientOption>> SearchAsync(string keyword)
    {
        var k = keyword.Trim();
        var digits = new string(k.Where(c => c is not ('-' or '.' or ' ' or '/')).ToArray());
        var isNumber = digits.Length > 0 && digits.All(char.IsDigit);

        var where = isNumber
            ? """
              PtNo LIKE CONCAT('%', @D, '%')
                 OR BrthDd LIKE CONCAT('%', @D, '%')
                 OR Ssn1 = @D
                 OR REPLACE(IFNULL(HpNo, ''), '-', '') LIKE CONCAT('%', @D, '%')
                 OR REPLACE(IFNULL(TelNo, ''), '-', '') LIKE CONCAT('%', @D, '%')
              """
            : "PtKorNm LIKE CONCAT('%', @K, '%')";

        var sql = $"""
            SELECT PtNo, PtKorNm, BrthDd,
                   IF(IFNULL(HpNo, '') <> '', HpNo, IFNULL(TelNo, '')) AS Tel,
                   TRIM(CONCAT(IFNULL(Addr, ''), ' ', IFNULL(DetlAddr, ''))) AS FullAddr
              FROM pam.pmcmptif
             WHERE {where}
             ORDER BY PtKorNm, PtNo
             LIMIT {SearchLimit}
            """;

        return Db.QueryAsync(sql, r => new PatientOption
        {
            PtNo = r.Str("PtNo"),
            PtNm = r.Str("PtKorNm"),
            BirthDate = r.Str("BrthDd"),
            Tel = r.Str("Tel"),
            Addr = r.Str("FullAddr"),
        }, ("@D", digits), ("@K", k));
    }
}
