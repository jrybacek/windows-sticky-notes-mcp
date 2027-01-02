using System.Text.Json.Nodes;

namespace StickyNotes.Mcp.Protocol;

public sealed class ProtocolException(int code, string message, JsonObject? details = null) : Exception(message)
{
    public const int InternalError = -32603;
    public const int InvalidParams = -32602;
    public const int InvalidRequest = -32600;
    public const int MethodNotFound = -32601;
    public const int ParseError = -32700;
    public const int UnsupportedProtocolVersion = -32022;

    public int Code { get; } = code;

    public JsonObject? Details { get; } = details;

    public static ProtocolException CreateUnsupportedVersion(
        string requestedVersion,
        IReadOnlyList<string> supportedVersionList,
        string message)
    {
        return new ProtocolException(
            UnsupportedProtocolVersion,
            message,
            new JsonObject
            {
                ["supported"] = supportedVersionList.ToJsonArray(),
                ["requested"] = requestedVersion
            });
    }
}