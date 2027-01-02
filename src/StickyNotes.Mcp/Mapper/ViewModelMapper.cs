using StickyNotes.Application.Models;
using StickyNotes.Mcp.ViewModels;

namespace StickyNotes.Mcp.Mapper;

public static class ViewModelMapper
{
    public static NoteViewModel ToViewModel(NoteModel model)
    {
        return new NoteViewModel(model.Id, model.CreatedAt, model.UpdatedAt, model.DeletedAt, model.Text);
    }

    public static IReadOnlyList<NoteViewModel> ToViewModelList(IEnumerable<NoteModel> modelList)
    {
        return modelList.Select(ToViewModel).ToList();
    }
}
