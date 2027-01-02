using StickyNotes.Application.Interfaces;
using StickyNotes.Mcp.Mapper;
using StickyNotes.Mcp.ViewModels;

namespace StickyNotes.Mcp.Tools;

public sealed class StickyNotesTools(INoteService noteService)
{
    public async Task<IReadOnlyList<NoteViewModel>> GetStickyNotes(CancellationToken cancellationToken)
    {
        return ViewModelMapper.ToViewModelList(await noteService.GetNoteList(cancellationToken));
    }
}
