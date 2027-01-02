using StickyNotes.Core.Entities.Base;

namespace StickyNotes.Core.Entities;

public sealed class Note : TrackedBaseEntity
{
    public DateTimeOffset? DeletedAt { get; set; }

    public bool? IsFutureNote { get; set; }

    public bool? IsOpen { get; set; }

    public Guid? ParentId { get; set; }

    public string? RemoteId { get; set; }

    public string? Text { get; set; }

    public string? Theme { get; set; }

    public static Note Create(string text)
    {
        return new Note { Text = text };
    }
}