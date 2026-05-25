using System.Data;

namespace DBDesk.Services;

public interface ICsvService
{
    Task ExportDataTableAsync(DataTable table, string path);
}
