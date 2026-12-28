using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StickyNotes.Core.Entities;
using StickyNotes.Core.NoteText;
using StickyNotes.Core.Repositories;
using StickyNotes.Infrastructure.Configuration;
using StickyNotes.Infrastructure.Data;

namespace StickyNotes.Infrastructure.Repositories;

public sealed class NoteRepository(
    INoteTextCleanerService noteTextCleanerService,
    IOptions<StickyNotesOptions> options,
    ILogger<NoteRepository> logger) : INoteRepository
{
    public async Task<IReadOnlyList<Note>> GetActiveNoteListAsync(CancellationToken cancellationToken)
    {
        var sourceDirectory = options.Value.ResolveSourceDirectory();
        var databaseFileName = options.Value.DatabaseFileName;
        using var snapshot = new DatabaseSnapshot(logger);
        var databaseFilePath = snapshot.Copy(sourceDirectory, databaseFileName);

        if (!File.Exists(databaseFilePath))
        {
            throw new FileNotFoundException(
                $"Sticky Notes database '{databaseFileName}' not found under '{sourceDirectory}'. Is the Sticky Notes app installed for this user?");
        }

        await using var context = StickyNotesDbContext.CreateReadOnly(databaseFilePath);
        var noteList = await context.Notes
            .AsNoTracking()
            .Where(n => n.DeletedAt == null && n.Text != null)
            .OrderByDescending(n => n.UpdatedAt)
            .ToListAsync(cancellationToken);

        foreach (var note in noteList)
        {
            note.Text = noteTextCleanerService.Clean(note.Text);
        }

        noteList.RemoveAll(n => string.IsNullOrWhiteSpace(n.Text));
        logger.LogInformation("Read {Count} active sticky note(s).", noteList.Count);
        return noteList;
    }
}