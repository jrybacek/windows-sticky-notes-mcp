using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StickyNotes.Core.Entities;
using StickyNotes.Core.Repositories;
using StickyNotes.Core.StickyNotesApp;
using StickyNotes.Infrastructure.Configuration;
using StickyNotes.Infrastructure.Data;
using StickyNotes.Infrastructure.Formatting;
using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace StickyNotes.Infrastructure.Repositories;

public sealed class NoteRepository(
    IOptions<StickyNotesOptions> options,
    IStickyNotesAppService stickyNotesAppService,
    ILogger<NoteRepository> logger) : INoteRepository
{
    private const string BackupPrefix = "mcp-backup";

    private readonly string _databaseFileName = options.Value.DatabaseFileName;
    private readonly string _sourceDirectory = options.Value.ResolveSourceDirectory();

    public async Task<Note> CreateNoteAsync(string text, CancellationToken cancellationToken)
    {
        var note = Note.Create(NoteMarkup.FromPlainText(text));
        note.CreatedAt = DateTimeOffset.UtcNow;
        note.IsFutureNote = false;
        note.IsOpen = true;
        note.Theme = "Yellow";
        note.UpdatedAt = note.CreatedAt;

        await ChangeAsync(
            (db, beforeWrite) =>
            {
                note.ParentId = GetFirstUserId(db);
                var queueUpdate = PrepareUploadQueueUpdate(db, "create", note);
                beforeWrite(Array.Empty<string>());
                InsertNote(db, note);
                ApplyUploadQueueUpdate(db, queueUpdate);
            },
            cancellationToken);
        return ToPlainTextNote(note);
    }

    public async Task DeleteNoteAsync(Guid id, DateTimeOffset updatedAt, CancellationToken cancellationToken)
    {
        await ChangeAsync(
            (db, beforeWrite) =>
            {
                var note = GetNote(db, id);

                if (note.UpdatedAt?.UtcTicks != updatedAt.UtcTicks)
                {
                    throw new NoteOperationException(
                        "The note changed after it was read, so it wasn't deleted. Read the notes again.");
                }

                var mediaPathList = GetMediaRelativePaths(db, id);
                var queueUpdate = PrepareUploadQueueUpdate(db, "delete", note);
                beforeWrite(mediaPathList);
                DeleteMediaRows(db, id);
                DeleteNoteRow(db, id);
                ApplyUploadQueueUpdate(db, queueUpdate);
            },
            cancellationToken);
    }

    public Task<IReadOnlyList<Note>> GetNoteListAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var snapshot = new DatabaseSnapshot(logger);
        using var db = SqliteDatabase.OpenReadOnly(CopyDatabase(snapshot));
        using var statement = db.Prepare(
            "SELECT Id, CreatedAt, UpdatedAt, DeletedAt, IsFutureNote, IsOpen, ParentId, RemoteId, Text, Theme " +
            "FROM Note WHERE DeletedAt IS NULL AND Text IS NOT NULL");
        var noteList = new List<Note>();

        while (statement.Step())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var note = ReadNote(statement);
            note.Text = NoteMarkup.ToPlainText(note.Text);
            noteList.Add(note);
        }

        logger.LogInformation("Read {Count} active sticky note(s).", noteList.Count);
        return Task.FromResult<IReadOnlyList<Note>>(noteList);
    }

    public async Task<Note> UpdateNoteAsync(
        Guid id,
        string? oldText,
        string newText,
        CancellationToken cancellationToken)
    {
        Note? updatedNote = null;

        await ChangeAsync(
            (db, beforeWrite) =>
            {
                var note = GetNote(db, id);
                note.Text = EditText(note.Text, oldText, newText);
                note.UpdatedAt = DateTimeOffset.UtcNow;
                var queueUpdate = PrepareUploadQueueUpdate(db, "update", note);
                beforeWrite(Array.Empty<string>());
                UpdateNoteRow(db, note);
                ApplyUploadQueueUpdate(db, queueUpdate);
                updatedNote = note;
            },
            cancellationToken);
        return ToPlainTextNote(updatedNote!);
    }

    private static void ApplyUploadQueueUpdate(SqliteDatabase db, UploadQueueUpdate? update)
    {
        if (update is null)
        {
            return;
        }

        using var statement = db.Prepare("UPDATE SyncState SET OutboundQueueJson = ?1 WHERE Id = ?2");
        statement.BindText(1, update.QueueJson);
        statement.BindText(2, update.SyncStateId);
        statement.ExecuteNonQuery();
    }

    private static string BuildUpdatedQueueJson(
        string? queueJson,
        string type,
        string localNoteId,
        string? remoteNoteId)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStartArray();
        var hasPendingNoteChange = WriteExistingQueueItems(writer, queueJson, type, localNoteId);

        if (type == "delete")
        {
            if (!string.IsNullOrEmpty(remoteNoteId))
            {
                WriteUploadEntry(writer, type, localNoteId, remoteNoteId);
            }
        }
        else if (!hasPendingNoteChange)
        {
            WriteUploadEntry(writer, type, localNoteId, null);
        }

        writer.WriteEndArray();
        writer.Flush();
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private async Task ChangeAsync(
        Action<SqliteDatabase, Action<IReadOnlyList<string>>> change,
        CancellationToken cancellationToken)
    {
        try
        {
            TryChangeOnCopy(change);
            await stickyNotesAppService.RunWhileClosedAsync(
                () =>
                {
                    SaveChange(change);
                    return Task.CompletedTask;
                },
                cancellationToken);
        }
        catch (Exception e) when (e is SqliteDatabaseException or JsonException)
        {
            throw new NoteOperationException(
                "The Sticky Notes database isn't laid out as expected, so nothing was changed.",
                e);
        }
    }

    private string CopyDatabase(DatabaseSnapshot snapshot)
    {
        var databaseFilePath = snapshot.Copy(_sourceDirectory, _databaseFileName);

        if (!File.Exists(databaseFilePath))
        {
            throw new FileNotFoundException(
                $"Sticky Notes database '{_databaseFileName}' not found under '{_sourceDirectory}'. Is the Sticky Notes app installed for this user?");
        }

        return databaseFilePath;
    }

    private void CopyToBackup(string backupDirectory, List<string> pictureList)
    {
        Directory.CreateDirectory(backupDirectory);
        var databaseFileList = Directory.GetFiles(_sourceDirectory, $"{_databaseFileName}*")
            .Where(f => !f.EndsWith("-shm", StringComparison.Ordinal));

        foreach (var file in databaseFileList.Concat(pictureList))
        {
            File.Copy(file, Path.Combine(backupDirectory, Path.GetFileName(file)));
        }
    }

    private static void DeleteMediaRows(SqliteDatabase db, Guid noteId)
    {
        using var statement = db.Prepare("DELETE FROM Media WHERE ParentId = ?1");
        statement.BindGuid(1, noteId);
        statement.ExecuteNonQuery();
    }

    private static void DeleteNoteRow(SqliteDatabase db, Guid noteId)
    {
        using var statement = db.Prepare("DELETE FROM Note WHERE Id = ?1");
        statement.BindGuid(1, noteId);
        statement.ExecuteNonQuery();
    }

    private void DeleteUnneeded(IEnumerable<string> pathList)
    {
        foreach (var path in pathList)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
                else
                {
                    File.Delete(path);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(e, "Could not delete {Path}.", path);
            }
        }
    }

    private static string EditText(string? markup, string? oldText, string newText)
    {
        var editedMarkup = NoteMarkup.Append(markup, newText);

        if (!string.IsNullOrEmpty(oldText))
        {
            editedMarkup = NoteMarkup.Replace(markup, oldText, newText);
        }

        if (NoteMarkup.ToPlainText(editedMarkup).Length == 0)
        {
            throw new NoteOperationException("That would leave the note empty. To remove a note, delete it.");
        }

        return editedMarkup;
    }

    private static Guid? GetFirstUserId(SqliteDatabase db)
    {
        using var statement = db.Prepare("SELECT Id FROM User LIMIT 1");
        return statement.Step() ? statement.GetGuid(0) : null;
    }

    private static List<string> GetMediaRelativePaths(SqliteDatabase db, Guid noteId)
    {
        using var statement = db.Prepare("SELECT LocalFileRelativePath FROM Media WHERE ParentId = ?1");
        statement.BindGuid(1, noteId);
        var pathList = new List<string>();

        while (statement.Step())
        {
            var path = statement.GetString(0);

            if (!string.IsNullOrEmpty(path))
            {
                pathList.Add(path);
            }
        }

        return pathList;
    }

    private static Note GetNote(SqliteDatabase db, Guid id)
    {
        using var statement = db.Prepare(
            "SELECT Id, CreatedAt, UpdatedAt, DeletedAt, IsFutureNote, IsOpen, ParentId, RemoteId, Text, Theme " +
            "FROM Note WHERE Id = ?1 AND DeletedAt IS NULL LIMIT 1");
        statement.BindGuid(1, id);

        if (!statement.Step())
        {
            throw new NoteOperationException("That note doesn't exist any more. Read the notes again.");
        }

        var note = ReadNote(statement);

        if (note.IsFutureNote == true)
        {
            throw new NoteOperationException(
                "That note was made by a newer version of Sticky Notes, so it can't be changed.");
        }

        return note;
    }

    private static void InsertNote(SqliteDatabase db, Note note)
    {
        using var statement = db.Prepare(
            "INSERT INTO Note (Id, CreatedAt, UpdatedAt, DeletedAt, IsFutureNote, IsOpen, ParentId, RemoteId, Text, Theme) " +
            "VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8, ?9, ?10)");
        statement.BindGuid(1, note.Id);
        statement.BindDateTimeOffset(2, note.CreatedAt);
        statement.BindDateTimeOffset(3, note.UpdatedAt);
        statement.BindDateTimeOffset(4, note.DeletedAt);
        statement.BindBool(5, note.IsFutureNote);
        statement.BindBool(6, note.IsOpen);
        statement.BindGuid(7, note.ParentId);
        statement.BindText(8, note.RemoteId);
        statement.BindText(9, note.Text);
        statement.BindText(10, note.Theme);
        statement.ExecuteNonQuery();
    }

    private static UploadQueueUpdate? PrepareUploadQueueUpdate(SqliteDatabase db, string type, Note note)
    {
        using var statement = db.Prepare("SELECT Id, DeltaToken, OutboundQueueJson FROM SyncState LIMIT 1");

        if (!statement.Step())
        {
            return null;
        }

        var syncStateId = statement.GetString(0);
        var deltaToken = statement.GetString(1);
        var outboundQueueJson = statement.GetString(2);

        if (string.IsNullOrEmpty(syncStateId) || string.IsNullOrEmpty(deltaToken))
        {
            return null;
        }

        var updatedJson = BuildUpdatedQueueJson(outboundQueueJson, type, note.Id.ToString(), note.RemoteId);
        return new UploadQueueUpdate(syncStateId, updatedJson);
    }

    private static Note ReadNote(SqliteStatement statement)
    {
        return new Note
        {
            Id = statement.GetGuid(0),
            CreatedAt = statement.GetDateTimeOffset(1),
            UpdatedAt = statement.GetDateTimeOffset(2),
            DeletedAt = statement.GetDateTimeOffset(3),
            IsFutureNote = statement.GetBool(4),
            IsOpen = statement.GetBool(5),
            ParentId = statement.GetNullableGuid(6),
            RemoteId = statement.GetString(7),
            Text = statement.GetString(8),
            Theme = statement.GetString(9)
        };
    }

    private List<string> ResolveExistingPicturePaths(IReadOnlyList<string> relativePathList)
    {
        return relativePathList
            .Select(p => Path.Combine(_sourceDirectory, "media", Path.GetFileName(p)))
            .Where(File.Exists)
            .ToList();
    }

    private void SaveChange(Action<SqliteDatabase, Action<IReadOnlyList<string>>> change)
    {
        using var db = SqliteDatabase.OpenReadWrite(Path.Combine(_sourceDirectory, _databaseFileName));
        db.ExecuteNonQuery("BEGIN IMMEDIATE");
        var oldBackupList = Directory.GetDirectories(_sourceDirectory, $"{BackupPrefix}-????-??-??-??????-???");
        string? backupDirectory = null;
        var pictureList = new List<string>();

        try
        {
            change(
                db,
                mediaRelativePaths =>
                {
                    pictureList = ResolveExistingPicturePaths(mediaRelativePaths);
                    backupDirectory = Path.Combine(
                        _sourceDirectory,
                        $"{BackupPrefix}-{DateTime.Now.ToString("yyyy-MM-dd-HHmmss-fff", CultureInfo.InvariantCulture)}");
                    CopyToBackup(backupDirectory, pictureList);
                });
            db.ExecuteNonQuery("COMMIT");
        }
        catch
        {
            TryRollback(db);

            if (backupDirectory is not null)
            {
                DeleteUnneeded(new[] { backupDirectory });
            }

            throw;
        }

        DeleteUnneeded(oldBackupList.Concat(pictureList));
    }

    private static Note ToPlainTextNote(Note note)
    {
        note.Text = NoteMarkup.ToPlainText(note.Text);
        return note;
    }

    private void TryChangeOnCopy(Action<SqliteDatabase, Action<IReadOnlyList<string>>> change)
    {
        using var snapshot = new DatabaseSnapshot(logger);
        using var db = SqliteDatabase.OpenReadWrite(CopyDatabase(snapshot));
        db.ExecuteNonQuery("BEGIN IMMEDIATE");
        change(db, _ => { });
        db.ExecuteNonQuery("COMMIT");
    }

    private static string? TryGetStringProperty(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out var property) &&
            property.ValueKind == JsonValueKind.String)
        {
            return property.GetString();
        }

        return null;
    }

    private void TryRollback(SqliteDatabase db)
    {
        try
        {
            db.ExecuteNonQuery("ROLLBACK");
        }
        catch (SqliteDatabaseException e)
        {
            logger.LogWarning(e, "Could not roll back the Sticky Notes database transaction.");
        }
    }

    private static void UpdateNoteRow(SqliteDatabase db, Note note)
    {
        using var statement = db.Prepare("UPDATE Note SET Text = ?1, UpdatedAt = ?2 WHERE Id = ?3");
        statement.BindText(1, note.Text);
        statement.BindDateTimeOffset(2, note.UpdatedAt);
        statement.BindGuid(3, note.Id);
        statement.ExecuteNonQuery();
    }

    private static bool WriteExistingQueueItems(
        Utf8JsonWriter writer,
        string? queueJson,
        string type,
        string localNoteId)
    {
        if (string.IsNullOrEmpty(queueJson))
        {
            return false;
        }

        using var document = JsonDocument.Parse(queueJson);

        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("OutboundQueueJson must be a JSON array.");
        }

        var hasPendingNoteChange = false;

        foreach (var item in document.RootElement.EnumerateArray())
        {
            var isSameNote = TryGetStringProperty(item, "localNoteId") == localNoteId;

            if (type == "delete" && isSameNote)
            {
                continue;
            }

            if (isSameNote && TryGetStringProperty(item, "type") is "create" or "update")
            {
                hasPendingNoteChange = true;
            }

            item.WriteTo(writer);
        }

        return hasPendingNoteChange;
    }

    private static void WriteUploadEntry(
        Utf8JsonWriter writer,
        string type,
        string localNoteId,
        string? remoteNoteId)
    {
        writer.WriteStartObject();
        writer.WriteString("type", type);
        writer.WriteString("localNoteId", localNoteId);

        if (remoteNoteId is not null)
        {
            writer.WriteString("remoteNoteId", remoteNoteId);
        }

        writer.WriteEndObject();
    }

    private sealed record UploadQueueUpdate(string SyncStateId, string QueueJson);
}
