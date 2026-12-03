using ComfortWellbeing.Desktop.Models;

namespace ComfortWellbeing.Desktop.Data;

public class PatientRepository
{
    /// <summary>환자번호로 환자 조회 (8자리 0 채움)</summary>
    public async Task<Patient?> FindAsync(string ptNo)
    {
        const string sql = """
            SELECT PtNo, PtKorNm, HpNo, Addr, DetlAddr
              FROM pam.pmcmptif
             WHERE PtNo = @PtNo
            """;

        var list = await Db.QueryAsync(sql, r => new Patient
        {
            PtNo = r.Str("PtNo"),
            PtKorNm = r.Str("PtKorNm"),
            Tel = r.Str("HpNo"),
            Addr = r.Str("Addr"),
            AddrDtl = r.Str("DetlAddr"),
        }, ("@PtNo", ptNo.Trim().PadLeft(8, '0')));

        return list.FirstOrDefault();
    }
}
