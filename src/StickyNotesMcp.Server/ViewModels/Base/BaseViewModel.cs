using System.Text.Json.Serialization;

namespace StickyNotesMcp.Server.ViewModels.Base;

public abstract record BaseViewModel([property: JsonIgnore] Guid Id);