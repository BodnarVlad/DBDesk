namespace DBDesk.Models;

public sealed class DatabaseViewModel
{
    public string Name { get; set; } = string.Empty;
    public string Schema { get; set; } = string.Empty;
    public string CreateSql { get; set; } = string.Empty;
    public string FullName => string.IsNullOrWhiteSpace(Schema) ? Name : $"{Schema}.{Name}";
}
