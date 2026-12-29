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
        var lineList = text.ReplaceLineEndings("\n").Split('\n').Select(l => AddBlockId(Escape(l)));
        return string.Join('\n', lineList);
    }

    public static string Replace(string? markup, string oldText, string newText)
    {
        if (oldText.Length == 0 || oldText.Contains('\n') || oldText.Contains('\r'))
        {
            throw new NoteOperationException("oldText must be part of one line. Edit one line at a time.");
        }

        var note = markup ?? string.Empty;
        var tokenList = TokenRegex().Matches(note).ToList();
        var plainText = string.Concat(tokenList.Where(IsCharacter).Select(GetCharacter));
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

        var addedText = newText.ReplaceLineEndings("\n");
        var prefixLength = oldText.AsSpan().CommonPrefixLength(addedText);
        var maxSuffixLength = Math.Min(oldText.Length, addedText.Length) - prefixLength;
        var suffixLength = 0;

        while (suffixLength < maxSuffixLength && oldText[^(suffixLength + 1)] == addedText[^(suffixLength + 1)])
        {
            suffixLength++;
        }

        return ReplaceCharacters(
            note,
            tokenList,
            start + prefixLength,
            prefixLength > 0,
            oldText.Length - prefixLength - suffixLength,
            addedText[prefixLength..^suffixLength]);
    }

    public static string ToPlainText(string? markup)
    {
        var text = string.Concat(TokenRegex().Matches(markup ?? string.Empty).Where(IsCharacter).Select(GetCharacter));
        return string.Join('\n', text.ReplaceLineEndings("\n").Split('\n').Select(l => l.Trim())).Trim();
    }

    private static string AddBlockId(string line)
    {
        return $@"\id={Guid.NewGuid()} {line}";
    }

    private static void AppendText(StringBuilder result, string text)
    {
        if (text.Length > 0 && text[0] is not ('\\' or '\n' or '\r') &&
            EndsWithBareCodeRegex().IsMatch(result.ToString()))
        {
            result.Append(' ');
        }

        result.Append(text);
    }

    [GeneratedRegex(@"(?<!\\)(?:\\\\)*\\(?:id=[^\s\\]+|[a-zA-Z]+\d*)$")]
    private static partial Regex EndsWithBareCodeRegex();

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

    private static string ReplaceCharacters(
        string markup,
        List<Match> tokenList,
        int start,
        bool isAfterOldText,
        int removedCount,
        string addedText)
    {
        var characterList = tokenList.Where(IsCharacter).ToList();
        var from = characterList[Math.Min(start, characterList.Count - 1)].Index;
        var to = from;

        if (removedCount > 0)
        {
            var lastCharacter = characterList[start + removedCount - 1];
            to = lastCharacter.Index + lastCharacter.Length;
        }
        else if (isAfterOldText)
        {
            from = characterList[start - 1].Index + characterList[start - 1].Length;
            to = from;
        }

        var codeList = tokenList.Where(t => !IsCharacter(t) && t.Index > from && t.Index < to).ToList();

        if (codeList.Count > 0 && addedText.Length > 0)
        {
            throw new NoteOperationException(
                "The formatting changes in the middle of that text. Edit each differently formatted part by itself.");
        }

        var lineList = Escape(addedText).Split('\n');
        var addedMarkup = string.Join('\n', lineList.Skip(1).Select(AddBlockId).Prepend(lineList[0]));
        var result = new StringBuilder(markup[..from]);
        AppendText(result, addedMarkup);
        codeList.ForEach(c => result.Append(c.Value));
        AppendText(result, markup[to..]);
        return result.ToString();
    }

    [GeneratedRegex(@"\\(?<character>\\)|\\(?:id=[^\s\\]+|[a-zA-Z]+\d*) ?|(?<character>[\s\S])")]
    private static partial Regex TokenRegex();
}