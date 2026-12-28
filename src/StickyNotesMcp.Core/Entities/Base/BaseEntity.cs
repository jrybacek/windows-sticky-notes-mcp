using System.ComponentModel.DataAnnotations;

namespace StickyNotesMcp.Core.Entities.Base;

public abstract class BaseEntity
{
    [Key]
    public Guid Id { get; private init; } = Guid.CreateVersion7();
}