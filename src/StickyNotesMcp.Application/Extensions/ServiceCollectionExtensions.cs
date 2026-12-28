using Microsoft.Extensions.DependencyInjection;
using StickyNotesMcp.Application.Interfaces;
using StickyNotesMcp.Application.Mapper;
using StickyNotesMcp.Application.Services;

namespace StickyNotesMcp.Application.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddAutoMapper(typeof(ModelMapper).Assembly);
        services.AddScoped<INoteService, NoteService>();
        return services;
    }
}