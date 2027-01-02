using System.Text.Json;
using System.Text.Json.Nodes;

namespace StickyNotes.Mcp.Protocol;

internal static class JsonExtensions
{
    public static JsonElement? GetMember(this JsonElement? element, string name)
    {
        if (element is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(name, out var member))
        {
            return member;
        }

        return null;
    }

    public static string? GetText(this JsonElement? element)
    {
        return element is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
    }

    public static JsonArray ToJsonArray(this IEnumerable<string> textList)
    {
        return new JsonArray(textList.Select(t => (JsonNode?)JsonValue.Create(t)).ToArray());
    }
}