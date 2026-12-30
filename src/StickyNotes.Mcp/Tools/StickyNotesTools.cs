using AutoMapper;
using ModelContextProtocol.Server;
using StickyNotes.Application.Interfaces;
using StickyNotes.Mcp.ViewModels;
using System.ComponentModel;

namespace StickyNotes.Mcp.Tools;

[McpServerToolType]
public sealed class StickyNotesTools(INoteService noteService, IMapper mapper)
{
    [McpServerTool(Name = "get_sticky_notes", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Returns the user's current (non-deleted) Windows Sticky Notes as structured JSON (id + text + last-updated timestamp), most-recently-updated first. Read-only.")]
    public async Task<IReadOnlyList<NoteViewModel>> GetStickyNotes(CancellationToken cancellationToken)
    {
        return mapper.Map<List<NoteViewModel>>(await noteService.GetNoteList(cancellationToken));
    }
}