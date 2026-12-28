using StickyNotes.Application.Models.Base;

namespace StickyNotes.Application.Models;

public sealed record NoteModel(
    Guid Id,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset? DeletedAt,
    string? Text) : TrackedBaseModel(Id, CreatedAt, UpdatedAt);