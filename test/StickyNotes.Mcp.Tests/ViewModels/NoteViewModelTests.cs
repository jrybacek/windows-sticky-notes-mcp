using StickyNotes.Mcp.ViewModels;
using System.Text.Json;

namespace StickyNotes.Mcp.Tests.ViewModels;

public class NoteViewModelTests
{
    [Fact]
    public void Serialize_ShowsOnlyTextAndUpdatedAt()
    {
        var note = new NoteViewModel(Guid.NewGuid(), DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, null, "note");

        var json = JsonSerializer.Serialize(note, JsonSerializerOptions.Web);

        Assert.Equal("""{"text":"note","updatedAt":"1970-01-01T00:00:00+00:00"}""", json);
    }
}