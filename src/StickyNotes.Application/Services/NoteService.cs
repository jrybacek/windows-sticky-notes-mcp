using AutoMapper;
using StickyNotes.Application.Interfaces;
using StickyNotes.Application.Models;
using StickyNotes.Core.Repositories;

namespace StickyNotes.Application.Services;

public sealed class NoteService(INoteRepository noteRepository, IMapper mapper) : INoteService
{
    public async Task<IReadOnlyList<NoteModel>> GetActiveNoteList(CancellationToken cancellationToken)
    {
        return mapper.Map<List<NoteModel>>(await noteRepository.GetActiveNoteListAsync(cancellationToken));
    }
}