using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StickyNotesMcp.Core.NoteText;
using StickyNotesMcp.Core.Repositories;
using StickyNotesMcp.Infrastructure.Configuration;
using StickyNotesMcp.Infrastructure.NoteText;
using StickyNotesMcp.Infrastructure.Repositories;

namespace StickyNotesMcp.Infrastructure.Extensions;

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