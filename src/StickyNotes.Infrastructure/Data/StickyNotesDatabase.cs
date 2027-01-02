using Microsoft.Data.Sqlite;
using SQLitePCL;
using StickyNotes.Core.Entities;
using System.Data.Common;

namespace StickyNotes.Infrastructure.Data;

internal sealed class StickyNotesDatabase : IAsyncDisposable
{
    private const string NoteQuery =
        "SELECT Id, CreatedAt, UpdatedAt, DeletedAt, IsFutureNote, IsOpen, ParentId, RemoteId, Text, Theme FROM Note";

    private readonly SqliteConnection _connection;
    private readonly List<Media> _removedMediaList = new();
    private readonly List<SqliteCommand> _waitingCommandList = new();

    static StickyNotesDatabase()
    {
        raw.SetProvider(new SQLite3Provider_winsqlite3());
    }

    private StickyNotesDatabase(SqliteConnection connection)
    {
        _connection = connection;
    }

    public IReadOnlyList<Media> RemovedMediaList => _removedMediaList;

    public void AddNote(Note note)
    {
        AddWaitingCommand(
            """
            INSERT INTO Note (Id, CreatedAt, UpdatedAt, DeletedAt, IsFutureNote, IsOpen, ParentId, RemoteId, Text, Theme)
            VALUES ($id, $createdAt, $updatedAt, $deletedAt, $isFutureNote, $isOpen, $parentId, $remoteId, $text, $theme)
            """,
            ("$id", note.Id.ToString()),
            ("$createdAt", TicksConverter.ToTicks(note.CreatedAt)),
            ("$updatedAt", TicksConverter.ToTicks(note.UpdatedAt)),
            ("$deletedAt", TicksConverter.ToTicks(note.DeletedAt)),
            ("$isFutureNote", note.IsFutureNote),
            ("$isOpen", note.IsOpen),
            ("$parentId", note.ParentId?.ToString()),
            ("$remoteId", note.RemoteId),
            ("$text", note.Text),
            ("$theme", note.Theme));
    }

    public async Task<DbTransaction> BeginTransactionAsync()
    {
        return await _connection.BeginTransactionAsync(CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var command in _waitingCommandList)
        {
            await command.DisposeAsync();
        }

        await _connection.DisposeAsync();
    }

    public async Task<Note?> FindNoteAsync(Guid id)
    {
        var noteList = await ReadAsync(
            $"{NoteQuery} WHERE Id = $id AND DeletedAt IS NULL LIMIT 1",
            ReadNote,
            CancellationToken.None,
            ("$id", id.ToString()));
        return noteList.SingleOrDefault();
    }

    public async Task<SyncState?> FindSyncStateAsync()
    {
        var syncStateList = await ReadAsync(
            "SELECT Id, DeltaToken, OutboundQueueJson FROM SyncState LIMIT 1",
            r => new SyncState
            {
                Id = Guid.Parse(r.GetString(0)),
                DeltaToken = GetText(r, 1),
                OutboundQueueJson = GetText(r, 2)
            },
            CancellationToken.None);
        return syncStateList.SingleOrDefault();
    }

    public async Task<User?> FindUserAsync()
    {
        var userList = await ReadAsync(
            "SELECT Id FROM User LIMIT 1",
            r => new User { Id = Guid.Parse(r.GetString(0)) },
            CancellationToken.None);
        return userList.SingleOrDefault();
    }

    public Task<List<Media>> GetMediaListAsync(Guid noteId)
    {
        return ReadAsync(
            "SELECT Id, LocalFileRelativePath, ParentId FROM Media WHERE ParentId = $noteId",
            r => new Media
            {
                Id = Guid.Parse(r.GetString(0)),
                LocalFileRelativePath = GetText(r, 1),
                ParentId = GetId(r, 2)
            },
            CancellationToken.None,
            ("$noteId", noteId.ToString()));
    }

    public Task<List<Note>> GetNoteListAsync(CancellationToken cancellationToken)
    {
        return ReadAsync($"{NoteQuery} WHERE DeletedAt IS NULL AND Text IS NOT NULL", ReadNote, cancellationToken);
    }

    public static Task<StickyNotesDatabase> OpenReadOnlyAsync(string databaseFilePath)
    {
        return OpenAsync(databaseFilePath, SqliteOpenMode.ReadOnly);
    }

    public static Task<StickyNotesDatabase> OpenReadWriteAsync(string databaseFilePath)
    {
        return OpenAsync(databaseFilePath, SqliteOpenMode.ReadWrite);
    }

    public void RemoveMedia(Media media)
    {
        _removedMediaList.Add(media);
        AddWaitingCommand("DELETE FROM Media WHERE Id = $id", ("$id", media.Id.ToString()));
    }

    public void RemoveNote(Note note)
    {
        AddWaitingCommand("DELETE FROM Note WHERE Id = $id", ("$id", note.Id.ToString()));
    }

    public async Task SaveChangesAsync()
    {
        foreach (var command in _waitingCommandList)
        {
            await command.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    public void UpdateNoteText(Note note)
    {
        AddWaitingCommand(
            "UPDATE Note SET Text = $text, UpdatedAt = $updatedAt WHERE Id = $id",
            ("$text", note.Text),
            ("$updatedAt", TicksConverter.ToTicks(note.UpdatedAt)),
            ("$id", note.Id.ToString()));
    }

    public void UpdateOutboundQueue(SyncState syncState)
    {
        AddWaitingCommand(
            "UPDATE SyncState SET OutboundQueueJson = $outboundQueueJson WHERE Id = $id",
            ("$outboundQueueJson", syncState.OutboundQueueJson),
            ("$id", syncState.Id.ToString()));
    }

    private void AddWaitingCommand(string sql, params (string Name, object? Value)[] parameterList)
    {
        _waitingCommandList.Add(CreateCommand(sql, parameterList));
    }

    private SqliteCommand CreateCommand(string sql, (string Name, object? Value)[] parameterList)
    {
        var command = _connection.CreateCommand();
        command.CommandText = sql;

        foreach (var (name, value) in parameterList)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }

    private static Guid? GetId(SqliteDataReader reader, int column)
    {
        return GetText(reader, column) is { } id ? Guid.Parse(id) : null;
    }

    private static string? GetText(SqliteDataReader reader, int column)
    {
        return reader.IsDBNull(column) ? null : reader.GetString(column);
    }

    private static DateTimeOffset? GetTime(SqliteDataReader reader, int column)
    {
        return reader.IsDBNull(column) ? null : TicksConverter.ToDateTimeOffset(reader.GetInt64(column));
    }

    private static bool? GetYesOrNo(SqliteDataReader reader, int column)
    {
        return reader.IsDBNull(column) ? null : reader.GetBoolean(column);
    }

    private static async Task<StickyNotesDatabase> OpenAsync(string databaseFilePath, SqliteOpenMode mode)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databaseFilePath,
            ForeignKeys = true,
            Mode = mode,
            Pooling = false
        }.ToString();
        var database = new StickyNotesDatabase(new SqliteConnection(connectionString));

        try
        {
            await database._connection.OpenAsync(CancellationToken.None);
            return database;
        }
        catch
        {
            await database.DisposeAsync();
            throw;
        }
    }

    private async Task<List<T>> ReadAsync<T>(
        string sql,
        Func<SqliteDataReader, T> readRow,
        CancellationToken cancellationToken,
        params (string Name, object? Value)[] parameterList)
    {
        await using var command = CreateCommand(sql, parameterList);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rowList = new List<T>();

        while (await reader.ReadAsync(cancellationToken))
        {
            rowList.Add(readRow(reader));
        }

        return rowList;
    }

    private static Note ReadNote(SqliteDataReader reader)
    {
        return new Note
        {
            Id = Guid.Parse(reader.GetString(0)),
            CreatedAt = GetTime(reader, 1),
            UpdatedAt = GetTime(reader, 2),
            DeletedAt = GetTime(reader, 3),
            IsFutureNote = GetYesOrNo(reader, 4),
            IsOpen = GetYesOrNo(reader, 5),
            ParentId = GetId(reader, 6),
            RemoteId = GetText(reader, 7),
            Text = GetText(reader, 8),
            Theme = GetText(reader, 9)
        };
    }
}