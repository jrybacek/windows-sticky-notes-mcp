using StickyNotes.Application.Models;
using StickyNotes.Mcp.Mapper;
using StickyNotes.Mcp.ViewModels;

namespace StickyNotes.Mcp.Tests.Mapper;

public class NoteViewModelMapperTests
{
    [Fact]
    public void ToViewModel_CopiesEveryMember()
    {
        var start = DateTimeOffset.UnixEpoch;
        var model = new NoteModel(Guid.NewGuid(), start.AddDays(1), start.AddDays(2), start.AddDays(3), "note");

        var viewModel = model.ToViewModel();

        Assert.All(
            typeof(NoteViewModel).GetProperties(),
            p =>
            {
                Assert.NotNull(p.GetValue(viewModel));
                Assert.Equal(typeof(NoteModel).GetProperty(p.Name)!.GetValue(model), p.GetValue(viewModel));
            });
    }
}