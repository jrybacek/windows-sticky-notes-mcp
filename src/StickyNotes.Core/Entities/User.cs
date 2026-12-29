using StickyNotes.Core.Entities.Base;
using System.ComponentModel.DataAnnotations.Schema;

namespace StickyNotes.Core.Entities;

[Table("User")]
public sealed class User : BaseEntity
{
    public static User Create()
    {
        return new User();
    }
}