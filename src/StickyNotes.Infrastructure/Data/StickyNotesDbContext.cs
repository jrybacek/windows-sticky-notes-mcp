using Microsoft.Data.Sqlite;
using StickyNotes.Core.Entities;

namespace StickyNotes.Infrastructure.Data;

internal sealed class StickyNotesDbContext : IDisposable
{
    private const string NoteColumns = """
        SELECT Id, Text, UpdatedAt, CreatedAt, IsFutureNote, IsOpen, Theme, RemoteId, ParentId
        FROM Note WHERE DeletedAt IS NULL
        """;

    private readonly SqliteConnection _connection;

    public StickyNotesDbContext(string path, SqliteOpenMode mode)
    {
        _connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Pooling = false
        }.ToString());
        _connection.Open();
    }

    private SqliteTransaction? Transaction { get; set; }

    public void Dispose()
    {
        Transaction?.Dispose();
        _connection.Dispose();
    }

    public void Begin()
    {
        Transaction = _connection.BeginTransaction(deferred: false);
    }

    public void Commit()
    {
        Transaction?.Commit();
    }

    public List<Note> ReadNotes(CancellationToken cancellationToken)
    {
        using var command = Command(NoteColumns + " AND Text IS NOT NULL");
        using var reader = command.ExecuteReader();
        var notes = new List<Note>();
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            notes.Add(ReadNote(reader));
        }

        return notes;
    }

    public Note? FindNote(Guid id)
    {
        using var command = Command(NoteColumns + " AND Id = $id", ("$id", id.ToString()));
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadNote(reader) : null;
    }

    public Guid? ReadUserId()
    {
        using var command = Command("SELECT Id FROM User LIMIT 1");
        using var reader = command.ExecuteReader();
        return reader.Read() ? reader.GetGuid(0) : null;
    }

    public SyncState? ReadSyncState()
    {
        using var command = Command("SELECT Id, DeltaToken, OutboundQueueJson FROM SyncState LIMIT 1");
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new SyncState
            {
                Id = reader.GetGuid(0),
                DeltaToken = Text(reader, 1),
                OutboundQueueJson = Text(reader, 2)
            }
            : null;
    }

    public List<string> ReadPictures(Guid id)
    {
        using var command = Command("SELECT Id, LocalFileRelativePath FROM Media WHERE ParentId = $id",
            ("$id", id.ToString()));
        using var reader = command.ExecuteReader();
        var pictures = new List<string>();
        while (reader.Read())
        {
            _ = reader.GetGuid(0);
            if (!reader.IsDBNull(1))
            {
                pictures.Add(reader.GetString(1));
            }
        }

        return pictures;
    }

    public void Insert(Note note)
    {
        using var command = Command("""
            INSERT INTO Note (Id, Text, CreatedAt, UpdatedAt, ParentId, Theme, IsOpen, IsFutureNote, RemoteId, DeletedAt)
            VALUES ($id, $text, $created, $updated, $parent, $theme, $open, $future, NULL, NULL)
            """, ("$id", note.Id.ToString()), ("$text", note.Text), ("$created", note.CreatedAt?.UtcTicks),
            ("$updated", note.UpdatedAt?.UtcTicks), ("$parent", note.ParentId?.ToString()), ("$theme", note.Theme),
            ("$open", note.IsOpen), ("$future", note.IsFutureNote));
        SaveOne(command);
    }

    public void Update(Note note)
    {
        using var command = Command("UPDATE Note SET Text = $text, UpdatedAt = $updated WHERE Id = $id",
            ("$text", note.Text), ("$updated", note.UpdatedAt?.UtcTicks), ("$id", note.Id.ToString()));
        SaveOne(command);
    }

    public void Delete(Guid id)
    {
        using var media = Command("DELETE FROM Media WHERE ParentId = $id", ("$id", id.ToString()));
        media.ExecuteNonQuery();
        using var command = Command("DELETE FROM Note WHERE Id = $id", ("$id", id.ToString()));
        SaveOne(command);
    }

    public void UpdateQueue(SyncState state)
    {
        using var command = Command("UPDATE SyncState SET OutboundQueueJson = $queue WHERE Id = $id",
            ("$queue", state.OutboundQueueJson), ("$id", state.Id.ToString()));
        SaveOne(command);
    }

    private static void SaveOne(SqliteCommand command)
    {
        if (command.ExecuteNonQuery() != 1)
        {
            throw new InvalidDataException();
        }
    }

    private SqliteCommand Command(string sql, params (string Name, object? Value)[] parameters)
    {
        var command = _connection.CreateCommand();
        command.Transaction = Transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }

    private static Note ReadNote(SqliteDataReader reader)
    {
        return new Note
        {
            Id = reader.GetGuid(0),
            Text = Text(reader, 1),
            UpdatedAt = Time(reader, 2),
            CreatedAt = Time(reader, 3),
            IsFutureNote = reader.IsDBNull(4) ? null : reader.GetBoolean(4),
            IsOpen = reader.IsDBNull(5) ? null : reader.GetBoolean(5),
            Theme = Text(reader, 6),
            RemoteId = Text(reader, 7),
            ParentId = reader.IsDBNull(8) ? null : reader.GetGuid(8)
        };
    }

    private static string? Text(SqliteDataReader reader, int column)
    {
        return reader.IsDBNull(column) ? null : reader.GetString(column);
    }

    private static DateTimeOffset? Time(SqliteDataReader reader, int column)
    {
        var ticks = reader.IsDBNull(column) ? 0 : reader.GetInt64(column);
        return ticks > 0 && ticks <= DateTimeOffset.MaxValue.Ticks ? new DateTimeOffset(ticks, TimeSpan.Zero) : null;
    }
}
