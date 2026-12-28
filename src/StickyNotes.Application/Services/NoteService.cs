using AutoMapper;
using StickyNotes.Application.Interfaces;
using StickyNotes.Application.Models;
using StickyNotes.Core.Repositories;

namespace StickyNotes.Application.Services;

public sealed class NoteService(INoteRepository noteRepository, IMapper mapper) : INoteService
{
    public async Task<IReadOnlyList<NoteModel>> GetActiveNoteList(CancellationToken cancellationToken)
    {
        var noteList = await noteRepository.GetActiveNoteListAsync(cancellationToken);
        var sortedNoteList = noteList
            .Where(n => !string.IsNullOrWhiteSpace(n.Text))
            .OrderByDescending(n => n.UpdatedAt)
            .ToList();
        return mapper.Map<List<NoteModel>>(sortedNoteList);
    }
}