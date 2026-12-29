using StickyNotes.Core.Entities.Base;
using System.ComponentModel.DataAnnotations.Schema;

namespace StickyNotes.Core.Entities;

[Table("SyncState")]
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