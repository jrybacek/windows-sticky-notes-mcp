using StickyNotes.Application.Models;
using StickyNotes.Mcp.ViewModels;

namespace StickyNotes.Mcp.Mapper;

internal static class NoteViewModelMapper
{
    public static NoteViewModel ToViewModel(this NoteModel note)
    {
        return new NoteViewModel(note.Id, note.CreatedAt, note.UpdatedAt, note.DeletedAt, note.Text);
    }
}