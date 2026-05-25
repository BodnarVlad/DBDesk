using System.Collections.ObjectModel;

namespace DBDesk.Models;

public sealed class DatabaseModel
{
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public ObservableCollection<TableModel> Tables { get; set; } = new();
    public ObservableCollection<DatabaseViewModel> Views { get; set; } = new();
}
