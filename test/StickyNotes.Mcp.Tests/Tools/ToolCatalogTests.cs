using StickyNotes.Mcp.Tools;

namespace StickyNotes.Mcp.Tests.Tools;

public class ToolCatalogTests
{
    [Theory]
    [InlineData(null, "get_sticky_notes")]
    [InlineData("ReadOnly", "get_sticky_notes")]
    [InlineData("ReadWrite", "create_sticky_note, delete_sticky_note, edit_sticky_note, get_sticky_notes")]
    [InlineData("readwrite", "create_sticky_note, delete_sticky_note, edit_sticky_note, get_sticky_notes")]
    public void List_OffersOnlyTheToolsOfTheMode(string? mode, string expected)
    {
        Assert.Equal(expected, GetToolNames(mode));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Write")]
    public void List_UnknownMode_Throws(string mode)
    {
        Assert.Throws<InvalidOperationException>(() => GetToolNames(mode));
    }

    [Theory]
    [InlineData("true", null, "create_sticky_note, delete_sticky_note, edit_sticky_note, get_sticky_notes")]
    [InlineData("false", null, "get_sticky_notes")]
    [InlineData("true", "ReadOnly", "create_sticky_note, delete_sticky_note, edit_sticky_note, get_sticky_notes")]
    [InlineData("false", "ReadWrite", "get_sticky_notes")]
    public void List_AllowChanges_WinsOverTheMode(string allowChanges, string? mode, string expected)
    {
        Assert.Equal(expected, GetToolNames(mode, allowChanges));
    }

    [Fact]
    public void List_UnknownAllowChanges_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => GetToolNames(null, "yes"));
    }

    private static string GetToolNames(string? mode, string? allowChanges = null)
    {
        var catalog = new ToolCatalog(mode, allowChanges);
        return string.Join(", ", catalog.List().Select(t => t?["name"]?.GetValue<string>()).Order());
    }
}
