using StickyNotes.Mcp.ViewModels;
using System.Text.Json;

namespace StickyNotes.Mcp.Tests.ViewModels;

public class NoteViewModelTests
{
    [Fact]
    public void Serialize_ShowsOnlyIdTextAndUpdatedAt()
    {
        var note = new NoteViewModel(Guid.Empty, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, null, "note");

        var json = JsonSerializer.Serialize(note, ViewModelJsonContext.Default.NoteViewModel);

        Assert.Equal(
            """{"text":"note","updatedAt":"1970-01-01T00:00:00+00:00","id":"00000000-0000-0000-0000-000000000000"}""",
            json);
    }
}