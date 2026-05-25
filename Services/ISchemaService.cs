using DBDesk.Models;

namespace DBDesk.Services;

public interface ISchemaService
{
    Task<DatabaseModel> LoadSchemaAsync();
    Task<TableModel> LoadTableSchemaAsync(string tableName);
    Task<int> GetRowsCountAsync(string tableName);
    Task<string> GetCreateSqlAsync(string tableName);
}
