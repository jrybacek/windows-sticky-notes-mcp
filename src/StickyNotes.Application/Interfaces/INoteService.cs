using StickyNotes.Application.Models;

namespace StickyNotes.Application.Interfaces;

public interface INoteService
{
    Task<NoteModel> Create(string text, CancellationToken cancellationToken);

    Task Delete(Guid id, DateTimeOffset? updatedAt, CancellationToken cancellationToken);

    Task<IReadOnlyList<NoteModel>> GetNoteList(CancellationToken cancellationToken);

    Task<NoteModel> Update(Guid id, string? oldText, string newText, CancellationToken cancellationToken);
}