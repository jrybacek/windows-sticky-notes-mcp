using StickyNotesMcp.Core.Entities.Base;
using System.ComponentModel.DataAnnotations.Schema;

namespace StickyNotesMcp.Core.Entities;

[Table("Note")]
public sealed class Note : TrackedBaseEntity
{
    public DateTimeOffset? DeletedAt { get; set; }

    public string? Text { get; set; }

    public static Note Create(string text)
    {
        return new Note { Text = text };
    }
}