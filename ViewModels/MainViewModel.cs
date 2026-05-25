using System.Collections.ObjectModel;
using System.Data;
using System.Text.RegularExpressions;
using System.Windows.Input;
using DBDesk.Commands;
using DBDesk.Helpers;
using DBDesk.Models;
using DBDesk.Services;

namespace DBDesk.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly IDatabaseService _databaseService;
    private readonly ISchemaService _schemaService;
    private readonly IQueryService _queryService;
    private readonly ICsvService _csvService;
    private readonly IDialogService _dialogService;
    private readonly List<object> _commands = new();
    private CancellationTokenSource? _queryCancellation;
    private string _openDatabasePath = string.Empty;
    private string _statusText = "No database opened";
    private bool _isDatabaseOpened;
    private DatabaseModel? _currentDatabase;
    private TableModel? _selectedTable;
    private object? _selectedExplorerObject;
    private DataView? _currentTableData;
    private DataView? _queryResultData;
    private string _sqlText = "SELECT *\nFROM sqlite_master;";
    private string _selectedSqlText = string.Empty;
    private int _currentPage = 1;
    private int _pageSize = 100;
    private int _totalRows;
    private DataRowView? _selectedTableRow;

    public MainViewModel(
        IDatabaseService databaseService,
        ISchemaService schemaService,
        IQueryService queryService,
        ICsvService csvService,
        IDialogService dialogService)
    {
        _databaseService = databaseService;
        _schemaService = schemaService;
        _queryService = queryService;
        _csvService = csvService;
        _dialogService = dialogService;

        DatabaseExplorer = new DatabaseExplorerViewModel();
        PageSizes = new ObservableCollection<int> { 100, 500, 1000 };

        OpenDatabaseCommand = Track(new AsyncRelayCommand(OpenDatabaseAsync));
        CloseDatabaseCommand = Track(new AsyncRelayCommand(CloseDatabaseAsync, () => IsDatabaseOpened));
        SaveChangesCommand = Track(new AsyncRelayCommand(ApplyChangesAsync, CanEditTable));
        RefreshSchemaCommand = Track(new AsyncRelayCommand(RefreshSchemaAsync, () => IsDatabaseOpened));
        ExecuteQueryCommand = Track(new AsyncRelayCommand(() => ExecuteQueryAsync(useSelection: false), CanExecuteSql));
        ExecuteSelectedQueryCommand = Track(new AsyncRelayCommand(() => ExecuteQueryAsync(useSelection: true), CanExecuteSql));
        StopQueryCommand = Track(new RelayCommand(StopQuery, () => _queryCancellation is not null));
        ExportCsvCommand = Track(new AsyncRelayCommand(ExportCsvAsync, () => IsDatabaseOpened && (CurrentTableData is not null || QueryResultData is not null)));
        AddRowCommand = Track(new RelayCommand(AddRow, CanEditTable));
        DeleteRowCommand = Track(new RelayCommand(DeleteRow, () => CanEditTable() && SelectedTableRow is not null));
        ApplyChangesCommand = Track(new AsyncRelayCommand(ApplyChangesAsync, CanEditTable));
        RevertChangesCommand = Track(new RelayCommand(RevertChanges, () => CurrentTableData?.Table is not null));
        ClearSqlEditorCommand = Track(new RelayCommand(() => SqlText = string.Empty));
        NewQueryCommand = Track(new RelayCommand(() => SqlText = string.Empty));
        FirstPageCommand = Track(new AsyncRelayCommand(() => GoToPageAsync(1), () => IsDatabaseOpened && SelectedTable is not null && CurrentPage > 1));
        PreviousPageCommand = Track(new AsyncRelayCommand(() => GoToPageAsync(CurrentPage - 1), () => IsDatabaseOpened && SelectedTable is not null && CurrentPage > 1));
        NextPageCommand = Track(new AsyncRelayCommand(() => GoToPageAsync(CurrentPage + 1), () => IsDatabaseOpened && SelectedTable is not null && CurrentPage * PageSize < TotalRows));
        LastPageCommand = Track(new AsyncRelayCommand(() => GoToPageAsync(Math.Max(1, (int)Math.Ceiling((double)TotalRows / PageSize))), () => IsDatabaseOpened && SelectedTable is not null && CurrentPage * PageSize < TotalRows));
    }

    public DatabaseExplorerViewModel DatabaseExplorer { get; }
    public ObservableCollection<TableModel> Tables { get; } = new();
    public ObservableCollection<DatabaseViewModel> Views { get; } = new();
    public ObservableCollection<OperationMessage> Messages { get; } = new();
    public ObservableCollection<int> PageSizes { get; }

    public string OpenDatabasePath
    {
        get => _openDatabasePath;
        set => SetProperty(ref _openDatabasePath, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public string ConnectionTypeText => "SQLite";
    public bool IsReadOnly => false;
    public string AccessModeText => "Read/Write";

    public bool IsDatabaseOpened
    {
        get => _isDatabaseOpened;
        set
        {
            if (SetProperty(ref _isDatabaseOpened, value))
            {
                RaiseCanExecuteChanged();
            }
        }
    }

    public int TablesCount => Tables.Count;

    public DatabaseModel? CurrentDatabase
    {
        get => _currentDatabase;
        set => SetProperty(ref _currentDatabase, value);
    }

    public TableModel? SelectedTable
    {
        get => _selectedTable;
        set
        {
            if (SetProperty(ref _selectedTable, value))
            {
                _ = OnSelectedTableChangedAsync();
            }
        }
    }

    public object? SelectedExplorerObject
    {
        get => _selectedExplorerObject;
        set
        {
            if (SetProperty(ref _selectedExplorerObject, value))
            {
                SelectExplorerObject(value);
            }
        }
    }

    public DataView? CurrentTableData
    {
        get => _currentTableData;
        set
        {
            if (SetProperty(ref _currentTableData, value))
            {
                OnPropertyChanged(nameof(LoadedRowsText));
                RaiseCanExecuteChanged();
            }
        }
    }

    public DataView? QueryResultData
    {
        get => _queryResultData;
        set
        {
            if (SetProperty(ref _queryResultData, value))
            {
                RaiseCanExecuteChanged();
            }
        }
    }

    public string SqlText
    {
        get => _sqlText;
        set
        {
            if (SetProperty(ref _sqlText, value))
            {
                RaiseCanExecuteChanged();
            }
        }
    }

    public string SelectedSqlText
    {
        get => _selectedSqlText;
        set => SetProperty(ref _selectedSqlText, value);
    }

    public int CurrentPage
    {
        get => _currentPage;
        set
        {
            if (SetProperty(ref _currentPage, Math.Max(1, value)))
            {
                RaiseCanExecuteChanged();
            }
        }
    }

    public int PageSize
    {
        get => _pageSize;
        set
        {
            if (SetProperty(ref _pageSize, value))
            {
                CurrentPage = 1;
                _ = LoadSelectedTableDataAsync();
            }
        }
    }

    public int TotalRows
    {
        get => _totalRows;
        set
        {
            if (SetProperty(ref _totalRows, value))
            {
                OnPropertyChanged(nameof(LoadedRowsText));
                RaiseCanExecuteChanged();
            }
        }
    }

    public string LoadedRowsText => $"{CurrentTableData?.Count ?? 0} of {TotalRows} rows loaded";

    public DataRowView? SelectedTableRow
    {
        get => _selectedTableRow;
        set
        {
            if (SetProperty(ref _selectedTableRow, value))
            {
                RaiseCanExecuteChanged();
            }
        }
    }

    public ICommand OpenDatabaseCommand { get; }
    public ICommand CloseDatabaseCommand { get; }
    public ICommand SaveChangesCommand { get; }
    public ICommand RefreshSchemaCommand { get; }
    public ICommand ExecuteQueryCommand { get; }
    public ICommand ExecuteSelectedQueryCommand { get; }
    public ICommand StopQueryCommand { get; }
    public ICommand ExportCsvCommand { get; }
    public ICommand AddRowCommand { get; }
    public ICommand DeleteRowCommand { get; }
    public ICommand ApplyChangesCommand { get; }
    public ICommand RevertChangesCommand { get; }
    public ICommand ClearSqlEditorCommand { get; }
    public ICommand NewQueryCommand { get; }
    public ICommand FirstPageCommand { get; }
    public ICommand PreviousPageCommand { get; }
    public ICommand NextPageCommand { get; }
    public ICommand LastPageCommand { get; }

    private T Track<T>(T command)
    {
        _commands.Add(command!);
        return command;
    }

    private async Task OpenDatabaseAsync()
    {
        var path = _dialogService.OpenDatabaseFile();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            StatusText = "Opening database";
            await _databaseService.OpenAsync(path);
            OpenDatabasePath = path;
            IsDatabaseOpened = true;
            await RefreshSchemaAsync();
            AddMessage("Database opened successfully", MessageType.Success);
            StatusText = "Database opened";
        }
        catch (Exception exception)
        {
            await CloseDatabaseAsync();
            AddError(exception, "Open database failed");
            _dialogService.ShowError(exception.Message);
        }
    }

    private async Task CloseDatabaseAsync()
    {
        await _databaseService.CloseAsync();
        CurrentDatabase = null;
        Tables.Clear();
        Views.Clear();
        CurrentTableData = null;
        QueryResultData = null;
        Messages.Clear();
        DatabaseExplorer.Clear();
        SelectedTable = null;
        OpenDatabasePath = string.Empty;
        TotalRows = 0;
        CurrentPage = 1;
        IsDatabaseOpened = false;
        StatusText = "No database opened";
        OnPropertyChanged(nameof(TablesCount));
    }

    private async Task RefreshSchemaAsync()
    {
        if (!IsDatabaseOpened)
        {
            return;
        }

        try
        {
            StatusText = "Refreshing schema";
            var previouslySelected = SelectedTable?.Name;
            CurrentDatabase = await _schemaService.LoadSchemaAsync();

            Tables.Clear();
            Views.Clear();
            foreach (var table in CurrentDatabase.Tables)
            {
                Tables.Add(table);
            }

            foreach (var view in CurrentDatabase.Views)
            {
                Views.Add(view);
            }

            DatabaseExplorer.Load(CurrentDatabase);
            OnPropertyChanged(nameof(TablesCount));

            SelectedTable = Tables.FirstOrDefault(table => table.Name == previouslySelected) ?? Tables.FirstOrDefault();
            StatusText = "Schema refreshed";
        }
        catch (Exception exception)
        {
            AddError(exception, "Refresh schema failed");
            StatusText = "Error";
        }
    }

    private async Task OnSelectedTableChangedAsync()
    {
        CurrentPage = 1;
        await LoadSelectedTableDataAsync();
        RaiseCanExecuteChanged();
    }

    private async Task LoadSelectedTableDataAsync()
    {
        if (!IsDatabaseOpened || SelectedTable is null)
        {
            CurrentTableData = null;
            TotalRows = 0;
            return;
        }

        try
        {
            StatusText = "Loading table data";
            var table = await _queryService.LoadTableDataAsync(SelectedTable.Name, CurrentPage, PageSize);
            CurrentTableData = table.DefaultView;
            TotalRows = await _schemaService.GetRowsCountAsync(SelectedTable.Name);
            StatusText = "Table loaded";
        }
        catch (Exception exception)
        {
            AddError(exception, "Load table data failed");
            StatusText = "Error";
        }
    }

    private async Task GoToPageAsync(int page)
    {
        CurrentPage = page;
        await LoadSelectedTableDataAsync();
    }

    private void AddRow()
    {
        try
        {
            var table = CurrentTableData?.Table;
            if (table is null)
            {
                return;
            }

            table.Rows.Add(table.NewRow());
            OnPropertyChanged(nameof(LoadedRowsText));
            AddMessage("New row added. Fill required values and click Apply.", MessageType.Info);
        }
        catch (Exception exception)
        {
            AddError(exception, "Add row failed");
        }
    }

    private void DeleteRow()
    {
        SelectedTableRow?.Delete();
        SelectedTableRow = null;
        OnPropertyChanged(nameof(LoadedRowsText));
    }

    private async Task ApplyChangesAsync()
    {
        if (SelectedTable is null || CurrentTableData?.Table is null)
        {
            return;
        }

        try
        {
            StatusText = "Saving changes";
            var affected = await _queryService.ApplyChangesAsync(CurrentTableData.Table, SelectedTable.Name);
            await LoadSelectedTableDataAsync();
            AddMessage($"Changes saved. Rows affected: {affected}", MessageType.Success);
            StatusText = "Changes saved";
        }
        catch (Exception exception)
        {
            AddError(exception, "Save changes failed");
            StatusText = "Error";
        }
    }

    private void RevertChanges()
    {
        CurrentTableData?.Table?.RejectChanges();
        AddMessage("Pending changes reverted", MessageType.Info);
    }

    private async Task ExecuteQueryAsync(bool useSelection)
    {
        var sql = useSelection && !string.IsNullOrWhiteSpace(SelectedSqlText) ? SelectedSqlText : SqlText;
        if (string.IsNullOrWhiteSpace(sql))
        {
            return;
        }

        if (NeedsConfirmation(sql) && !_dialogService.Confirm("This query can change or delete data. Execute it anyway?"))
        {
            AddMessage("Query cancelled by user", MessageType.Warning);
            return;
        }

        _queryCancellation = new CancellationTokenSource();
        RaiseCanExecuteChanged();
        StatusText = "Query running";

        try
        {
            var result = await _queryService.ExecuteAsync(sql, _queryCancellation.Token);
            QueryResultData = result.Data.DefaultView;
            AddMessage($"Query completed. Rows affected: {result.RowsAffected}. Time: {result.ExecutionTime.TotalMilliseconds:0} ms", MessageType.Success);
            StatusText = "Query completed";

            if (SelectedTable is not null)
            {
                await LoadSelectedTableDataAsync();
                await RefreshSchemaAsync();
            }
        }
        catch (OperationCanceledException)
        {
            AddMessage("Query execution cancelled", MessageType.Warning);
            StatusText = "Query cancelled";
        }
        catch (Exception exception)
        {
            AddError(exception, "Query failed");
            StatusText = "Query failed";
        }
        finally
        {
            _queryCancellation.Dispose();
            _queryCancellation = null;
            RaiseCanExecuteChanged();
        }
    }

    private void StopQuery()
    {
        _queryCancellation?.Cancel();
    }

    private async Task ExportCsvAsync()
    {
        var path = _dialogService.SaveCsvFile();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            var queryResultTable = QueryResultData?.Table;
            var source = queryResultTable is { Rows.Count: > 0 } ? queryResultTable : CurrentTableData?.Table;
            if (source is null)
            {
                AddMessage("There is no data to export", MessageType.Warning);
                return;
            }

            StatusText = "Exporting CSV";
            await _csvService.ExportDataTableAsync(source, path);
            AddMessage($"CSV exported: {path}", MessageType.Success);
            StatusText = "CSV exported";
        }
        catch (Exception exception)
        {
            AddError(exception, "CSV export failed");
            StatusText = "Error";
        }
    }

    private void SelectExplorerObject(object? selected)
    {
        if (selected is ExplorerNode { Value: TableModel table })
        {
            SelectedTable = table;
        }
    }

    private void AddMessage(string message, MessageType type, string details = "")
    {
        Messages.Add(new OperationMessage
        {
            Time = DateTime.Now,
            Message = message,
            Type = type,
            Details = details
        });
    }

    private void AddError(Exception exception, string context)
    {
        Messages.Add(ErrorHandler.ToMessage(exception, context));
        StatusText = exception.Message;
    }

    private bool CanEditTable()
    {
        return IsDatabaseOpened && SelectedTable is not null && CurrentTableData is not null;
    }

    private bool CanExecuteSql()
    {
        return IsDatabaseOpened && !string.IsNullOrWhiteSpace(SqlText);
    }

    private static bool NeedsConfirmation(string sql)
    {
        var normalized = Regex.Replace(sql, @"\s+", " ").Trim();
        if (Regex.IsMatch(normalized, @"\bDROP\s+TABLE\b", RegexOptions.IgnoreCase))
        {
            return true;
        }

        if (Regex.IsMatch(normalized, @"\bDELETE\s+FROM\b", RegexOptions.IgnoreCase)
            && !Regex.IsMatch(normalized, @"\bWHERE\b", RegexOptions.IgnoreCase))
        {
            return true;
        }

        return Regex.IsMatch(normalized, @"\bUPDATE\b", RegexOptions.IgnoreCase)
               && !Regex.IsMatch(normalized, @"\bWHERE\b", RegexOptions.IgnoreCase);
    }

    private void RaiseCanExecuteChanged()
    {
        foreach (var command in _commands)
        {
            switch (command)
            {
                case RelayCommand relay:
                    relay.RaiseCanExecuteChanged();
                    break;
                case AsyncRelayCommand async:
                    async.RaiseCanExecuteChanged();
                    break;
            }
        }
    }
}
