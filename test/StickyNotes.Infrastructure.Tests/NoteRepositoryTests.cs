using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StickyNotes.Infrastructure.Configuration;
using StickyNotes.Infrastructure.NoteText;
using StickyNotes.Infrastructure.Repositories;

namespace StickyNotes.Infrastructure.Tests;

public class NoteRepositoryTests
{
    private static readonly long NewerTicks = new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;
    private static readonly long OlderTicks = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;

    [Fact]
    public async Task GetActiveNoteListAsync_DeletesItsCopyOfTheDatabase()
    {
        using var database = NoteDatabase.Create(new NoteRow("private", NewerTicks));
        var databaseFile = new FileInfo(Path.Combine(database.Directory, database.FileName)) { IsReadOnly = true };

        try
        {
            await CreateRepository(database).GetActiveNoteListAsync(CancellationToken.None);
        }
        finally
        {
            databaseFile.IsReadOnly = false;
        }

        var copyList = Directory.GetDirectories(Path.GetTempPath(), "sticky_mcp_*")
            .Where(d => File.Exists(Path.Combine(d, database.FileName)));
        Assert.Empty(copyList);
    }

    [Fact]
    public async Task GetActiveNoteListAsync_MapsTicksToUtc()
    {
        using var database = NoteDatabase.Create(new NoteRow("only note", NewerTicks) { CreatedAt = OlderTicks });

        var noteList = await CreateRepository(database).GetActiveNoteListAsync(CancellationToken.None);

        var note = Assert.Single(noteList);
        Assert.Equal(new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero), note.CreatedAt);
        Assert.Equal(new DateTimeOffset(2024, 6, 1, 0, 0, 0, TimeSpan.Zero), note.UpdatedAt);
    }

    [Fact]
    public async Task GetActiveNoteListAsync_MissingDatabase_Throws()
    {
        using var database = new NoteDatabase();

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            CreateRepository(database).GetActiveNoteListAsync(CancellationToken.None));
    }

    [Fact]
    public async Task GetActiveNoteListAsync_ReturnsOnlyActiveNotes_NewestFirst()
    {
        using var database = NoteDatabase.Create(
            new NoteRow("older active", OlderTicks),
            new NoteRow("newer active", NewerTicks),
            new NoteRow("deleted note", NewerTicks, NewerTicks),
            new NoteRow("   ", NewerTicks),
            new NoteRow(null, NewerTicks));

        var noteList = await CreateRepository(database).GetActiveNoteListAsync(CancellationToken.None);

        Assert.Equal(new[] { "newer active", "older active" }, noteList.Select(n => n.Text));
    }

    [Fact]
    public async Task GetActiveNoteListAsync_StripsFormattingFromText()
    {
        using var database = NoteDatabase.Create(new NoteRow(@"\id=abc\b Buy milk\b0", NewerTicks));

        var noteList = await CreateRepository(database).GetActiveNoteListAsync(CancellationToken.None);

        Assert.Equal("Buy milk", Assert.Single(noteList).Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(-5L)]
    [InlineData(long.MaxValue)]
    public async Task GetActiveNoteListAsync_UnusableTicks_GivesNoTime(long? ticks)
    {
        using var database = NoteDatabase.Create(new NoteRow("note", ticks));

        var noteList = await CreateRepository(database).GetActiveNoteListAsync(CancellationToken.None);

        Assert.Null(Assert.Single(noteList).UpdatedAt);
    }

    private static NoteRepository CreateRepository(NoteDatabase database)
    {
        return new NoteRepository(
            new NoteTextCleanerService(),
            Options.Create(
                new StickyNotesOptions
                {
                    DatabaseFileName = database.FileName,
                    SourceDirectory = database.Directory
                }),
            NullLogger<NoteRepository>.Instance);
    }
}