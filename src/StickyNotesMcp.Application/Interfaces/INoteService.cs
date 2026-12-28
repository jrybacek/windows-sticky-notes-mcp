using StickyNotesMcp.Application.Models;

namespace StickyNotesMcp.Application.Interfaces;

public interface INoteService
{
    Task<IReadOnlyList<NoteModel>> GetActiveNoteList(CancellationToken cancellationToken);
}