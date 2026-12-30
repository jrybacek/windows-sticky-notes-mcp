using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StickyNotes.Core.Entities;
using StickyNotes.Core.Repositories;
using StickyNotes.Core.StickyNotesApp;
using StickyNotes.Infrastructure.Configuration;
using StickyNotes.Infrastructure.Repositories;

namespace StickyNotes.Infrastructure.Tests.Repositories;

public class NoteRepositoryTests
{
    private static readonly long NewerTicks = new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;
    private static readonly long OlderTicks = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;

    [Fact]
    public async Task CreateNoteAsync_AddsAYellowOpenNote_AndQueuesItsUpload()
    {
        using var database = NoteDatabase.Create();
        SignIn(database, "[]");

        var note = await CreateRepository(database).CreateNoteAsync("Buy milk", CancellationToken.None);

        using var context = database.Open();
        var row = context.NoteRows.Single();
        Assert.Equal(note.Id.ToString(), row.Id);
        Assert.Equal("Yellow", row.Theme);
        Assert.True(row.IsOpen);
        Assert.Equal(context.Users.Single().Id.ToString(), row.ParentId);
        Assert.Equal("Buy milk", note.Text);
        Assert.Equal($$"""[{"type":"create","localNoteId":"{{row.Id}}"}]""", GetQueue(database));
    }

    [Fact]
    public async Task DeleteNoteAsync_ChangedSinceItWasRead_DeletesNothing()
    {
        var row = new NoteRow("note", NewerTicks);
        using var database = NoteDatabase.Create(row);

        await Assert.ThrowsAsync<NoteOperationException>(() => CreateRepository(database).DeleteNoteAsync(
            Guid.Parse(row.Id),
            new DateTimeOffset(OlderTicks, TimeSpan.Zero),
            CancellationToken.None));

        using var context = database.Open();
        Assert.Single(context.NoteRows);
    }

    [Fact]
    public async Task DeleteNoteAsync_RemovesTheNoteAndItsPictures_AndQueuesTheDeletion()
    {
        var row = new NoteRow("note", NewerTicks) { RemoteId = "remote" };
        using var database = NoteDatabase.Create(row, new NoteRow("other", NewerTicks));
        SignIn(database, $$"""[{"type":"deltasync"},{"type":"update","localNoteId":"{{row.Id}}"}]""");
        var picture = Path.Combine(Directory.CreateDirectory(Path.Combine(database.Directory, "media")).FullName,
            "a.png");
        await File.WriteAllTextAsync(picture, "picture");

        await using (var context = database.Open())
        {
            context.Media.Add(Media.Create(Guid.Parse(row.Id), "ms-appdata:///local/media/a.png"));
            await context.SaveChangesAsync();
        }

        await CreateRepository(database).DeleteNoteAsync(
            Guid.Parse(row.Id),
            new DateTimeOffset(NewerTicks, TimeSpan.Zero),
            CancellationToken.None);

        await using var changedContext = database.Open();
        Assert.Equal("other", changedContext.NoteRows.Single().Text);
        Assert.Empty(changedContext.Media);
        Assert.False(File.Exists(picture));
        var backup = Assert.Single(Directory.GetDirectories(database.Directory, "mcp-backup-*"));
        Assert.True(File.Exists(Path.Combine(backup, "a.png")));
        Assert.Equal(
            $$"""[{"type":"deltasync"},{"type":"delete","localNoteId":"{{row.Id}}","remoteNoteId":"remote"}]""",
            GetQueue(database));
    }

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

    [Fact]
    public async Task UpdateNoteAsync_ChangesOnlyThatNote_QueuesItOnce_AndKeepsOneBackup()
    {
        var row = new NoteRow(@"\id=a \b milk\b0 ", OlderTicks) { Theme = "Pink" };
        using var database = NoteDatabase.Create(row, new NoteRow("other", OlderTicks));
        SignIn(database, "[]");
        var repository = CreateRepository(database);

        await repository.UpdateNoteAsync(Guid.Parse(row.Id), "milk", "eggs", CancellationToken.None);
        var firstBackup = Assert.Single(Directory.GetDirectories(database.Directory));
        Directory.CreateDirectory($"{firstBackup} - Copy");
        var note = await repository.UpdateNoteAsync(Guid.Parse(row.Id), null, "bread", CancellationToken.None);

        Assert.Equal("eggs\nbread", note.Text);
        Assert.False(Directory.Exists(firstBackup));
        Assert.True(Directory.Exists($"{firstBackup} - Copy"));
        await using var context = database.Open();
        var changedRow = context.NoteRows.Single(n => n.Id == row.Id);
        Assert.StartsWith(@"\id=a \b eggs\b0 ", changedRow.Text, StringComparison.Ordinal);
        Assert.True(changedRow.UpdatedAt > OlderTicks);
        Assert.Equal("Pink", changedRow.Theme);
        Assert.Equal(OlderTicks, context.NoteRows.Single(n => n.Id != row.Id).UpdatedAt);
        Assert.Equal($$"""[{"type":"update","localNoteId":"{{row.Id}}"}]""", GetQueue(database));
    }

    [Fact]
    public async Task UpdateNoteAsync_NotSignedIn_QueuesNothing()
    {
        var row = new NoteRow("milk", OlderTicks);
        using var database = NoteDatabase.Create(row);

        await CreateRepository(database).UpdateNoteAsync(Guid.Parse(row.Id), "milk", "eggs", CancellationToken.None);

        await using var context = database.Open();
        Assert.Equal("eggs", context.NoteRows.Single().Text);
        Assert.Empty(context.SyncStates);
    }

    [Fact]
    public async Task UpdateNoteAsync_PictureWaitingToUpload_StillQueuesTheText()
    {
        var row = new NoteRow("milk", OlderTicks);
        using var database = NoteDatabase.Create(row);
        var waiting = $$"""{"type":"uploadmedia","localNoteId":"{{row.Id}}"}""";
        SignIn(database, $"[{waiting}]");

        await CreateRepository(database).UpdateNoteAsync(Guid.Parse(row.Id), "milk", "eggs", CancellationToken.None);

        Assert.Equal($$"""[{{waiting}},{"type":"update","localNoteId":"{{row.Id}}"}]""", GetQueue(database));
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
            new FakeStickyNotesAppService(),
            NullLogger<NoteRepository>.Instance);
    }

    private static string GetQueue(NoteDatabase database)
    {
        using var context = database.Open();
        return context.SyncStates.Single().OutboundQueueJson!;
    }

    private static void SignIn(NoteDatabase database, string queueJson)
    {
        using var context = database.Open();
        context.SyncStates.Add(SyncState.Create("token", queueJson));
        context.Users.Add(User.Create());
        context.SaveChanges();
    }

    private sealed class FakeStickyNotesAppService : IStickyNotesAppService
    {
        public Task RunWhileClosedAsync(Func<Task> action, CancellationToken cancellationToken)
        {
            return action();
        }
    }
}