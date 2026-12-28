namespace StickyNotesMcp.Core.Entities.Base;

public abstract class TrackedBaseEntity : CreatedAtBaseEntity
{
    public DateTimeOffset? UpdatedAt { get; set; }
}