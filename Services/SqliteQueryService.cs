using System.Data;
using System.Diagnostics;
using DBDesk.Helpers;
using DBDesk.Models;
using Microsoft.Data.Sqlite;

namespace DBDesk.Services;

public sealed class SqliteQueryService : IQueryService
{
    private readonly IDatabaseService _databaseService;

    public SqliteQueryService(IDatabaseService databaseService)
    {
        _databaseService = databaseService;
    }

    public async Task<QueryResult> ExecuteAsync(string sql, CancellationToken token)
    {
        var stopwatch = Stopwatch.StartNew();
        await using var command = GetConnection().CreateCommand();
        command.CommandText = sql;

        await using var reader = await command.ExecuteReaderAsync(token);
        var result = new QueryResult();
        if (reader.FieldCount > 0)
        {
            result.Data.Load(reader);
        }

        result.RowsAffected = reader.RecordsAffected;
        result.ExecutionTime = stopwatch.Elapsed;
        return result;
    }

    public async Task<DataTable> LoadTableDataAsync(string tableName, int page, int pageSize)
    {
        var table = new DataTable(tableName) { Locale = System.Globalization.CultureInfo.InvariantCulture };
        var offset = Math.Max(0, page - 1) * pageSize;

        await using var command = GetConnection().CreateCommand();
        command.CommandText = $"SELECT * FROM {SqlTypeHelper.QuoteIdentifier(tableName)} LIMIT $limit OFFSET $offset;";
        command.Parameters.AddWithValue("$limit", pageSize);
        command.Parameters.AddWithValue("$offset", offset);

        await using var reader = await command.ExecuteReaderAsync();
        table.Load(reader);
        PrepareForEditing(table);
        table.AcceptChanges();
        return table;
    }

    public async Task<int> ApplyChangesAsync(DataTable table, string tableName)
    {
        var primaryKeys = await LoadPrimaryKeysAsync(tableName);
        if (primaryKeys.Count == 0 && table.Columns.Contains("id"))
        {
            primaryKeys.Add("id");
        }

        if (primaryKeys.Count == 0)
        {
            throw new InvalidOperationException("Table must have a primary key or an 'id' column to save edits.");
        }

        var affected = 0;
        await using var transaction = await GetConnection().BeginTransactionAsync();
        try
        {
            foreach (DataRow row in table.Rows)
            {
                affected += row.RowState switch
                {
                    DataRowState.Added => await InsertRowAsync(tableName, table, row, transaction),
                    DataRowState.Modified => await UpdateRowAsync(tableName, table, row, primaryKeys, transaction),
                    DataRowState.Deleted => await DeleteRowAsync(tableName, row, primaryKeys, transaction),
                    _ => 0
                };
            }

            await transaction.CommitAsync();
            table.AcceptChanges();
            return affected;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private async Task<List<string>> LoadPrimaryKeysAsync(string tableName)
    {
        var keys = new List<(int Position, string Name)>();
        await using var command = GetConnection().CreateCommand();
        command.CommandText = $"PRAGMA table_info({SqlTypeHelper.QuoteIdentifier(tableName)});";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var pkPosition = reader.GetInt32(5);
            if (pkPosition > 0)
            {
                keys.Add((pkPosition, reader.GetString(1)));
            }
        }

        return keys.OrderBy(key => key.Position).Select(key => key.Name).ToList();
    }

    private async Task<int> InsertRowAsync(string tableName, DataTable table, DataRow row, System.Data.Common.DbTransaction transaction)
    {
        // Empty values are skipped so SQLite can use AUTOINCREMENT and DEFAULT values.
        var columns = table.Columns.Cast<DataColumn>()
            .Where(column => row[column] is not DBNull)
            .ToList();

        await using var command = GetConnection().CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;

        if (columns.Count == 0)
        {
            command.CommandText = $"INSERT INTO {SqlTypeHelper.QuoteIdentifier(tableName)} DEFAULT VALUES;";
            return await command.ExecuteNonQueryAsync();
        }

        var columnList = string.Join(", ", columns.Select(column => SqlTypeHelper.QuoteIdentifier(column.ColumnName)));
        var parameterList = string.Join(", ", columns.Select(column => $"${column.ColumnName}"));
        command.CommandText = $"INSERT INTO {SqlTypeHelper.QuoteIdentifier(tableName)} ({columnList}) VALUES ({parameterList});";
        foreach (var column in columns)
        {
            command.Parameters.AddWithValue($"${column.ColumnName}", row[column] ?? DBNull.Value);
        }

        return await command.ExecuteNonQueryAsync();
    }

    private async Task<int> UpdateRowAsync(string tableName, DataTable table, DataRow row, List<string> primaryKeys, System.Data.Common.DbTransaction transaction)
    {
        var setColumns = table.Columns.Cast<DataColumn>()
            .Where(column => !primaryKeys.Contains(column.ColumnName, StringComparer.OrdinalIgnoreCase))
            .ToList();
        var setClause = string.Join(", ", setColumns.Select(column => $"{SqlTypeHelper.QuoteIdentifier(column.ColumnName)} = $set_{column.ColumnName}"));
        var whereClause = string.Join(" AND ", primaryKeys.Select(key => $"{SqlTypeHelper.QuoteIdentifier(key)} = $pk_{key}"));

        await using var command = GetConnection().CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = $"UPDATE {SqlTypeHelper.QuoteIdentifier(tableName)} SET {setClause} WHERE {whereClause};";
        foreach (var column in setColumns)
        {
            command.Parameters.AddWithValue($"$set_{column.ColumnName}", row[column] ?? DBNull.Value);
        }

        foreach (var key in primaryKeys)
        {
            command.Parameters.AddWithValue($"$pk_{key}", row[key, DataRowVersion.Original] ?? DBNull.Value);
        }

        return await command.ExecuteNonQueryAsync();
    }

    private async Task<int> DeleteRowAsync(string tableName, DataRow row, List<string> primaryKeys, System.Data.Common.DbTransaction transaction)
    {
        var whereClause = string.Join(" AND ", primaryKeys.Select(key => $"{SqlTypeHelper.QuoteIdentifier(key)} = $pk_{key}"));
        await using var command = GetConnection().CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = $"DELETE FROM {SqlTypeHelper.QuoteIdentifier(tableName)} WHERE {whereClause};";

        foreach (var key in primaryKeys)
        {
            command.Parameters.AddWithValue($"$pk_{key}", row[key, DataRowVersion.Original] ?? DBNull.Value);
        }

        return await command.ExecuteNonQueryAsync();
    }

    private SqliteConnection GetConnection()
    {
        return (SqliteConnection)_databaseService.GetConnection();
    }

    private static void PrepareForEditing(DataTable table)
    {
        // DataTable copies some SQLite constraints. For the UI we relax them, so a user can
        // create a new row first and fill required fields before pressing Apply.
        table.Constraints.Clear();

        foreach (DataColumn column in table.Columns)
        {
            column.AllowDBNull = true;
            column.Unique = false;
            column.AutoIncrement = false;
            column.ReadOnly = false;
        }
    }
}
