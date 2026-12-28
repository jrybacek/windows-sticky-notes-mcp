using StickyNotes.Core.Entities;

namespace StickyNotes.Core.Tests.Entities;

public class NoteTests
{
    [Fact]
    public void Create_GivesEachNoteItsOwnId()
    {
        var first = Note.Create("Buy milk");
        var second = Note.Create("Buy milk");

        Assert.NotEqual(Guid.Empty, first.Id);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Create_KeepsTheText()
    {
        var note = Note.Create("Buy milk");

        Assert.Equal("Buy milk", note.Text);
    }

    [Fact]
    public void Create_StartsActiveWithNoTimes()
    {
        var note = Note.Create("Buy milk");

        Assert.Null(note.CreatedAt);
        Assert.Null(note.DeletedAt);
        Assert.Null(note.UpdatedAt);
    }
}