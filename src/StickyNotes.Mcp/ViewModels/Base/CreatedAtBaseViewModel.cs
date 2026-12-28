using System.Text.Json.Serialization;

namespace StickyNotes.Mcp.ViewModels.Base;

public abstract record CreatedAtBaseViewModel(Guid Id, [property: JsonIgnore] DateTimeOffset? CreatedAt)
    : BaseViewModel(Id);