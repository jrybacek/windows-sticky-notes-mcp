namespace StickyNotes.Mcp.Protocol;

internal static class McpMethod
{
    public const string CallTool = "tools/call";
    public const string Cancelled = "notifications/cancelled";
    public const string Discover = "server/discover";
    public const string Initialize = "initialize";
    public const string Listen = "subscriptions/listen";
    public const string ListTools = "tools/list";
    public const string Ping = "ping";
    public const string SetLogLevel = "logging/setLevel";
    public const string SubscribeToResource = "resources/subscribe";
    public const string SubscriptionAcknowledged = "notifications/subscriptions/acknowledged";
    public const string UnsubscribeFromResource = "resources/unsubscribe";
}