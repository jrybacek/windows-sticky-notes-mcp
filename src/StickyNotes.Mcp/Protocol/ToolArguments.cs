using System.Text.Json;

namespace StickyNotes.Mcp.Protocol;

internal sealed class ToolArguments(JsonElement? arguments)
{
    public Guid GetGuid(string name)
    {
        return GetRequired(name).GetGuid();
    }

    public string? GetOptionalText(string name)
    {
        return arguments.GetMember(name)?.GetString();
    }

    public string GetText(string name)
    {
        return GetRequired(name).GetString()!;
    }

    public DateTimeOffset GetTime(string name)
    {
        return GetRequired(name).GetDateTimeOffset();
    }

    private JsonElement GetRequired(string name)
    {
        return arguments.GetMember(name) ?? throw new ArgumentException($"The argument '{name}' is missing.");
    }
}