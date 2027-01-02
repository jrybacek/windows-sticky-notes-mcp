using StickyNotes.Application.Mapper;
using StickyNotes.Application.Models;
using StickyNotes.Core.Entities;

namespace StickyNotes.Application.Tests.Mapper;

public class NoteModelMapperTests
{
    [Fact]
    public void ToModel_CopiesEveryMember()
    {
        var note = Note.Create("Buy milk");
        note.CreatedAt = DateTimeOffset.UnixEpoch.AddDays(1);
        note.UpdatedAt = DateTimeOffset.UnixEpoch.AddDays(2);
        note.DeletedAt = DateTimeOffset.UnixEpoch.AddDays(3);

        var model = note.ToModel();

        Assert.All(
            typeof(NoteModel).GetProperties(),
            p =>
            {
                Assert.NotNull(p.GetValue(model));
                Assert.Equal(typeof(Note).GetProperty(p.Name)!.GetValue(note), p.GetValue(model));
            });
    }
}