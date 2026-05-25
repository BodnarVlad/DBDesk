namespace DBDesk.Services;

public interface IDialogService
{
    string? OpenDatabaseFile();
    string? SaveCsvFile();
    bool Confirm(string message);
    void ShowError(string message);
    void ShowInfo(string message);
}
