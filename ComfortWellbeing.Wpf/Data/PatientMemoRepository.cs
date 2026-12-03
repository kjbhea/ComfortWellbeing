namespace ComfortWellbeing.Desktop.Data;

/// <summary>환자메모 (wb_patmemo). 환자당 1건.</summary>
public record PatientMemo(string Memo, string RegDate, string RegTime, string ModifyDate, string ModifyTime);

public class PatientMemoRepository
{
    /// <summary>환자 메모 조회. 저장된 메모가 없으면 null.</summary>
    public async Task<PatientMemo?> FindAsync(string ptNo)
    {
        const string sql = """
            SELECT Memo, RegDate, RegTime, ModifyDate, ModifyTime
              FROM wb_patmemo
             WHERE PtNo = @PtNo
            """;

        var list = await Db.QueryAsync(sql, r => new PatientMemo(
            r.Str("Memo"), r.Str("RegDate"), r.Str("RegTime"), r.Str("ModifyDate"), r.Str("ModifyTime")),
            ("@PtNo", ptNo));

        return list.FirstOrDefault();
    }

    /// <summary>
    /// 메모 저장. 최초 저장이면 RegDate/RegTime 과 ModifyDate/ModifyTime 을 같은 일시로 기록하고,
    /// 이미 있으면 Memo 와 ModifyDate/ModifyTime 만 갱신한다.
    /// </summary>
    public async Task SaveAsync(string ptNo, string memo)
    {
        const string sql = """
            INSERT INTO wb_patmemo (PtNo, Memo, RegDate, RegTime, ModifyDate, ModifyTime)
            VALUES (@PtNo, @Memo, @Date, @Time, @Date, @Time)
            ON DUPLICATE KEY UPDATE
                   Memo       = @Memo,
                   ModifyDate = @Date,
                   ModifyTime = @Time
            """;

        var (date, time) = Db.Stamp();
        await using var conn = await Db.OpenAsync();
        await using var cmd = Db.Command(conn, sql, null,
            ("@PtNo", ptNo), ("@Memo", memo), ("@Date", date), ("@Time", time));
        await cmd.ExecuteNonQueryAsync();
    }
}
