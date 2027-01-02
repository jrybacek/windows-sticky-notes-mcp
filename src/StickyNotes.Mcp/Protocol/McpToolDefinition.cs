using System.Text.Json;

namespace StickyNotes.Mcp.Protocol;

public sealed class McpToolArgumentException(string message) : Exception(message);

internal sealed record McpToolCallResult(
    string ContentText,
    string? StructuredContentJson,
    string? StructuredContentV2026Json,
    bool IsError)
{
    public string? GetStructuredContent(bool isV2026)
    {
        return isV2026 ? StructuredContentV2026Json : StructuredContentJson;
    }
}

internal sealed record McpToolDefinition(
    string Name,
    string Description,
    string InputSchemaJson,
    string? OutputSchemaJson,
    string? OutputSchemaV2026Json,
    string AnnotationsJson,
    Func<JsonElement?, CancellationToken, Task<McpToolCallResult>> InvokeAsync)
{
    public string? GetOutputSchema(bool isV2026)
    {
        return isV2026 ? OutputSchemaV2026Json : OutputSchemaJson;
    }
}
