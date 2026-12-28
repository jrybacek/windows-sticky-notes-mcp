using StickyNotesMcp.Core.Entities;

namespace StickyNotesMcp.Core.Repositories;

public interface INoteRepository
{
    Task<IReadOnlyList<Note>> GetActiveNoteListAsync(CancellationToken cancellationToken);
}