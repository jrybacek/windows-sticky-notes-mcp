using AutoMapper;
using StickyNotesMcp.Application.Models;
using StickyNotesMcp.Application.Models.Base;
using StickyNotesMcp.Server.ViewModels;
using StickyNotesMcp.Server.ViewModels.Base;

namespace StickyNotesMcp.Server.Mapper;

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