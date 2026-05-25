using System.Collections.ObjectModel;
using System.IO;
using DBDesk.Helpers;
using DBDesk.Models;
using Microsoft.Data.Sqlite;

namespace DBDesk.Services;

public sealed class SqliteSchemaService : ISchemaService
{
    private readonly IDatabaseService _databaseService;

    public SqliteSchemaService(IDatabaseService databaseService)
    {
        _databaseService = databaseService;
    }

    public async Task<DatabaseModel> LoadSchemaAsync()
    {
        var database = new DatabaseModel
        {
            Name = Path.GetFileNameWithoutExtension(_databaseService.DatabasePath),
            Path = _databaseService.DatabasePath
        };
        var objects = new List<(string Name, string Type, string Sql)>();

        await using var command = GetConnection().CreateCommand();
        command.CommandText = """
            SELECT name, type, sql
            FROM sqlite_master
            WHERE type IN ('table', 'view')
              AND name NOT LIKE 'sqlite_%'
            ORDER BY type, name;
            """;

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            objects.Add((
                reader.GetString(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? string.Empty : reader.GetString(2)));
        }

        // First collect object names, then load details. This avoids running another command
        // while the sqlite_master reader is still open on the same connection.
        foreach (var (name, type, sql) in objects)
        {
            if (type == "table")
            {
                var table = await LoadTableSchemaAsync(name);
                table.CreateSql = sql;
                database.Tables.Add(table);
            }
            else
            {
                database.Views.Add(new DatabaseViewModel
                {
                    Name = name,
                    Schema = string.Empty,
                    CreateSql = sql
                });
            }
        }

        return database;
    }

    public async Task<TableModel> LoadTableSchemaAsync(string tableName)
    {
        var table = new TableModel
        {
            Name = tableName,
            Schema = string.Empty,
            Columns = await LoadColumnsAsync(tableName),
            Indexes = await LoadIndexesAsync(tableName),
            Keys = await LoadKeysAsync(tableName),
            RowsCount = await GetRowsCountAsync(tableName),
            CreateSql = await GetCreateSqlAsync(tableName)
        };

        return table;
    }

    public async Task<int> GetRowsCountAsync(string tableName)
    {
        await using var command = GetConnection().CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {SqlTypeHelper.QuoteIdentifier(tableName)};";
        var value = await command.ExecuteScalarAsync();
        return Convert.ToInt32(value);
    }

    public async Task<string> GetCreateSqlAsync(string tableName)
    {
        await using var command = GetConnection().CreateCommand();
        command.CommandText = "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = $name;";
        command.Parameters.AddWithValue("$name", tableName);
        return Convert.ToString(await command.ExecuteScalarAsync()) ?? string.Empty;
    }

    private async Task<ObservableCollection<ColumnModel>> LoadColumnsAsync(string tableName)
    {
        var columns = new ObservableCollection<ColumnModel>();
        await using var command = GetConnection().CreateCommand();
        command.CommandText = $"PRAGMA table_info({SqlTypeHelper.QuoteIdentifier(tableName)});";

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            columns.Add(new ColumnModel
            {
                OrdinalPosition = reader.GetInt32(0),
                Name = reader.GetString(1),
                DataType = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                IsNullable = reader.GetInt32(3) == 0,
                DefaultValue = reader.IsDBNull(4) ? string.Empty : Convert.ToString(reader.GetValue(4)) ?? string.Empty,
                IsPrimaryKey = reader.GetInt32(5) > 0
            });
        }

        await MarkForeignKeysAsync(tableName, columns);
        return columns;
    }

    private async Task MarkForeignKeysAsync(string tableName, ObservableCollection<ColumnModel> columns)
    {
        await using var command = GetConnection().CreateCommand();
        command.CommandText = $"PRAGMA foreign_key_list({SqlTypeHelper.QuoteIdentifier(tableName)});";

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var columnName = reader.GetString(3);
            var column = columns.FirstOrDefault(item => item.Name == columnName);
            if (column is not null)
            {
                column.IsForeignKey = true;
            }
        }
    }

    private async Task<ObservableCollection<IndexModel>> LoadIndexesAsync(string tableName)
    {
        var indexes = new ObservableCollection<IndexModel>();
        await using var command = GetConnection().CreateCommand();
        command.CommandText = $"PRAGMA index_list({SqlTypeHelper.QuoteIdentifier(tableName)});";

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var indexName = reader.GetString(1);
            var index = new IndexModel
            {
                Name = indexName,
                IsUnique = reader.GetInt32(2) == 1,
                Columns = await LoadIndexColumnsAsync(indexName)
            };
            indexes.Add(index);
        }

        return indexes;
    }

    private async Task<ObservableCollection<string>> LoadIndexColumnsAsync(string indexName)
    {
        var columns = new ObservableCollection<string>();
        await using var command = GetConnection().CreateCommand();
        command.CommandText = $"PRAGMA index_info({SqlTypeHelper.QuoteIdentifier(indexName)});";

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            columns.Add(reader.GetString(2));
        }

        return columns;
    }

    private async Task<ObservableCollection<KeyModel>> LoadKeysAsync(string tableName)
    {
        var keys = new ObservableCollection<KeyModel>();
        var columns = await LoadColumnsWithoutForeignKeyFlagAsync(tableName);
        foreach (var column in columns.Where(column => column.IsPrimaryKey))
        {
            keys.Add(new KeyModel
            {
                Name = $"PK_{tableName}_{column.Name}",
                Type = "Primary Key",
                ColumnName = column.Name
            });
        }

        await using var command = GetConnection().CreateCommand();
        command.CommandText = $"PRAGMA foreign_key_list({SqlTypeHelper.QuoteIdentifier(tableName)});";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            keys.Add(new KeyModel
            {
                Name = $"FK_{tableName}_{reader.GetString(3)}",
                Type = "Foreign Key",
                ColumnName = reader.GetString(3),
                ReferencedTable = reader.GetString(2),
                ReferencedColumn = reader.GetString(4)
            });
        }

        return keys;
    }

    private async Task<ObservableCollection<ColumnModel>> LoadColumnsWithoutForeignKeyFlagAsync(string tableName)
    {
        var columns = new ObservableCollection<ColumnModel>();
        await using var command = GetConnection().CreateCommand();
        command.CommandText = $"PRAGMA table_info({SqlTypeHelper.QuoteIdentifier(tableName)});";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            columns.Add(new ColumnModel
            {
                OrdinalPosition = reader.GetInt32(0),
                Name = reader.GetString(1),
                DataType = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                IsNullable = reader.GetInt32(3) == 0,
                DefaultValue = reader.IsDBNull(4) ? string.Empty : Convert.ToString(reader.GetValue(4)) ?? string.Empty,
                IsPrimaryKey = reader.GetInt32(5) > 0
            });
        }

        return columns;
    }

    private SqliteConnection GetConnection()
    {
        return (SqliteConnection)_databaseService.GetConnection();
    }
}
