using System.Data;

namespace DBDesk.Models;

public sealed class QueryResult
{
    public DataTable Data { get; set; } = new();
    public int RowsAffected { get; set; }
    public TimeSpan ExecutionTime { get; set; }
    public bool HasResultSet => Data.Columns.Count > 0;
}
