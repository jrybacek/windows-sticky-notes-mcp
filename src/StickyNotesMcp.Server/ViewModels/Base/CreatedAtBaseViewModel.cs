using System.Text.Json.Serialization;

namespace StickyNotesMcp.Server.ViewModels.Base;

public abstract record CreatedAtBaseViewModel(Guid Id, [property: JsonIgnore] DateTimeOffset? CreatedAt)
    : BaseViewModel(Id);