using Microsoft.Extensions.DependencyInjection;
using StickyNotes.Application.Interfaces;
using StickyNotes.Mcp.Mapper;
using StickyNotes.Mcp.Protocol;
using StickyNotes.Mcp.ViewModels;
using System.Text.Json;

namespace StickyNotes.Mcp.Tools;

internal sealed class StickyNotesTools(INoteService noteService)
{
    public static readonly McpTool GetStickyNotesTool = new(
        """
        {
          "name": "get_sticky_notes",
          "description": "Returns the user's current (non-deleted) Windows Sticky Notes as structured JSON (id + text + last-updated timestamp), most-recently-updated first. Read-only.",
          "inputSchema": { "type": "object", "properties": {} },
          "outputSchema": {
            "type": "array",
            "items": {
              "type": "object",
              "properties": {
                "text": { "type": ["string", "null"] },
                "updatedAt": { "type": ["string", "null"], "format": "date-time" },
                "id": { "type": "string", "format": "uuid" }
              },
              "required": ["text", "updatedAt", "id"]
            }
          },
          "annotations": { "openWorldHint": false, "readOnlyHint": true }
        }
        """,
        async (s, _, c) => JsonSerializer.SerializeToNode(
            await s.GetRequiredService<StickyNotesTools>().GetStickyNotes(c),
            ViewModelJsonContext.Default.IReadOnlyListNoteViewModel)!);

    public async Task<IReadOnlyList<NoteViewModel>> GetStickyNotes(CancellationToken cancellationToken)
    {
        return (await noteService.GetNoteList(cancellationToken)).Select(n => n.ToViewModel()).ToList();
    }
}