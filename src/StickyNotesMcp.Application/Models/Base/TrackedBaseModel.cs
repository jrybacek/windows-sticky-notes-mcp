namespace StickyNotesMcp.Application.Models.Base;

public abstract record TrackedBaseModel(Guid Id, DateTimeOffset? CreatedAt, DateTimeOffset? UpdatedAt)
    : CreatedAtBaseModel(Id, CreatedAt);