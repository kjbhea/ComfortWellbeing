using System.Data.Common;
using System.IO;
using System.Text.Json;
using MySql.Data.MySqlClient;

namespace ComfortWellbeing.Desktop.Data;

/// <summary>
/// DB 접속 및 공통 헬퍼.
/// 접속 문자열은 appsettings.json → appsettings.local.json(있으면 덮어씀) 순서로 읽는다.
/// </summary>
internal static class Db
{
    private static readonly Lazy<string> _connectionString = new(LoadConnectionString);

    public static string ConnectionString => _connectionString.Value;

    private static string LoadConnectionString()
    {
        string? cs = null;
        foreach (var name in new[] { "appsettings.json", "appsettings.local.json" })
        {
            var path = Path.Combine(AppContext.BaseDirectory, name);
            if (!File.Exists(path)) continue;

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.TryGetProperty("ConnectionStrings", out var section) &&
                section.TryGetProperty("Pam", out var value))
            {
                cs = value.GetString();
            }
        }

        return cs ?? throw new InvalidOperationException("appsettings.json 에 ConnectionStrings:Pam 설정이 없습니다.");
    }

    public static async Task<MySqlConnection> OpenAsync()
    {
        var conn = new MySqlConnection(ConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    public static MySqlCommand Command(MySqlConnection conn, string sql, MySqlTransaction? tx, params (string Name, object? Value)[] parameters)
    {
        var cmd = new MySqlCommand(sql, conn, tx);
        foreach (var (name, value) in parameters)
        {
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }
        return cmd;
    }

    public static async Task<List<T>> QueryAsync<T>(string sql, Func<DbDataReader, T> map, params (string Name, object? Value)[] parameters)
    {
        await using var conn = await OpenAsync();
        await using var cmd = Command(conn, sql, null, parameters);
        await using var reader = await cmd.ExecuteReaderAsync();

        var list = new List<T>();
        while (await reader.ReadAsync())
        {
            list.Add(map(reader));
        }
        return list;
    }

    public static async Task<int> ExecuteAsync(MySqlConnection conn, MySqlTransaction tx, string sql, params (string Name, object? Value)[] parameters)
    {
        await using var cmd = Command(conn, sql, tx, parameters);
        return await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>영수번호 채번 (DB 함수 wb_nextval)</summary>
    public static async Task<long> NextReceiptNoAsync(MySqlConnection conn, MySqlTransaction tx)
    {
        await using var cmd = Command(conn, "SELECT wb_nextval('AARCP_SEQ')", tx);
        return ToLong(await cmd.ExecuteScalarAsync());
    }

    public static string Str(this DbDataReader r, string column)
    {
        var v = r[column];
        return v is null or DBNull ? string.Empty : v.ToString() ?? string.Empty;
    }

    public static long Long(this DbDataReader r, string column) => ToLong(r[column]);

    /// <summary>BLOB 컬럼 (없으면 null)</summary>
    public static byte[]? Bytes(this DbDataReader r, string column) => r[column] as byte[];

    private static long ToLong(object? v)
    {
        if (v is null or DBNull) return 0;
        try { return Convert.ToInt64(v); }
        catch { return long.TryParse(v.ToString(), out var l) ? l : 0; }
    }

    /// <summary>등록/수정 일시 (yyyyMMdd, HHmmss)</summary>
    public static (string Date, string Time) Stamp()
    {
        var now = DateTime.Now;
        return (now.ToString("yyyyMMdd"), now.ToString("HHmmss"));
    }
}
