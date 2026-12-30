namespace StickyNotes.Core.Repositories;

public sealed class NoteOperationException(string message, Exception? innerException = null)
    : Exception(message, innerException);