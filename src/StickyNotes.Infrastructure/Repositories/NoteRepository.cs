using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StickyNotes.Core.Entities;
using StickyNotes.Core.Repositories;
using StickyNotes.Core.StickyNotesApp;
using StickyNotes.Infrastructure.Configuration;
using StickyNotes.Infrastructure.Data;
using StickyNotes.Infrastructure.Formatting;
using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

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
            async c =>
            {
                note.ParentId = (await c.FindUserAsync())?.Id;
                c.AddNote(note);
                await QueueUploadAsync(c, "create", note);
            },
            cancellationToken);
        return ToPlainTextNote(note);
    }

    public async Task DeleteNoteAsync(Guid id, DateTimeOffset updatedAt, CancellationToken cancellationToken)
    {
        await ChangeAsync(
            async c =>
            {
                var note = await GetNoteAsync(c, id);

                if (note.UpdatedAt?.UtcTicks != updatedAt.UtcTicks)
                {
                    throw new NoteOperationException(
                        "The note changed after it was read, so it wasn't deleted. Read the notes again.");
                }

                (await c.GetMediaListAsync(id)).ForEach(c.RemoveMedia);
                c.RemoveNote(note);
                await QueueUploadAsync(c, "delete", note);
            },
            cancellationToken);
    }

    public async Task<IReadOnlyList<Note>> GetNoteListAsync(CancellationToken cancellationToken)
    {
        using var snapshot = new DatabaseSnapshot(logger);
        await using var database = await StickyNotesDatabase.OpenReadOnlyAsync(CopyDatabase(snapshot));
        var noteList = await database.GetNoteListAsync(cancellationToken);

        foreach (var note in noteList)
        {
            note.Text = NoteMarkup.ToPlainText(note.Text);
        }

        logger.LogInformation("Read {Count} active sticky note(s).", noteList.Count);
        return noteList;
    }

    public async Task<Note> UpdateNoteAsync(
        Guid id,
        string? oldText,
        string newText,
        CancellationToken cancellationToken)
    {
        Note? updatedNote = null;

        await ChangeAsync(
            async c =>
            {
                var note = await GetNoteAsync(c, id);
                note.Text = EditText(note.Text, oldText, newText);
                note.UpdatedAt = DateTimeOffset.UtcNow;
                c.UpdateNoteText(note);
                await QueueUploadAsync(c, "update", note);
                updatedNote = note;
            },
            cancellationToken);
        return ToPlainTextNote(updatedNote!);
    }

    private async Task ChangeAsync(Func<StickyNotesDatabase, Task> change, CancellationToken cancellationToken)
    {
        try
        {
            await TryChangeOnCopyAsync(change);
            await stickyNotesAppService.RunWhileClosedAsync(() => SaveChangeAsync(change), cancellationToken);
        }
        catch (Exception e) when (e is DbException or JsonException)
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

    private static JsonObject CreateUpload(string type, string localNoteId, string? remoteNoteId)
    {
        var upload = new JsonObject
        {
            ["type"] = type,
            ["localNoteId"] = localNoteId
        };

        if (remoteNoteId is not null)
        {
            upload["remoteNoteId"] = remoteNoteId;
        }

        return upload;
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

    private static async Task<Note> GetNoteAsync(StickyNotesDatabase database, Guid id)
    {
        var note = await database.FindNoteAsync(id);

        if (note is null)
        {
            throw new NoteOperationException("That note doesn't exist any more. Read the notes again.");
        }

        if (note.IsFutureNote == true)
        {
            throw new NoteOperationException(
                "That note was made by a newer version of Sticky Notes, so it can't be changed.");
        }

        return note;
    }

    private static async Task QueueUploadAsync(StickyNotesDatabase database, string type, Note note)
    {
        var syncState = await database.FindSyncStateAsync();

        if (string.IsNullOrEmpty(syncState?.DeltaToken))
        {
            return;
        }

        var localNoteId = note.Id.ToString();
        var queue = ReadQueue(syncState.OutboundQueueJson);
        var waitingList = queue.Where(o => o?["localNoteId"]?.GetValue<string>() == localNoteId).ToList();

        if (type == "delete")
        {
            waitingList.ForEach(o => queue.Remove(o));

            if (!string.IsNullOrEmpty(note.RemoteId))
            {
                queue.Add((JsonNode)CreateUpload(type, localNoteId, note.RemoteId));
            }
        }
        else if (!waitingList.Exists(o => o?["type"]?.GetValue<string>() is "create" or "update"))
        {
            queue.Add((JsonNode)CreateUpload(type, localNoteId, null));
        }

        syncState.OutboundQueueJson = queue.ToJsonString();
        database.UpdateOutboundQueue(syncState);
    }

    private static JsonArray ReadQueue(string? queueJson)
    {
        if (string.IsNullOrEmpty(queueJson))
        {
            return new JsonArray();
        }

        return JsonNode.Parse(queueJson) switch
        {
            null => new JsonArray(),
            JsonArray queue => queue,
            _ => throw new JsonException("The upload queue isn't a list.")
        };
    }

    private async Task SaveChangeAsync(Func<StickyNotesDatabase, Task> change)
    {
        await using var database = await StickyNotesDatabase.OpenReadWriteAsync(
            Path.Combine(_sourceDirectory, _databaseFileName));
        await using var transaction = await database.BeginTransactionAsync();
        await change(database);
        var pictureList = database.RemovedMediaList
            .Select(m => Path.Combine(
                _sourceDirectory,
                "media",
                Path.GetFileName(m.LocalFileRelativePath) ?? string.Empty))
            .Where(File.Exists)
            .ToList();
        var oldBackupList = Directory.GetDirectories(_sourceDirectory, $"{BackupPrefix}-????-??-??-??????-???");
        var backupDirectory = Path.Combine(
            _sourceDirectory,
            $"{BackupPrefix}-{DateTime.Now.ToString("yyyy-MM-dd-HHmmss-fff", CultureInfo.InvariantCulture)}");

        try
        {
            CopyToBackup(backupDirectory, pictureList);
            await database.SaveChangesAsync();
            await transaction.CommitAsync(CancellationToken.None);
        }
        catch
        {
            DeleteUnneeded(new[] { backupDirectory });
            throw;
        }

        DeleteUnneeded(oldBackupList.Concat(pictureList));
    }

    private static Note ToPlainTextNote(Note note)
    {
        note.Text = NoteMarkup.ToPlainText(note.Text);
        return note;
    }

    private async Task TryChangeOnCopyAsync(Func<StickyNotesDatabase, Task> change)
    {
        using var snapshot = new DatabaseSnapshot(logger);
        await using var database = await StickyNotesDatabase.OpenReadWriteAsync(CopyDatabase(snapshot));
        await change(database);
        await database.SaveChangesAsync();
    }
}