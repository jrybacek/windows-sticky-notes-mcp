using System.Text.Json.Serialization;

namespace StickyNotes.Mcp.ViewModels.Base;

public abstract record BaseViewModel([property: JsonIgnore] Guid Id);