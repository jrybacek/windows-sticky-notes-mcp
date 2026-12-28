using StickyNotesMcp.Application.Models.Base;

namespace StickyNotesMcp.Application.Models;

public sealed record NoteModel(
    Guid Id,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset? DeletedAt,
    string? Text) : TrackedBaseModel(Id, CreatedAt, UpdatedAt);