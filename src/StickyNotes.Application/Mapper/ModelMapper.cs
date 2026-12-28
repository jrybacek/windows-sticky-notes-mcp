using AutoMapper;
using StickyNotes.Application.Models;
using StickyNotes.Application.Models.Base;
using StickyNotes.Core.Entities;
using StickyNotes.Core.Entities.Base;

namespace StickyNotes.Application.Mapper;

internal sealed class ModelMapper : Profile
{
    public ModelMapper()
    {
        // Base models
        CreateMap<BaseEntity, BaseModel>();
        CreateMap<CreatedAtBaseEntity, CreatedAtBaseModel>();
        CreateMap<TrackedBaseEntity, TrackedBaseModel>();

        // Models
        CreateMap<Note, NoteModel>();
    }
}