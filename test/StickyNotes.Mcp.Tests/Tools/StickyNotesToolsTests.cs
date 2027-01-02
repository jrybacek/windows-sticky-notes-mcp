using StickyNotes.Mcp.Tools;

namespace StickyNotes.Mcp.Tests.Tools;

public class StickyNotesToolsTests
{
    [Fact]
    public void GetStickyNotes_AdvertisesReadOnlyToolWithOutputSchema()
    {
        var tool = Assert.Single(new ToolCatalog(null, null).List());

        Assert.True(tool?["annotations"]?["readOnlyHint"]?.GetValue<bool>());
        Assert.False(tool?["annotations"]?["openWorldHint"]?.GetValue<bool>());
        Assert.NotNull(tool?["outputSchema"]);
    }
}
