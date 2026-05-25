namespace DBDesk.Helpers;

public static class SqlTypeHelper
{
    public static string QuoteIdentifier(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier))
        {
            throw new ArgumentException("Identifier cannot be empty.", nameof(identifier));
        }

        return $"\"{identifier.Replace("\"", "\"\"")}\"";
    }

    public static string QuoteMultipartName(string name)
    {
        return string.Join(".", name.Split('.', StringSplitOptions.RemoveEmptyEntries).Select(QuoteIdentifier));
    }

    public static string BuildTableName(string schema, string tableName)
    {
        return QuoteIdentifier(tableName);
    }
}
