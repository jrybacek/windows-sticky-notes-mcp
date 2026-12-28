using Microsoft.Extensions.DependencyInjection;
using StickyNotes.Application.Interfaces;
using StickyNotes.Application.Mapper;
using StickyNotes.Application.Services;

namespace StickyNotes.Application.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddAutoMapper(typeof(ModelMapper).Assembly);
        services.AddScoped<INoteService, NoteService>();
        return services;
    }
}