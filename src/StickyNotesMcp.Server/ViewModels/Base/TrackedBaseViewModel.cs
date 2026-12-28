namespace StickyNotesMcp.Server.ViewModels.Base;

public abstract record TrackedBaseViewModel(Guid Id, DateTimeOffset? CreatedAt, DateTimeOffset? UpdatedAt)
    : CreatedAtBaseViewModel(Id, CreatedAt);