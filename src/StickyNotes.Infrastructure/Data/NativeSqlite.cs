using System.Runtime.InteropServices;

namespace StickyNotes.Infrastructure.Data;

internal static partial class NativeSqlite
{
    public const int SqliteDone = 101;
    public const int SqliteNull = 5;
    public const int SqliteOk = 0;
    public const int SqliteOpenReadOnly = 0x00000001;
    public const int SqliteOpenReadWrite = 0x00000002;
    public const int SqliteRow = 100;
    public static readonly nint SqliteTransient = -1;

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_bind_int64")]
    public static partial int BindInt64(nint statement, int index, long value);

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_bind_null")]
    public static partial int BindNull(nint statement, int index);

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_bind_text")]
    public static partial int BindText(
        nint statement,
        int index,
        ReadOnlySpan<byte> value,
        int byteCount,
        nint destructor);

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_busy_timeout")]
    public static partial int BusyTimeout(nint database, int milliseconds);

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_close_v2")]
    public static partial int Close(nint database);

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_column_bytes")]
    public static partial int ColumnBytes(nint statement, int column);

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_column_int64")]
    public static partial long ColumnInt64(nint statement, int column);

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_column_text")]
    public static partial nint ColumnText(nint statement, int column);

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_column_type")]
    public static partial int ColumnType(nint statement, int column);

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_errmsg")]
    public static partial nint Errmsg(nint database);

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_finalize")]
    public static partial int Finalize(nint statement);

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_open_v2", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int Open(string filename, out nint database, int flags, nint vfs);

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_prepare_v2", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int Prepare(nint database, string sql, int byteCount, out nint statement, out nint tail);

    [LibraryImport("winsqlite3.dll", EntryPoint = "sqlite3_step")]
    public static partial int Step(nint statement);
}
