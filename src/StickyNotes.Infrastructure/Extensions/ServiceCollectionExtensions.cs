using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StickyNotes.Core.NoteText;
using StickyNotes.Core.Repositories;
using StickyNotes.Infrastructure.Configuration;
using StickyNotes.Infrastructure.NoteText;
using StickyNotes.Infrastructure.Repositories;

namespace StickyNotes.Infrastructure.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<StickyNotesOptions>(configuration.GetSection(StickyNotesOptions.SectionName));
        services.AddScoped<INoteRepository, NoteRepository>();
        services.AddScoped<INoteTextCleanerService, NoteTextCleanerService>();
        return services;
    }
}