using System.Collections.ObjectModel;

namespace DBDesk.Models;

public sealed class IndexModel
{
    public string Name { get; set; } = string.Empty;
    public ObservableCollection<string> Columns { get; set; } = new();
    public bool IsUnique { get; set; }
    public string ColumnsText => string.Join(", ", Columns);
}
