using System.Collections.ObjectModel;

namespace DBDesk.Models;

public sealed class TableModel
{
    public string Name { get; set; } = string.Empty;
    public string Schema { get; set; } = string.Empty;
    public ObservableCollection<ColumnModel> Columns { get; set; } = new();
    public ObservableCollection<IndexModel> Indexes { get; set; } = new();
    public ObservableCollection<KeyModel> Keys { get; set; } = new();
    public string CreateSql { get; set; } = string.Empty;
    public int RowsCount { get; set; }
    public string FullName => string.IsNullOrWhiteSpace(Schema) ? Name : $"{Schema}.{Name}";
}
