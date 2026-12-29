using StickyNotes.Core.Repositories;
using System.Text;
using System.Text.RegularExpressions;

namespace StickyNotes.Infrastructure.Formatting;

internal static partial class NoteMarkup
{
    public static string Append(string? markup, string text)
    {
        if (string.IsNullOrEmpty(markup))
        {
            return FromPlainText(text);
        }

        return $"{markup}\n{FromPlainText(text)}";
    }

    public static string FromPlainText(string text)
    {
        var lineList = text.ReplaceLineEndings("\n").Split('\n').Select(l => $@"\id={Guid.NewGuid()} {Escape(l)}");
        return string.Join('\n', lineList);
    }

    public static string Replace(string? markup, string oldText, string newText)
    {
        if (oldText.Length == 0 || oldText.Contains('\n') || oldText.Contains('\r'))
        {
            throw new NoteOperationException("oldText must be part of one line. Edit one line at a time.");
        }

        var note = markup ?? string.Empty;
        var characterList = TokenRegex().Matches(note).Where(IsCharacter).ToList();
        var plainText = string.Concat(characterList.Select(GetCharacter));
        var start = plainText.IndexOf(oldText, StringComparison.Ordinal);

        if (start < 0)
        {
            throw new NoteOperationException("The note doesn't contain that oldText. Read the notes again.");
        }

        if (plainText.IndexOf(oldText, start + 1, StringComparison.Ordinal) >= 0)
        {
            throw new NoteOperationException(
                "The note contains that oldText more than once. Use a longer piece of the line.");
        }

        var result = new StringBuilder(note[..characterList[start].Index]);
        result.Append(Escape(newText).Replace("\n", $"\n\\id={Guid.NewGuid()} "));
        var position = characterList[start].Index;

        foreach (var character in characterList.Skip(start).Take(oldText.Length))
        {
            result.Append(note, position, character.Index - position);
            position = character.Index + character.Length;
        }

        return result.Append(note, position, note.Length - position).ToString();
    }

    public static string ToPlainText(string? markup)
    {
        var text = string.Concat(TokenRegex().Matches(markup ?? string.Empty).Where(IsCharacter).Select(GetCharacter));
        return string.Join('\n', text.ReplaceLineEndings("\n").Split('\n').Select(l => l.Trim())).Trim();
    }

    private static string Escape(string text)
    {
        return text.ReplaceLineEndings("\n").Replace(@"\", @"\\");
    }

    private static string GetCharacter(Match token)
    {
        return token.Groups["character"].Value;
    }

    private static bool IsCharacter(Match token)
    {
        return token.Groups["character"].Success;
    }

    [GeneratedRegex(@"\\(?<character>\\)|\\[a-zA-Z]+\d*(?:=[^\s\\]+)? ?|(?<character>[\s\S])")]
    private static partial Regex TokenRegex();
}