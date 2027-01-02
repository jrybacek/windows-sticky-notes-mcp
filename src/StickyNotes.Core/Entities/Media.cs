using StickyNotes.Core.Entities.Base;

namespace StickyNotes.Core.Entities;

public sealed class Media : BaseEntity
{
    public string? LocalFileRelativePath { get; set; }

    public Guid? ParentId { get; set; }

    public static Media Create(Guid noteId, string localFileRelativePath)
    {
        return new Media
        {
            LocalFileRelativePath = localFileRelativePath,
            ParentId = noteId
        };
    }
}