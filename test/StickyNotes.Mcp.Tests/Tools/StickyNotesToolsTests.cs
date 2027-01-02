using StickyNotes.Application.Models;
using StickyNotes.Mcp.Mapper;
using StickyNotes.Mcp.Protocol;
using StickyNotes.Mcp.Tools;
using StickyNotes.Mcp.ViewModels;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace StickyNotes.Mcp.Tests.Tools;

public class StickyNotesToolsTests
{
    [Fact]
    public void GetStickyNotes_AdvertisesReadOnlyToolWithOutputSchema()
    {
        var tool = StickyNotesTools.GetStickyNotesTool.CreateDefinition(false);

        Assert.True(tool["annotations"]!["readOnlyHint"]!.GetValue<bool>());
        Assert.False(tool["annotations"]!["openWorldHint"]!.GetValue<bool>());
        Assert.NotNull(tool["outputSchema"]);
    }

    [Fact]
    public void OutputSchemas_MatchTheNotesTheToolsReturn()
    {
        var note = new NoteModel(Guid.NewGuid(), null, null, null, null).ToViewModel();
        var memberList = JsonSerializer.SerializeToNode(note, ViewModelJsonContext.Default.NoteViewModel)!
            .AsObject()
            .Select(m => m.Key)
            .ToList();

        Assert.All(
            new[]
            {
                GetOutputSchema(StickyNotesTools.GetStickyNotesTool)["items"]!,
                GetOutputSchema(StickyNotesWriteTools.CreateStickyNoteTool),
                GetOutputSchema(StickyNotesWriteTools.EditStickyNoteTool)
            },
            s =>
            {
                Assert.Equal(memberList, s["properties"]!.AsObject().Select(p => p.Key));
                Assert.Equal(memberList, s["required"]!.AsArray().Select(r => r!.GetValue<string>()));
            });
    }

    private static JsonNode GetOutputSchema(McpTool tool)
    {
        return tool.CreateDefinition(true)["outputSchema"]!;
    }
}