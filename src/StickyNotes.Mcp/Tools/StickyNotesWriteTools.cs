using Microsoft.Extensions.DependencyInjection;
using StickyNotes.Application.Interfaces;
using StickyNotes.Mcp.Mapper;
using StickyNotes.Mcp.Protocol;
using StickyNotes.Mcp.ViewModels;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace StickyNotes.Mcp.Tools;

internal sealed class StickyNotesWriteTools(INoteService noteService)
{
    public static readonly McpTool CreateStickyNoteTool = new(
        """
        {
          "name": "create_sticky_note",
          "description": "Creates a yellow note in the user's Windows Sticky Notes and returns it. Sticky Notes closes and reopens for a second or two.",
          "inputSchema": {
            "type": "object",
            "properties": {
              "text": { "description": "The note's plain text.", "type": "string" }
            },
            "required": ["text"]
          },
          "outputSchema": {
            "type": "object",
            "properties": {
              "text": { "type": ["string", "null"] },
              "updatedAt": { "type": ["string", "null"], "format": "date-time" },
              "id": { "type": "string", "format": "uuid" }
            },
            "required": ["text", "updatedAt", "id"]
          },
          "annotations": { "destructiveHint": false, "openWorldHint": false }
        }
        """,
        async (s, a, c) => ToJson(
            await s.GetRequiredService<StickyNotesWriteTools>().CreateStickyNote(a.GetText("text"), c)));

    public static readonly McpTool DeleteStickyNoteTool = new(
        """
        {
          "name": "delete_sticky_note",
          "description": "Deletes one of the user's Windows Sticky Notes, with its pictures, on every device. Fails without deleting if the note changed since it was read. Sticky Notes closes and reopens for a second or two.",
          "inputSchema": {
            "type": "object",
            "properties": {
              "id": { "description": "The note's id from get_sticky_notes.", "type": "string", "format": "uuid" },
              "updatedAt": {
                "description": "The note's updatedAt from get_sticky_notes, exactly as it was returned.",
                "type": "string",
                "format": "date-time"
              }
            },
            "required": ["id", "updatedAt"]
          },
          "annotations": { "destructiveHint": true, "openWorldHint": false }
        }
        """,
        async (s, a, c) => await s.GetRequiredService<StickyNotesWriteTools>()
            .DeleteStickyNote(a.GetGuid("id"), a.GetTime("updatedAt"), c));

    public static readonly McpTool EditStickyNoteTool = new(
        """
        {
          "name": "edit_sticky_note",
          "description": "Changes or adds text in one of the user's Windows Sticky Notes and returns the note. The rest of the note keeps its formatting, pictures and color. Sticky Notes closes and reopens for a second or two.",
          "inputSchema": {
            "type": "object",
            "properties": {
              "id": { "description": "The note's id from get_sticky_notes.", "type": "string", "format": "uuid" },
              "newText": {
                "description": "The replacement for oldText, or the lines to add. Plain text.",
                "type": "string"
              },
              "oldText": {
                "description": "The text to replace, exactly as get_sticky_notes returned it. It must be part of one line and appear only once in the note. Leave it out to add newText at the end of the note.",
                "type": ["string", "null"],
                "default": null
              }
            },
            "required": ["id", "newText"]
          },
          "outputSchema": {
            "type": "object",
            "properties": {
              "text": { "type": ["string", "null"] },
              "updatedAt": { "type": ["string", "null"], "format": "date-time" },
              "id": { "type": "string", "format": "uuid" }
            },
            "required": ["text", "updatedAt", "id"]
          },
          "annotations": { "destructiveHint": true, "openWorldHint": false }
        }
        """,
        async (s, a, c) => ToJson(
            await s.GetRequiredService<StickyNotesWriteTools>()
                .EditStickyNote(a.GetGuid("id"), a.GetText("newText"), a.GetOptionalText("oldText"), c)));

    public async Task<NoteViewModel> CreateStickyNote(string text, CancellationToken cancellationToken)
    {
        return (await noteService.Create(text, cancellationToken)).ToViewModel();
    }

    public async Task<string> DeleteStickyNote(
        Guid id,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken)
    {
        await noteService.Delete(id, updatedAt, cancellationToken);
        return "Deleted.";
    }

    public async Task<NoteViewModel> EditStickyNote(
        Guid id,
        string newText,
        string? oldText,
        CancellationToken cancellationToken)
    {
        return (await noteService.Update(id, oldText, newText, cancellationToken)).ToViewModel();
    }

    private static JsonNode ToJson(NoteViewModel note)
    {
        return JsonSerializer.SerializeToNode(note, ViewModelJsonContext.Default.NoteViewModel)!;
    }
}