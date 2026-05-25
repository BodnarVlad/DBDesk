using System.Data.Common;

namespace DBDesk.Services;

public interface IDatabaseService
{
    bool IsOpened { get; }
    string DatabasePath { get; }
    Task OpenAsync(string path);
    Task CloseAsync();
    DbConnection GetConnection();
}
