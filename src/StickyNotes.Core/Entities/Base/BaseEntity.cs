namespace StickyNotes.Core.Entities.Base;

public abstract class BaseEntity
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
}