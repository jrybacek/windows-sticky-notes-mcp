using System.Text.Json;
using System.Text.Json.Serialization;

namespace StickyNotes.Mcp.ViewModels;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, GenerationMode = JsonSourceGenerationMode.Serialization)]
[JsonSerializable(typeof(IReadOnlyList<NoteViewModel>))]
internal sealed partial class ViewModelJsonContext : JsonSerializerContext;