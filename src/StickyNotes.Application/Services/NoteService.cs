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

        return ModelMapper.ToModel(await noteRepository.CreateNoteAsync(text, cancellationToken));
    }

    public Task Delete(Guid id, DateTimeOffset updatedAt, CancellationToken cancellationToken)
    {
        return noteRepository.DeleteNoteAsync(id, updatedAt, cancellationToken);
    }

    public async Task<IReadOnlyList<NoteModel>> GetNoteList(CancellationToken cancellationToken)
    {
        var noteList = await noteRepository.GetNoteListAsync(cancellationToken);
        var sortedNoteList = noteList
            .Where(n => !string.IsNullOrWhiteSpace(n.Text))
            .OrderByDescending(n => n.UpdatedAt);
        return ModelMapper.ToModelList(sortedNoteList);
    }

    public async Task<NoteModel> Update(
        Guid id,
        string? oldText,
        string newText,
        CancellationToken cancellationToken)
    {
        return ModelMapper.ToModel(
            await noteRepository.UpdateNoteAsync(id, oldText, newText, cancellationToken));
    }
}
