namespace StickyNotes.Infrastructure.Data;

public sealed class SqliteDatabaseException(int errorCode, string message) : Exception(message)
{
    public int ErrorCode { get; } = errorCode;
}
