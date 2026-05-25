using System.IO;
using System.Windows;
using Microsoft.Win32;
using WpfMessageBox = System.Windows.MessageBox;
using WpfOpenFileDialog = Microsoft.Win32.OpenFileDialog;
using WpfSaveFileDialog = Microsoft.Win32.SaveFileDialog;

namespace DBDesk.Services;

public sealed class DialogService : IDialogService
{
    public string? OpenDatabaseFile()
    {
        var dialog = new WpfOpenFileDialog
        {
            Title = "Open SQLite database",
            Filter = "SQLite database (*.sqlite;*.sqlite3;*.db)|*.sqlite;*.sqlite3;*.db|All files (*.*)|*.*"
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? SaveCsvFile()
    {
        var dialog = new WpfSaveFileDialog
        {
            Title = "Export CSV",
            Filter = "CSV files (*.csv)|*.csv",
            DefaultExt = ".csv"
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public bool Confirm(string message)
    {
        return WpfMessageBox.Show(message, "DBDesk", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
    }

    public void ShowError(string message)
    {
        WpfMessageBox.Show(message, "DBDesk", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    public void ShowInfo(string message)
    {
        WpfMessageBox.Show(message, "DBDesk", MessageBoxButton.OK, MessageBoxImage.Information);
    }

}
