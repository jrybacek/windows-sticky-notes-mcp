using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StickyNotes.Core.Entities;
using StickyNotes.Core.Repositories;
using StickyNotes.Infrastructure.Configuration;
using StickyNotes.Infrastructure.Data;
using System.Text.RegularExpressions;

namespace StickyNotes.Infrastructure.Repositories;

public sealed partial class NoteRepository(
    IOptions<StickyNotesOptions> options,
    ILogger<NoteRepository> logger) : INoteRepository
{
    public async Task<IReadOnlyList<Note>> GetNoteListAsync(CancellationToken cancellationToken)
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
            .ToListAsync(cancellationToken);

        foreach (var note in noteList)
        {
            note.Text = CleanText(note.Text);
        }

        logger.LogInformation("Read {Count} active sticky note(s).", noteList.Count);
        return noteList;
    }

    private static string CleanText(string? markup)
    {
        if (string.IsNullOrEmpty(markup))
        {
            return string.Empty;
        }

        var text = markup.Replace("\r\n", "\n").Replace('\r', '\n');
        var lineList = ControlWordRegex()
            .Replace(text, " ")
            .Split('\n')
            .Select(l => SpaceRunRegex().Replace(l, " ").Trim());

        return string.Join('\n', lineList).Trim();
    }

    [GeneratedRegex(@"\\[a-zA-Z]+\d*(?:=[^\s\\]+)?")]
    private static partial Regex ControlWordRegex();

    [GeneratedRegex(@"[ \t]{2,}")]
    private static partial Regex SpaceRunRegex();
}