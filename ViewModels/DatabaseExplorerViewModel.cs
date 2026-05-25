using System.Collections.ObjectModel;
using DBDesk.Helpers;
using DBDesk.Models;

namespace DBDesk.ViewModels;

public sealed class ExplorerNode : ObservableObject
{
    private bool _isExpanded = true;

    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public object? Value { get; set; }
    public ObservableCollection<ExplorerNode> Children { get; } = new();

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }
}

public sealed class DatabaseExplorerViewModel : ObservableObject
{
    private DatabaseModel? _database;
    private string _searchText = string.Empty;

    public ObservableCollection<ExplorerNode> Nodes { get; } = new();

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                Rebuild();
            }
        }
    }

    public void Load(DatabaseModel? database)
    {
        _database = database;
        Rebuild();
    }

    public void Clear()
    {
        _database = null;
        Nodes.Clear();
    }

    private void Rebuild()
    {
        Nodes.Clear();
        if (_database is null)
        {
            return;
        }

        var databaseNode = new ExplorerNode
        {
            Name = $"Database: {_database.Name}",
            Type = "Database",
            Value = _database
        };

        var tablesNode = new ExplorerNode { Name = "Tables", Type = "Group" };
        foreach (var table in FilterTables(_database.Tables))
        {
            var tableNode = new ExplorerNode
            {
                Name = table.FullName,
                Type = "Table",
                Value = table
            };

            var columnsNode = new ExplorerNode { Name = "Columns", Type = "Group" };
            foreach (var column in table.Columns)
            {
                columnsNode.Children.Add(new ExplorerNode
                {
                    Name = $"{column.Name} : {column.DataType}",
                    Type = "Column",
                    Value = column
                });
            }

            var indexesNode = new ExplorerNode { Name = "Indexes", Type = "Group" };
            foreach (var index in table.Indexes)
            {
                indexesNode.Children.Add(new ExplorerNode
                {
                    Name = index.Name,
                    Type = "Index",
                    Value = index
                });
            }

            var keysNode = new ExplorerNode { Name = "Keys", Type = "Group" };
            foreach (var key in table.Keys)
            {
                keysNode.Children.Add(new ExplorerNode
                {
                    Name = $"{key.Name} ({key.Type})",
                    Type = "Key",
                    Value = key
                });
            }

            tableNode.Children.Add(columnsNode);
            tableNode.Children.Add(indexesNode);
            tableNode.Children.Add(keysNode);
            tablesNode.Children.Add(tableNode);
        }

        var viewsNode = new ExplorerNode { Name = "Views", Type = "Group" };
        foreach (var view in FilterViews(_database.Views))
        {
            viewsNode.Children.Add(new ExplorerNode
            {
                Name = view.FullName,
                Type = "View",
                Value = view
            });
        }

        databaseNode.Children.Add(tablesNode);
        databaseNode.Children.Add(viewsNode);
        Nodes.Add(databaseNode);
    }

    private IEnumerable<TableModel> FilterTables(IEnumerable<TableModel> tables)
    {
        if (string.IsNullOrWhiteSpace(SearchText) || SearchText == "Search objects...")
        {
            return tables;
        }

        return tables.Where(table => table.FullName.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
    }

    private IEnumerable<DatabaseViewModel> FilterViews(IEnumerable<DatabaseViewModel> views)
    {
        if (string.IsNullOrWhiteSpace(SearchText) || SearchText == "Search objects...")
        {
            return views;
        }

        return views.Where(view => view.FullName.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
    }
}
