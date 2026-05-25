namespace DBDesk.Models;

public sealed class OperationMessage
{
    public DateTime Time { get; set; }
    public string Message { get; set; } = string.Empty;
    public MessageType Type { get; set; }
    public string Details { get; set; } = string.Empty;

    public override string ToString()
    {
        return $"[{Time:HH:mm:ss}] {Type}: {Message}";
    }
}
