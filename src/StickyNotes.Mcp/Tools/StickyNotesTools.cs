using StickyNotes.Application.Interfaces;
using StickyNotes.Mcp.ViewModels;

namespace StickyNotes.Mcp.Tools;

public sealed class StickyNotesTools(INoteService noteService)
{
    public async Task<IReadOnlyList<NoteViewModel>> GetStickyNotes(CancellationToken cancellationToken)
    {
        var notes = await noteService.GetNoteList(cancellationToken);
        return notes.Select(NoteViewModel.FromModel).ToList();
    }
}