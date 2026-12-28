using StickyNotes.Infrastructure.NoteText;

namespace StickyNotes.Infrastructure.Tests;

public class NoteTextCleanerServiceTests
{
    private readonly NoteTextCleanerService _noteTextCleanerService = new();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\\b\\b0")]
    public void Clean_BlankOrMarkupOnly_ReturnsEmpty(string markup)
    {
        Assert.Equal(string.Empty, _noteTextCleanerService.Clean(markup));
    }

    [Fact]
    public void Clean_NormalizesCarriageReturnsAndCollapsesSpaces()
    {
        const string markup = "\\b first\\b0\r\n\\i  second   word\\i0";

        Assert.Equal("first\nsecond word", _noteTextCleanerService.Clean(markup));
    }

    [Fact]
    public void Clean_PreservesNewlinesBetweenBlocks_AndStripsBullets()
    {
        const string markup = "\\id=aaaa\\b Today\\b0\n\\id=bbbb\\l buy milk";

        Assert.Equal("Today\nbuy milk", _noteTextCleanerService.Clean(markup));
    }

    [Fact]
    public void Clean_StripsControlWordsAndBlockId_KeepsContent()
    {
        const string markup = @"\id=c03705aa-2166-4faa-b653-2db074e21636\b\ul Today\b0\ul0";

        Assert.Equal("Today", _noteTextCleanerService.Clean(markup));
    }
}