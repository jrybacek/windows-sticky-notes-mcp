namespace StickyNotesMcp.Core.Entities.Base;

public abstract class CreatedAtBaseEntity : BaseEntity
{
    public DateTimeOffset? CreatedAt { get; set; }
}