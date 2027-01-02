namespace StickyNotes.Mcp.Protocol;

internal static class ProtocolVersion
{
    public const string LatestWithHandshake = "2025-11-25";
    public const string WithRequestMetadata = "2026-07-28";

    public static readonly IReadOnlyList<string> HandshakeList = new[]
    {
        "2024-11-05",
        "2025-03-26",
        "2025-06-18",
        LatestWithHandshake
    };

    public static readonly IReadOnlyList<string> RequestMetadataList = new[] { WithRequestMetadata };

    public static bool IsAfterHandshakes(string version)
    {
        return string.CompareOrdinal(version, WithRequestMetadata) >= 0;
    }
}