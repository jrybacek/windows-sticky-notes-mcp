using AutoMapper;
using ModelContextProtocol.Server;
using StickyNotesMcp.Application.Interfaces;
using StickyNotesMcp.Server.ViewModels;
using System.ComponentModel;

namespace StickyNotesMcp.Server.Tools;

[McpServerToolType]
public static class StickyNotesTools
{
    [McpServerTool(Name = "get_sticky_notes")]
    [Description(
        "Returns the user's current (non-deleted) Windows Sticky Notes as structured JSON (text + last-updated timestamp), most-recently-updated first. Read-only.")]
    public static async Task<IReadOnlyList<NoteViewModel>> GetStickyNotes(
        INoteService noteService,
        IMapper mapper,
        CancellationToken cancellationToken)
    {
        return mapper.Map<List<NoteViewModel>>(await noteService.GetNoteList(cancellationToken));
    }
}