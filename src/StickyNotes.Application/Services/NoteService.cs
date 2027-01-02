using StickyNotes.Application.Interfaces;
using StickyNotes.Application.Mapper;
using StickyNotes.Application.Models;
using StickyNotes.Core.Repositories;

namespace StickyNotes.Application.Services;

public sealed class NoteService(INoteRepository noteRepository) : INoteService
{
    public async Task<NoteModel> Create(string text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new NoteOperationException("A new note needs text.");
        }

        return (await noteRepository.CreateNoteAsync(text, cancellationToken)).ToModel();
    }

    public Task Delete(Guid id, DateTimeOffset updatedAt, CancellationToken cancellationToken)
    {
        return noteRepository.DeleteNoteAsync(id, updatedAt, cancellationToken);
    }

    public async Task<IReadOnlyList<NoteModel>> GetNoteList(CancellationToken cancellationToken)
    {
        var noteList = await noteRepository.GetNoteListAsync(cancellationToken);
        return noteList
            .Where(n => !string.IsNullOrWhiteSpace(n.Text))
            .OrderByDescending(n => n.UpdatedAt)
            .Select(n => n.ToModel())
            .ToList();
    }

    public async Task<NoteModel> Update(
        Guid id,
        string? oldText,
        string newText,
        CancellationToken cancellationToken)
    {
        return (await noteRepository.UpdateNoteAsync(id, oldText, newText, cancellationToken)).ToModel();
    }
}