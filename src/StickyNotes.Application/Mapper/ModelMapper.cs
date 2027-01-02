using StickyNotes.Application.Models;
using StickyNotes.Core.Entities;

namespace StickyNotes.Application.Mapper;

public static class ModelMapper
{
    public static NoteModel ToModel(Note note)
    {
        return new NoteModel(note.Id, note.CreatedAt, note.UpdatedAt, note.DeletedAt, note.Text);
    }

    public static IReadOnlyList<NoteModel> ToModelList(IEnumerable<Note> noteList)
    {
        return noteList.Select(ToModel).ToList();
    }
}
