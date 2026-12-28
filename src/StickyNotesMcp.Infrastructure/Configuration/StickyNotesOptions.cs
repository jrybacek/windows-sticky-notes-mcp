namespace StickyNotesMcp.Infrastructure.Configuration;

public sealed class StickyNotesOptions
{
    public const string SectionName = "StickyNotes";

    public string DatabaseFileName { get; set; } = "plum.sqlite";

    public string? SourceDirectory { get; set; }

    public string ResolveSourceDirectory()
    {
        if (!string.IsNullOrWhiteSpace(SourceDirectory))
        {
            return SourceDirectory;
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Packages",
            "Microsoft.MicrosoftStickyNotes_8wekyb3d8bbwe",
            "LocalState");
    }
}