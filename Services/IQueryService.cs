using System.Data;
using DBDesk.Models;

namespace DBDesk.Services;

public interface IQueryService
{
    Task<QueryResult> ExecuteAsync(string sql, CancellationToken token);
    Task<DataTable> LoadTableDataAsync(string tableName, int page, int pageSize);
    Task<int> ApplyChangesAsync(DataTable table, string tableName);
}
