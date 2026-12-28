using AutoMapper;
using StickyNotesMcp.Application.Interfaces;
using StickyNotesMcp.Application.Models;
using StickyNotesMcp.Core.Repositories;

namespace StickyNotesMcp.Application.Services;

public sealed class NoteService(INoteRepository noteRepository, IMapper mapper) : INoteService
{
    public async Task<IReadOnlyList<NoteModel>> GetActiveNoteList(CancellationToken cancellationToken)
    {
        return mapper.Map<List<NoteModel>>(await noteRepository.GetActiveNoteListAsync(cancellationToken));
    }
}