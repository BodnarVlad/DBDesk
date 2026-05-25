using System.Data;
using System.Globalization;
using System.IO;
using System.Text;

namespace DBDesk.Services;

public sealed class CsvService : ICsvService
{
    private const string Delimiter = ";";

    public async Task ExportDataTableAsync(DataTable table, string path)
    {
        await using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        await writer.WriteLineAsync("sep=;");
        await writer.WriteLineAsync(string.Join(Delimiter, table.Columns.Cast<DataColumn>().Select(column => Escape(column.ColumnName))));
        foreach (DataRow row in table.Rows)
        {
            var values = table.Columns.Cast<DataColumn>().Select(column => Escape(Convert.ToString(row[column], CultureInfo.InvariantCulture) ?? string.Empty));
            await writer.WriteLineAsync(string.Join(Delimiter, values));
        }
    }

    private static string Escape(string value)
    {
        return value.Contains('"') || value.Contains(Delimiter) || value.Contains('\n') || value.Contains('\r')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
    }

}
