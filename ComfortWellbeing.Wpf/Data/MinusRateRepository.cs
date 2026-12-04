using ComfortWellbeing.Desktop.Models;

namespace ComfortWellbeing.Desktop.Data;

/// <summary>감액율 (pam.wb_bbasminusrate)</summary>
public class MinusRateRepository
{
    /// <summary>감액율관리: 전체 목록 (표시순서, 감액율 순)</summary>
    public Task<List<MinusRate>> FindAllAsync()
    {
        const string sql = """
            SELECT SeqNo, RateNm, MinusRate, SortSeq, UseYn
              FROM pam.wb_bbasminusrate
             ORDER BY SortSeq, MinusRate, SeqNo
            """;

        return Db.QueryAsync(sql, r => new MinusRate
        {
            SeqNo = r.Long("SeqNo"),
            RateNm = r.Str("RateNm"),
            Rate = Convert.ToDecimal(r["MinusRate"]),
            SortSeq = (int)r.Long("SortSeq"),
            IsUse = r.Str("UseYn") != "N",
        });
    }

    /// <summary>수납정보 콤보박스: 사용 중인 감액율</summary>
    public Task<List<MinusRateOption>> FindOptionsAsync()
    {
        const string sql = """
            SELECT SeqNo, RateNm, MinusRate
              FROM pam.wb_bbasminusrate
             WHERE IFNULL(UseYn, 'Y') = 'Y'
             ORDER BY SortSeq, MinusRate, SeqNo
            """;

        return Db.QueryAsync(sql, r => new MinusRateOption(
            r.Long("SeqNo"), r.Str("RateNm"), Convert.ToDecimal(r["MinusRate"])));
    }

    /// <summary>그리드 내용을 한 번에 저장: 삭제 → 수정 → 추가</summary>
    public async Task SaveAsync(IEnumerable<MinusRate> rows, IEnumerable<long> deletedSeqNos)
    {
        var (date, time) = Db.Stamp();

        await using var conn = await Db.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        foreach (var seq in deletedSeqNos)
        {
            await Db.ExecuteAsync(conn, tx,
                "DELETE FROM pam.wb_bbasminusrate WHERE SeqNo = @SeqNo", ("@SeqNo", seq));
        }

        foreach (var row in rows)
        {
            var p = new (string, object?)[]
            {
                ("@SeqNo", row.SeqNo), ("@RateNm", row.RateNm.Trim()), ("@Rate", row.Rate),
                ("@SortSeq", row.SortSeq), ("@UseYn", row.IsUse ? "Y" : "N"), ("@Date", date), ("@Time", time),
            };

            if (row.SeqNo > 0)
            {
                await Db.ExecuteAsync(conn, tx, """
                    UPDATE pam.wb_bbasminusrate
                       SET RateNm = @RateNm, MinusRate = @Rate, SortSeq = @SortSeq, UseYn = @UseYn,
                           ModifyDate = @Date, ModifyTime = @Time
                     WHERE SeqNo = @SeqNo
                    """, p);
            }
            else
            {
                await Db.ExecuteAsync(conn, tx, """
                    INSERT INTO pam.wb_bbasminusrate
                          (RateNm, MinusRate, SortSeq, UseYn, RegDate, RegTime, ModifyDate, ModifyTime)
                    VALUES (@RateNm, @Rate, @SortSeq, @UseYn, @Date, @Time, @Date, @Time)
                    """, p);
            }
        }

        await tx.CommitAsync();
    }
}
