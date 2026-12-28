using StickyNotesMcp.Core.NoteText;
using System.Text.RegularExpressions;

namespace StickyNotesMcp.Infrastructure.NoteText;

public sealed partial class NoteTextCleanerService : INoteTextCleanerService
{
    public string Clean(string? markup)
    {
        if (string.IsNullOrEmpty(markup))
        {
            return string.Empty;
        }

        var text = markup.Replace("\r\n", "\n").Replace('\r', '\n');
        var lineList = ControlWordRegex()
            .Replace(text, " ")
            .Split('\n')
            .Select(l => SpaceRunRegex().Replace(l, " ").Trim());

        return string.Join('\n', lineList).Trim();
    }

    [GeneratedRegex(@"\\[a-zA-Z]+\d*(?:=[^\s\\]+)?")]
    private static partial Regex ControlWordRegex();

    [GeneratedRegex(@"[ \t]{2,}")]
    private static partial Regex SpaceRunRegex();
}