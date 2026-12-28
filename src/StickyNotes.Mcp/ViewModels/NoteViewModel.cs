using StickyNotes.Mcp.ViewModels.Base;
using System.Text.Json.Serialization;

namespace StickyNotes.Mcp.ViewModels;

public sealed record NoteViewModel(
    Guid Id,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? UpdatedAt,
    [property: JsonIgnore] DateTimeOffset? DeletedAt,
    string? Text) : TrackedBaseViewModel(Id, CreatedAt, UpdatedAt);