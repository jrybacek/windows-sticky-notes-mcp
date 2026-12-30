namespace StickyNotes.Core.StickyNotesApp;

public interface IStickyNotesAppService
{
    Task RunWhileClosedAsync(Func<Task> action, CancellationToken cancellationToken);
}