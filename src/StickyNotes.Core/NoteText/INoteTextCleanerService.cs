namespace StickyNotes.Core.NoteText;

public interface INoteTextCleanerService
{
    string Clean(string? markup);
}