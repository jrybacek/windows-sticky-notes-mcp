using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StickyNotes.Infrastructure.Configuration;
using StickyNotes.Infrastructure.Repositories;

namespace StickyNotes.Infrastructure.Tests.Repositories;

public class NoteRepositoryTests
{
    private static readonly long NewerTicks = new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;
    private static readonly long OlderTicks = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;

    [Fact]
    public async Task GetNoteListAsync_DeletesItsCopyOfTheDatabase()
    {
        using var database = NoteDatabase.Create(new NoteRow("private", NewerTicks));
        var databaseFile = new FileInfo(Path.Combine(database.Directory, database.FileName)) { IsReadOnly = true };

        try
        {
            await CreateRepository(database).GetNoteListAsync(CancellationToken.None);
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
    public async Task GetNoteListAsync_LeavesOutDeletedNotesAndNotesWithNoText()
    {
        using var database = NoteDatabase.Create(
            new NoteRow("kept", NewerTicks),
            new NoteRow("deleted note", NewerTicks, NewerTicks),
            new NoteRow(null, NewerTicks));

        var noteList = await CreateRepository(database).GetNoteListAsync(CancellationToken.None);

        Assert.Equal("kept", Assert.Single(noteList).Text);
    }

    [Fact]
    public async Task GetNoteListAsync_MapsTicksToUtc()
    {
        using var database = NoteDatabase.Create(new NoteRow("only note", NewerTicks) { CreatedAt = OlderTicks });

        var noteList = await CreateRepository(database).GetNoteListAsync(CancellationToken.None);

        var note = Assert.Single(noteList);
        Assert.Equal(new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero), note.CreatedAt);
        Assert.Equal(new DateTimeOffset(2024, 6, 1, 0, 0, 0, TimeSpan.Zero), note.UpdatedAt);
    }

    [Fact]
    public async Task GetNoteListAsync_MissingDatabase_Throws()
    {
        using var database = new NoteDatabase();

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            CreateRepository(database).GetNoteListAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData(@"\b\b0", "")]
    [InlineData(@"\id=c03705aa-2166-4faa-b653-2db074e21636\b\ul Today\b0\ul0", "Today")]
    [InlineData("\\b first\\b0\r\n\\i  second   word\\i0", "first\nsecond word")]
    [InlineData("\\id=aaaa\\b Today\\b0\n\\id=bbbb\\l buy milk", "Today\nbuy milk")]
    public async Task GetNoteListAsync_RemovesFormattingCodes(string markup, string expectedText)
    {
        using var database = NoteDatabase.Create(new NoteRow(markup, NewerTicks));

        var noteList = await CreateRepository(database).GetNoteListAsync(CancellationToken.None);

        Assert.Equal(expectedText, Assert.Single(noteList).Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(-5L)]
    [InlineData(long.MaxValue)]
    public async Task GetNoteListAsync_UnusableTicks_GivesNoTime(long? ticks)
    {
        using var database = NoteDatabase.Create(new NoteRow("note", ticks));

        var noteList = await CreateRepository(database).GetNoteListAsync(CancellationToken.None);

        Assert.Null(Assert.Single(noteList).UpdatedAt);
    }

    private static NoteRepository CreateRepository(NoteDatabase database)
    {
        return new NoteRepository(
            Options.Create(
                new StickyNotesOptions
                {
                    DatabaseFileName = database.FileName,
                    SourceDirectory = database.Directory
                }),
            NullLogger<NoteRepository>.Instance);
    }
}