using System.Data;
using System.Data.Common;
using System.IO;
using Microsoft.Data.Sqlite;

namespace DBDesk.Services;

public sealed class SqliteDatabaseService : IDatabaseService
{
    private SqliteConnection? _connection;

    public bool IsOpened => _connection?.State == ConnectionState.Open;
    public string DatabasePath { get; private set; } = string.Empty;

    public async Task OpenAsync(string path)
    {
        await CloseAsync();

        DatabasePath = Path.GetFullPath(path);
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            ForeignKeys = true
        };

        _connection = new SqliteConnection(builder.ConnectionString);
        await _connection.OpenAsync();
    }

    public async Task CloseAsync()
    {
        if (_connection is not null)
        {
            await _connection.CloseAsync();
            await _connection.DisposeAsync();
            _connection = null;
        }

        DatabasePath = string.Empty;
    }

    public DbConnection GetConnection()
    {
        if (!IsOpened || _connection is null)
        {
            throw new InvalidOperationException("Database is not opened.");
        }

        return _connection;
    }
}
