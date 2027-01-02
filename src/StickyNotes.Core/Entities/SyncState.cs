using StickyNotes.Core.Entities.Base;

namespace StickyNotes.Core.Entities;

public sealed class SyncState : BaseEntity
{
    public string? DeltaToken { get; set; }

    public string? OutboundQueueJson { get; set; }

    public static SyncState Create(string deltaToken, string outboundQueueJson)
    {
        return new SyncState
        {
            DeltaToken = deltaToken,
            OutboundQueueJson = outboundQueueJson
        };
    }
}