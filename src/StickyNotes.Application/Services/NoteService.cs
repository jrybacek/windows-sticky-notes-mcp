using StickyNotes.Core.Entities;
using StickyNotes.Application.Interfaces;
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

        return Map(await noteRepository.CreateNoteAsync(text, cancellationToken));
    }

    private static NoteModel Map(Note note)
    {
        return new NoteModel(note.Id, note.CreatedAt, note.UpdatedAt, note.DeletedAt, note.Text);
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
            .OrderByDescending(n => n.UpdatedAt)
            .ToList();
        return sortedNoteList.Select(Map).ToList();
    }

    public async Task<NoteModel> Update(
        Guid id,
        string? oldText,
        string newText,
        CancellationToken cancellationToken)
    {
        return Map(
            await noteRepository.UpdateNoteAsync(id, oldText, newText, cancellationToken));
    }
}