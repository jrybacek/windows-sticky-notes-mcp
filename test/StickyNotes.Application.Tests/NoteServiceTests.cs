using AutoMapper;
using StickyNotes.Application.Services;
using StickyNotes.Core.Entities;
using StickyNotes.Core.Repositories;

namespace StickyNotes.Application.Tests;

public class NoteServiceTests
{
    private static readonly DateTimeOffset Newer = new(2024, 6, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Older = new(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly MapperConfiguration _mapperConfiguration = new(c => c.AddMaps(typeof(NoteService).Assembly));

    [Fact]
    public async Task GetActiveNoteList_CopiesEveryDetailOfTheNote()
    {
        var note = CreateNote("Buy milk", Newer);
        note.CreatedAt = Older;

        var noteList = await CreateService(note).GetActiveNoteList(CancellationToken.None);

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
    public async Task GetActiveNoteList_LeavesOutBlankNotes(string blankText)
    {
        var service = CreateService(CreateNote(blankText, Newer), CreateNote("Buy milk", Older));

        var noteList = await service.GetActiveNoteList(CancellationToken.None);

        Assert.Equal("Buy milk", Assert.Single(noteList).Text);
    }

    [Fact]
    public async Task GetActiveNoteList_NoNotes_ReturnsAnEmptyList()
    {
        Assert.Empty(await CreateService().GetActiveNoteList(CancellationToken.None));
    }

    [Fact]
    public async Task GetActiveNoteList_SortsNewestFirst_AndNotesWithNoTimeLast()
    {
        var service = CreateService(
            CreateNote("no time", null),
            CreateNote("older", Older),
            CreateNote("newer", Newer));

        var noteList = await service.GetActiveNoteList(CancellationToken.None);

        Assert.Equal(new[] { "newer", "older", "no time" }, noteList.Select(n => n.Text));
    }

    [Fact]
    public void Mappings_AreComplete()
    {
        _mapperConfiguration.AssertConfigurationIsValid();
    }

    private static Note CreateNote(string text, DateTimeOffset? updatedAt)
    {
        var note = Note.Create(text);
        note.UpdatedAt = updatedAt;
        return note;
    }

    private NoteService CreateService(params Note[] noteList)
    {
        return new NoteService(new FakeNoteRepository(noteList), _mapperConfiguration.CreateMapper());
    }

    private sealed class FakeNoteRepository(IReadOnlyList<Note> noteList) : INoteRepository
    {
        public Task<IReadOnlyList<Note>> GetActiveNoteListAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(noteList);
        }
    }
}