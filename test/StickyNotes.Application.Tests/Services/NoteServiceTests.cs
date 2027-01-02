using StickyNotes.Application.Services;
using StickyNotes.Core.Entities;
using StickyNotes.Core.Repositories;

namespace StickyNotes.Application.Tests.Services;

public class NoteServiceTests
{
    private static readonly DateTimeOffset Newer = new(2024, 6, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Older = new(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("")]
    [InlineData("  \n ")]
    public async Task Create_BlankText_Throws(string blankText)
    {
        await Assert.ThrowsAsync<NoteOperationException>(() =>
            CreateService().Create(blankText, CancellationToken.None));
    }

    [Fact]
    public async Task GetNoteList_CopiesEveryDetailOfTheNote()
    {
        var note = CreateNote("Buy milk", Newer);
        note.CreatedAt = Older;

        var noteList = await CreateService(note).GetNoteList(CancellationToken.None);

        var model = Assert.Single(noteList);
        Assert.Equal(note.Id, model.Id);
        Assert.Equal("Buy milk", model.Text);
        Assert.Equal(Older, model.CreatedAt);
        Assert.Equal(Newer, model.UpdatedAt);
        Assert.Null(model.DeletedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n ")]
    public async Task GetNoteList_LeavesOutBlankNotes(string blankText)
    {
        var service = CreateService(CreateNote(blankText, Newer), CreateNote("Buy milk", Older));

        var noteList = await service.GetNoteList(CancellationToken.None);

        Assert.Equal("Buy milk", Assert.Single(noteList).Text);
    }

    [Fact]
    public async Task GetNoteList_NoNotes_ReturnsAnEmptyList()
    {
        Assert.Empty(await CreateService().GetNoteList(CancellationToken.None));
    }

    [Fact]
    public async Task GetNoteList_SortsNewestFirst_AndNotesWithNoTimeLast()
    {
        var service = CreateService(
            CreateNote("no time", null),
            CreateNote("older", Older),
            CreateNote("newer", Newer));

        var noteList = await service.GetNoteList(CancellationToken.None);

        Assert.Equal(new[] { "newer", "older", "no time" }, noteList.Select(n => n.Text));
    }

    [Fact]
    public async Task Mappings_AreComplete()
    {
        var note = CreateNote("note", Older);
        note.CreatedAt = Older;
        note.DeletedAt = Newer;
        var model = Assert.Single(await CreateService(note).GetNoteList(CancellationToken.None));
        foreach (var member in model.GetType().GetProperties())
        {
            var source = typeof(Note).GetProperty(member.Name);
            Assert.NotNull(source);
            Assert.Equal(source.GetValue(note), member.GetValue(model));
        }
    }

    private static Note CreateNote(string text, DateTimeOffset? updatedAt)
    {
        var note = Note.Create(text);
        note.UpdatedAt = updatedAt;
        return note;
    }

    private static NoteService CreateService(params Note[] noteList)
    {
        return new NoteService(new FakeNoteRepository(noteList));
    }

    private sealed class FakeNoteRepository(IReadOnlyList<Note> noteList) : INoteRepository
    {
        public Task<Note> CreateNoteAsync(string text, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task DeleteNoteAsync(Guid id, DateTimeOffset updatedAt, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<Note>> GetNoteListAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(noteList);
        }

        public Task<Note> UpdateNoteAsync(
            Guid id,
            string? oldText,
            string newText,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }
}