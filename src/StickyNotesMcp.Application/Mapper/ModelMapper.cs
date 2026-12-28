using AutoMapper;
using StickyNotesMcp.Application.Models;
using StickyNotesMcp.Application.Models.Base;
using StickyNotesMcp.Core.Entities;
using StickyNotesMcp.Core.Entities.Base;

namespace StickyNotesMcp.Application.Mapper;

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