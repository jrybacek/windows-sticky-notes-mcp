using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using StickyNotes.Mcp.Extensions;

namespace StickyNotes.Mcp.Tests.Extensions;

public class McpServerBuilderExtensionsTests
{
    [Theory]
    [InlineData(null, "get_sticky_notes")]
    [InlineData("ReadOnly", "get_sticky_notes")]
    [InlineData("ReadWrite", "create_sticky_note, delete_sticky_note, edit_sticky_note, get_sticky_notes")]
    [InlineData("readwrite", "create_sticky_note, delete_sticky_note, edit_sticky_note, get_sticky_notes")]
    public void WithStickyNotesTools_OffersOnlyTheToolsOfTheMode(string? mode, string expected)
    {
        Assert.Equal(expected, GetToolNames(mode));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Write")]
    public void WithStickyNotesTools_UnknownMode_Throws(string mode)
    {
        Assert.Throws<InvalidOperationException>(() => GetToolNames(mode));
    }

    [Theory]
    [InlineData("true", null, "create_sticky_note, delete_sticky_note, edit_sticky_note, get_sticky_notes")]
    [InlineData("false", null, "get_sticky_notes")]
    [InlineData("true", "ReadOnly", "create_sticky_note, delete_sticky_note, edit_sticky_note, get_sticky_notes")]
    [InlineData("false", "ReadWrite", "get_sticky_notes")]
    public void WithStickyNotesTools_AllowChanges_WinsOverTheMode(string allowChanges, string? mode, string expected)
    {
        Assert.Equal(expected, GetToolNames(mode, allowChanges));
    }

    [Fact]
    public void WithStickyNotesTools_UnknownAllowChanges_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => GetToolNames(null, "yes"));
    }

    private static string GetToolNames(string? mode, string? allowChanges = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["StickyNotes:Mode"] = mode,
                    ["StickyNotes:AllowChanges"] = allowChanges
                })
            .Build();
        var services = new ServiceCollection();
        services.AddMcpServer().WithStickyNotesTools(configuration);
        using var provider = services.BuildServiceProvider();

        return string.Join(", ", provider.GetServices<McpServerTool>().Select(t => t.ProtocolTool.Name).Order());
    }
}