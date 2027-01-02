using System.Runtime.InteropServices;
using System.Text;

namespace StickyNotes.Infrastructure.Data;

internal sealed class SqliteDatabase : IDisposable
{
    private const int DefaultBusyTimeoutMs = 30_000;

    private nint _handle;

    private SqliteDatabase(nint handle)
    {
        _handle = handle;
    }

    public void Dispose()
    {
        if (_handle != 0)
        {
            _ = NativeSqlite.Close(_handle);
            _handle = 0;
        }
    }

    public static SqliteDatabase OpenReadOnly(string databaseFilePath)
    {
        return Open(databaseFilePath, NativeSqlite.SqliteOpenReadOnly);
    }

    public static SqliteDatabase OpenReadWrite(string databaseFilePath)
    {
        return Open(databaseFilePath, NativeSqlite.SqliteOpenReadWrite);
    }

    public void ExecuteNonQuery(string sql)
    {
        using var statement = Prepare(sql);
        statement.ExecuteNonQuery();
    }

    public SqliteStatement Prepare(string sql)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        var result = NativeSqlite.Prepare(_handle, sql, -1, out var statement, out _);

        if (result != NativeSqlite.SqliteOk)
        {
            throw CreateException(_handle, result);
        }

        return new SqliteStatement(_handle, statement);
    }

    internal static SqliteDatabaseException CreateException(nint databaseHandle, int errorCode)
    {
        var message = databaseHandle != 0
            ? Marshal.PtrToStringUTF8(NativeSqlite.Errmsg(databaseHandle))
            : null;
        return new SqliteDatabaseException(errorCode, message ?? $"SQLite error {errorCode}.");
    }

    private static SqliteDatabase Open(string databaseFilePath, int flags)
    {
        var result = NativeSqlite.Open(databaseFilePath, out var handle, flags, 0);

        if (result != NativeSqlite.SqliteOk)
        {
            var exception = CreateException(handle, result);

            if (handle != 0)
            {
                _ = NativeSqlite.Close(handle);
            }

            throw exception;
        }

        _ = NativeSqlite.BusyTimeout(handle, DefaultBusyTimeoutMs);
        var database = new SqliteDatabase(handle);

        try
        {
            database.ExecuteNonQuery("PRAGMA foreign_keys = ON");
            return database;
        }
        catch
        {
            database.Dispose();
            throw;
        }
    }
}

internal sealed class SqliteStatement(nint databaseHandle, nint statementHandle) : IDisposable
{
    private static readonly byte[] EmptyUtf8Buffer = { 0 };

    private nint _handle = statementHandle;

    public void BindBool(int index, bool? value)
    {
        long? numericValue = value switch
        {
            true => 1L,
            false => 0L,
            null => null
        };
        BindInt64(index, numericValue);
    }

    public void BindDateTimeOffset(int index, DateTimeOffset? value)
    {
        BindInt64(index, TicksConverter.ToTicks(value));
    }

    public void BindGuid(int index, Guid? value)
    {
        BindText(index, value?.ToString());
    }

    public void BindInt64(int index, long? value)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        var result = value is null
            ? NativeSqlite.BindNull(_handle, index)
            : NativeSqlite.BindInt64(_handle, index, value.Value);

        if (result != NativeSqlite.SqliteOk)
        {
            throw SqliteDatabase.CreateException(databaseHandle, result);
        }
    }

    public void BindText(int index, string? value)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);

        if (value is null)
        {
            var nullResult = NativeSqlite.BindNull(_handle, index);

            if (nullResult != NativeSqlite.SqliteOk)
            {
                throw SqliteDatabase.CreateException(databaseHandle, nullResult);
            }

            return;
        }

        var bytes = Encoding.UTF8.GetBytes(value);
        var span = bytes.Length == 0 ? EmptyUtf8Buffer : bytes;
        var result = NativeSqlite.BindText(_handle, index, span, bytes.Length, NativeSqlite.SqliteTransient);

        if (result != NativeSqlite.SqliteOk)
        {
            throw SqliteDatabase.CreateException(databaseHandle, result);
        }
    }

    public void Dispose()
    {
        if (_handle != 0)
        {
            _ = NativeSqlite.Finalize(_handle);
            _handle = 0;
        }
    }

    public void ExecuteNonQuery()
    {
        var hasRow = Step();

        while (hasRow)
        {
            hasRow = Step();
        }
    }

    public bool? GetBool(int column)
    {
        var value = GetInt64(column);
        return value is null ? null : value.Value != 0;
    }

    public DateTimeOffset? GetDateTimeOffset(int column)
    {
        return TicksConverter.ToDateTimeOffset(GetInt64(column));
    }

    public Guid GetGuid(int column)
    {
        var text = GetString(column);

        if (text is null)
        {
            throw new FormatException("Database GUID column was null.");
        }

        return Guid.Parse(text);
    }

    public long? GetInt64(int column)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);

        if (NativeSqlite.ColumnType(_handle, column) == NativeSqlite.SqliteNull)
        {
            return null;
        }

        return NativeSqlite.ColumnInt64(_handle, column);
    }

    public Guid? GetNullableGuid(int column)
    {
        var text = GetString(column);
        return text is null ? null : Guid.Parse(text);
    }

    public string? GetString(int column)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);

        if (NativeSqlite.ColumnType(_handle, column) == NativeSqlite.SqliteNull)
        {
            return null;
        }

        var pointer = NativeSqlite.ColumnText(_handle, column);
        var byteCount = NativeSqlite.ColumnBytes(_handle, column);

        if (pointer == 0 || byteCount == 0)
        {
            return string.Empty;
        }

        return Marshal.PtrToStringUTF8(pointer, byteCount);
    }

    public bool Step()
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        var result = NativeSqlite.Step(_handle);

        if (result == NativeSqlite.SqliteRow)
        {
            return true;
        }

        if (result == NativeSqlite.SqliteDone)
        {
            return false;
        }

        throw SqliteDatabase.CreateException(databaseHandle, result);
    }
}
