using System.Windows;
using DBDesk.Services;
using DBDesk.ViewModels;

namespace DBDesk;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();

        var databaseService = new SqliteDatabaseService();
        var schemaService = new SqliteSchemaService(databaseService);
        var queryService = new SqliteQueryService(databaseService);
        var csvService = new CsvService();
        var dialogService = new DialogService();

        _viewModel = new MainViewModel(
            databaseService,
            schemaService,
            queryService,
            csvService,
            dialogService);

        DataContext = _viewModel;
    }

    private void DatabaseExplorerTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        // TreeView.SelectedItem is read-only for binding, so this small UI bridge stays here.
        _viewModel.SelectedExplorerObject = e.NewValue;
    }

    private void SqlEditor_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.TextBox textBox)
        {
            _viewModel.SelectedSqlText = textBox.SelectedText;
        }
    }

}
