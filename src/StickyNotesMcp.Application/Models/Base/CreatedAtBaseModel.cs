namespace StickyNotesMcp.Application.Models.Base;

public abstract record CreatedAtBaseModel(Guid Id, DateTimeOffset? CreatedAt) : BaseModel(Id);