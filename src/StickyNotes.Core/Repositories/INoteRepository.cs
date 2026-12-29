using StickyNotes.Core.Entities;

namespace StickyNotes.Core.Repositories;

public interface INoteRepository
{
    Task<Note> CreateNoteAsync(string text, CancellationToken cancellationToken);

    Task DeleteNoteAsync(Guid id, DateTimeOffset? updatedAt, CancellationToken cancellationToken);

    Task<IReadOnlyList<Note>> GetNoteListAsync(CancellationToken cancellationToken);

    Task<Note> UpdateNoteAsync(Guid id, string? oldText, string newText, CancellationToken cancellationToken);
}