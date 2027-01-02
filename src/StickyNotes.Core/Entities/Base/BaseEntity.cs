using System.ComponentModel.DataAnnotations;

namespace StickyNotes.Core.Entities.Base;

public abstract class BaseEntity
{
    [Key]
    public Guid Id { get; init; } = Guid.CreateVersion7();
}