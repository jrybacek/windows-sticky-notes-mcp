using StickyNotes.Core.Entities.Base;

namespace StickyNotes.Core.Entities;

public sealed class User : BaseEntity
{
    public static User Create()
    {
        return new User();
    }
}