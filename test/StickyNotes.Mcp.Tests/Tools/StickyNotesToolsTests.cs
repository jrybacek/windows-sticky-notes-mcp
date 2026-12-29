using ModelContextProtocol.Server;
using StickyNotes.Mcp.Tools;

namespace StickyNotes.Mcp.Tests.Tools;

public class StickyNotesToolsTests
{
    [Fact]
    public void GetStickyNotes_AdvertisesReadOnlyToolWithOutputSchema()
    {
        var method = typeof(StickyNotesTools).GetMethod(nameof(StickyNotesTools.GetStickyNotes))!;

        var tool = McpServerTool.Create(method, _ => throw new NotSupportedException()).ProtocolTool;

        Assert.True(tool.Annotations?.ReadOnlyHint);
        Assert.False(tool.Annotations?.OpenWorldHint);
        Assert.NotNull(tool.OutputSchema);
    }
}
