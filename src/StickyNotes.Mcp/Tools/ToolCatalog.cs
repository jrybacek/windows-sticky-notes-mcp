using StickyNotes.Mcp.Constants;
using System.Text.Json.Nodes;

namespace StickyNotes.Mcp.Tools;

internal sealed class ToolCatalog(string? mode, string? allowChanges)
{
    public bool AllowChanges { get; } = CanWrite(mode, allowChanges);

    public JsonArray List()
    {
        using var stream = typeof(ToolCatalog).Assembly.GetManifestResourceStream("StickyNotes.Mcp.Tools.tools.json")
                           ?? throw new InvalidOperationException();
        var tools = JsonNode.Parse(stream)?.AsArray() ?? throw new InvalidOperationException();
        if (!AllowChanges)
        {
            return new JsonArray(tools.Single(t => t?["name"]?.GetValue<string>() == "get_sticky_notes")?.DeepClone());
        }

        return tools;
    }

    private static bool CanWrite(string? mode, string? allowChanges)
    {
        if (!string.IsNullOrEmpty(allowChanges))
        {
            return bool.TryParse(allowChanges, out var value)
                ? value
                : throw new InvalidOperationException("Failed to convert configuration value at 'StickyNotes:AllowChanges' to type 'System.Boolean'.");
        }

        if (mode is null || mode.Equals(StickyNotesMode.ReadOnly, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (mode.Equals(StickyNotesMode.ReadWrite, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        throw new InvalidOperationException(
            $"StickyNotes:Mode is \"{mode}\". Set it to {StickyNotesMode.ReadOnly} or {StickyNotesMode.ReadWrite}.");
    }
}
