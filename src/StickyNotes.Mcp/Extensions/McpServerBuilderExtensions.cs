using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StickyNotes.Mcp.Constants;
using StickyNotes.Mcp.Tools;

namespace StickyNotes.Mcp.Extensions;

public static class McpServerBuilderExtensions
{
    public static IMcpServerBuilder WithStickyNotesTools(this IMcpServerBuilder builder, IConfiguration configuration)
    {
        var mode = GetMode(configuration);
        builder.WithTools<StickyNotesTools>();

        if (mode.Equals(StickyNotesMode.ReadOnly, StringComparison.OrdinalIgnoreCase))
        {
            return builder;
        }

        if (mode.Equals(StickyNotesMode.ReadWrite, StringComparison.OrdinalIgnoreCase))
        {
            return builder.WithTools<StickyNotesWriteTools>();
        }

        throw new InvalidOperationException(
            $"StickyNotes:Mode is \"{mode}\". Set it to {StickyNotesMode.ReadOnly} or {StickyNotesMode.ReadWrite}.");
    }

    private static string GetMode(IConfiguration configuration)
    {
        return configuration.GetValue<bool?>("StickyNotes:AllowChanges") switch
        {
            true => StickyNotesMode.ReadWrite,
            false => StickyNotesMode.ReadOnly,
            null => configuration["StickyNotes:Mode"] ?? StickyNotesMode.ReadOnly
        };
    }
}
