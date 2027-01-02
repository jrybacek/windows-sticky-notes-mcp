using StickyNotes.Application.Interfaces;
using StickyNotes.Mcp.Mapper;
using StickyNotes.Mcp.ViewModels;

namespace StickyNotes.Mcp.Tools;

public sealed class StickyNotesWriteTools(INoteService noteService)
{
    public async Task<NoteViewModel> CreateStickyNote(string text, CancellationToken cancellationToken)
    {
        return ViewModelMapper.ToViewModel(await noteService.Create(text, cancellationToken));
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
        string? oldText = null,
        CancellationToken cancellationToken = default)
    {
        return ViewModelMapper.ToViewModel(await noteService.Update(id, oldText, newText, cancellationToken));
    }
}
