using StickyNotes.Core.Repositories;
using StickyNotes.Infrastructure.Formatting;
using System.Text.RegularExpressions;

namespace StickyNotes.Infrastructure.Tests.Formatting;

public class NoteMarkupTests
{
    [Fact]
    public void Append_KeepsTheNoteAndStartsANewLine()
    {
        var markup = NoteMarkup.Append(@"\id=a \b bold\b0  word", "C:\\temp\nlast");

        Assert.Equal("\\id=a \\b bold\\b0  word\n\\id=NEW C:\\\\temp\n\\id=NEW last", HideNewIds(markup));
    }

    [Theory]
    [InlineData(@"\id=a one \b bold\b0  word", "bold", "new", @"\id=a one \b new\b0  word")]
    [InlineData(@"\id=a one \b bold\b0  word", "one bold word", "one bold words", @"\id=a one \b bold\b0  words")]
    [InlineData(@"\id=a one \b bold\b0  word", "e bold w", "", @"\id=a on\b \b0 ord")]
    [InlineData(@"\id=a \b\\x\b0 y", @"\x", "new", @"\id=a \b new\b0 y")]
    [InlineData(@"\id=a \b(a)b\b0", "(a)", "", @"\id=a \b b\b0")]
    [InlineData(@"\id=a \b=\b0", "=", "=1", @"\id=a \b=1\b0")]
    [InlineData(@"\id=a one \b bold\b0", "bold", "very bold", @"\id=a one \b very bold\b0")]
    [InlineData("\\id=a one\n\\id=b\\l milk", "milk", "oat milk", "\\id=a one\n\\id=b\\l oat milk")]
    [InlineData(@"\id=a C:\\temp", @"C:\temp", @"D:\b", @"\id=a D:\\b")]
    [InlineData(@"\id=a\l milk", "milk", "milk\neggs", "\\id=a\\l milk\n\\id=NEW eggs")]
    [InlineData(@"\id=a buy milk", " milk", "", @"\id=a buy")]
    public void Replace_ChangesOnlyThatText(string markup, string oldText, string newText, string expectedMarkup)
    {
        Assert.Equal(expectedMarkup, HideNewIds(NoteMarkup.Replace(markup, oldText, newText)));
    }

    [Fact]
    public void Replace_FormattingChangesInTheMiddle_Throws()
    {
        Assert.Throws<NoteOperationException>(() =>
            NoteMarkup.Replace(@"\id=a one \b bold\b0  word", "one bold", "new"));
    }

    [Fact]
    public void Replace_SeveralLines_GivesEachItsOwnId()
    {
        var markup = NoteMarkup.Replace(@"\id=a milk", "milk", "milk\neggs\nbread");

        Assert.Equal(3, Regex.Matches(markup, @"\\id=(\S+)").Select(m => m.Groups[1].Value).Distinct().Count());
    }

    [Theory]
    [InlineData("eggs")]
    [InlineData("milk")]
    [InlineData("b0")]
    [InlineData("milk\nmilk")]
    [InlineData("")]
    public void Replace_UnclearText_Throws(string oldText)
    {
        const string markup = "\\id=a \\b milk\\b0 \n\\id=b milk";

        Assert.Throws<NoteOperationException>(() => NoteMarkup.Replace(markup, oldText, "new"));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    [InlineData(@"\b\b0", "")]
    [InlineData(@"\id=c03705aa-2166-4faa-b653-2db074e21636\b\ul Today\b0\ul0", "Today")]
    [InlineData("\\b first\\b0\r\n\\i second  word\\i0", "first\nsecond  word")]
    [InlineData("\\id=aaaa \\b Today\\b0 \n\\id=bbbb\\l buy milk", "Today\nbuy milk")]
    [InlineData(@"\id=a C:\\temp\\new \\b0", @"C:\temp\new \b0")]
    public void ToPlainText_RemovesOnlyFormattingCodes(string? markup, string expectedText)
    {
        Assert.Equal(expectedText, NoteMarkup.ToPlainText(markup));
    }

    private static string HideNewIds(string markup)
    {
        return Regex.Replace(markup, "[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}", "NEW");
    }
}