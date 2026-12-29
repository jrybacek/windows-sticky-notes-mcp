using AutoMapper;
using ModelContextProtocol.Server;
using StickyNotes.Application.Interfaces;
using StickyNotes.Mcp.ViewModels;
using System.ComponentModel;

namespace StickyNotes.Mcp.Tools;

[McpServerToolType]
public sealed class StickyNotesTools(INoteService noteService, IMapper mapper)
{
    private const string IdDescription = "The note's id from get_sticky_notes.";

    [McpServerTool(Name = "create_sticky_note", Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Creates a yellow note in the user's Windows Sticky Notes and returns it. Sticky Notes closes and reopens for a second or two.")]
    public async Task<NoteViewModel> CreateStickyNote(
        [Description("The note's plain text.")]
        string text,
        CancellationToken cancellationToken)
    {
        return mapper.Map<NoteViewModel>(await noteService.Create(text, cancellationToken));
    }

    [McpServerTool(Name = "delete_sticky_note", Destructive = true, OpenWorld = false)]
    [Description(
        "Deletes one of the user's Windows Sticky Notes, with its pictures, on every device. Fails without deleting if the note changed since it was read. Sticky Notes closes and reopens for a second or two.")]
    public async Task<string> DeleteStickyNote(
        [Description(IdDescription)] Guid id,
        [Description("The note's updatedAt from get_sticky_notes, exactly as it was returned.")]
        DateTimeOffset? updatedAt,
        CancellationToken cancellationToken)
    {
        await noteService.Delete(id, updatedAt, cancellationToken);
        return "Deleted.";
    }

    [McpServerTool(Name = "edit_sticky_note", Destructive = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Changes or adds text in one of the user's Windows Sticky Notes and returns the note. The rest of the note keeps its formatting, pictures and color. Sticky Notes closes and reopens for a second or two.")]
    public async Task<NoteViewModel> EditStickyNote(
        [Description(IdDescription)] Guid id,
        [Description("The replacement for oldText, or the lines to add. Plain text.")]
        string newText,
        [Description(
            "The text to replace, exactly as get_sticky_notes returned it. It must be part of one line and appear only once in the note. Leave it out to add newText at the end of the note.")]
        string? oldText = null,
        CancellationToken cancellationToken = default)
    {
        return mapper.Map<NoteViewModel>(await noteService.Update(id, oldText, newText, cancellationToken));
    }

    [McpServerTool(Name = "get_sticky_notes", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Returns the user's current (non-deleted) Windows Sticky Notes as structured JSON (id + text + last-updated timestamp), most-recently-updated first. Read-only.")]
    public async Task<IReadOnlyList<NoteViewModel>> GetStickyNotes(CancellationToken cancellationToken)
    {
        return mapper.Map<List<NoteViewModel>>(await noteService.GetNoteList(cancellationToken));
    }
}