using AutoMapper;
using StickyNotes.Application.Models;
using StickyNotes.Application.Models.Base;
using StickyNotes.Mcp.ViewModels;
using StickyNotes.Mcp.ViewModels.Base;

namespace StickyNotes.Mcp.Mapper;

internal sealed class ViewModelMapper : Profile
{
    public ViewModelMapper()
    {
        // Base view models
        CreateMap<BaseModel, BaseViewModel>().ReverseMap();
        CreateMap<CreatedAtBaseModel, CreatedAtBaseViewModel>().ReverseMap();
        CreateMap<TrackedBaseModel, TrackedBaseViewModel>().ReverseMap();

        // View models
        CreateMap<NoteModel, NoteViewModel>().ReverseMap();
    }
}