using StickyNotes.Application.Models;

namespace StickyNotes.Application.Interfaces;

public interface INoteService
{
    Task<IReadOnlyList<NoteModel>> GetNoteList(CancellationToken cancellationToken);
}