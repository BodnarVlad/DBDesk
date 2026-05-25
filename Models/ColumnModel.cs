namespace DBDesk.Models;

public sealed class ColumnModel
{
    public string Name { get; set; } = string.Empty;
    public string DataType { get; set; } = string.Empty;
    public bool IsPrimaryKey { get; set; }
    public bool IsForeignKey { get; set; }
    public bool IsNullable { get; set; }
    public bool IsNotNull => !IsNullable;
    public string DefaultValue { get; set; } = string.Empty;
    public int OrdinalPosition { get; set; }
}
