using Microsoft.Extensions.DependencyInjection;
using StickyNotes.Application.Interfaces;
using StickyNotes.Application.Services;

namespace StickyNotes.Application.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<INoteService, NoteService>();
        return services;
    }
}