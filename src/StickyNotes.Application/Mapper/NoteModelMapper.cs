using StickyNotes.Application.Models;
using StickyNotes.Core.Entities;

namespace StickyNotes.Application.Mapper;

internal static class NoteModelMapper
{
    public static NoteModel ToModel(this Note note)
    {
        return new NoteModel(note.Id, note.CreatedAt, note.UpdatedAt, note.DeletedAt, note.Text);
    }
}