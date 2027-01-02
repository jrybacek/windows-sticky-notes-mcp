using StickyNotes.Application.Mapper;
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
    public async Task Create_ValidText_ReturnsMappedModel()
    {
        var note = CreateNote("Buy milk", Newer);
        note.CreatedAt = Older;
        var repository = new FakeNoteRepository(Array.Empty<Note>()) { CreatedNote = note };

        var model = await new NoteService(repository).Create("Buy milk", CancellationToken.None);

        Assert.Equal(note.Id, model.Id);
        Assert.Equal("Buy milk", model.Text);
        Assert.Equal(Older, model.CreatedAt);
        Assert.Equal(Newer, model.UpdatedAt);
        Assert.Null(model.DeletedAt);
    }

    [Fact]
    public async Task Delete_ForwardsIdAndUpdatedAt()
    {
        var id = Guid.CreateVersion7();
        var repository = new FakeNoteRepository(Array.Empty<Note>());

        await new NoteService(repository).Delete(id, Newer, CancellationToken.None);

        Assert.Equal(id, repository.DeletedId);
        Assert.Equal(Newer, repository.DeletedUpdatedAt);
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
    public void ModelMapper_CopiesAllPropertiesIncludingDeletedAt()
    {
        var note = new Note
        {
            Id = Guid.CreateVersion7(),
            CreatedAt = Older,
            UpdatedAt = Newer,
            DeletedAt = Newer,
            Text = "archived"
        };

        var model = ModelMapper.ToModel(note);

        Assert.Equal(note.Id, model.Id);
        Assert.Equal(Older, model.CreatedAt);
        Assert.Equal(Newer, model.UpdatedAt);
        Assert.Equal(Newer, model.DeletedAt);
        Assert.Equal("archived", model.Text);
    }

    [Fact]
    public async Task Update_ReturnsMappedModel()
    {
        var note = CreateNote("Buy oat milk", Newer);
        var repository = new FakeNoteRepository(Array.Empty<Note>()) { UpdatedNote = note };

        var model = await new NoteService(repository).Update(note.Id, "milk", "oat milk", CancellationToken.None);

        Assert.Equal(note.Id, model.Id);
        Assert.Equal("Buy oat milk", model.Text);
        Assert.Equal(Newer, model.UpdatedAt);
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
        public Note? CreatedNote { get; init; }

        public Guid? DeletedId { get; private set; }

        public DateTimeOffset? DeletedUpdatedAt { get; private set; }

        public Note? UpdatedNote { get; init; }

        public Task<Note> CreateNoteAsync(string text, CancellationToken cancellationToken)
        {
            return Task.FromResult(CreatedNote ?? Note.Create(text));
        }

        public Task DeleteNoteAsync(Guid id, DateTimeOffset updatedAt, CancellationToken cancellationToken)
        {
            DeletedId = id;
            DeletedUpdatedAt = updatedAt;
            return Task.CompletedTask;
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
            return Task.FromResult(UpdatedNote ?? Note.Create(newText));
        }
    }
}
