using StickyNotes.Core.Entities;

namespace StickyNotes.Core.Repositories;

public interface INoteRepository
{
    Task<IReadOnlyList<Note>> GetActiveNoteListAsync(CancellationToken cancellationToken);
}