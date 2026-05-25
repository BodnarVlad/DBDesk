using DBDesk.Models;

namespace DBDesk.Helpers;

public static class ErrorHandler
{
    public static OperationMessage ToMessage(Exception exception, string context)
    {
        return new OperationMessage
        {
            Time = DateTime.Now,
            Message = $"{context}: {exception.Message}",
            Type = MessageType.Error,
            Details = exception.ToString()
        };
    }
}
