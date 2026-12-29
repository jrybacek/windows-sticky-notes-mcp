using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StickyNotes.Core.Repositories;
using StickyNotes.Core.StickyNotesApp;
using StickyNotes.Infrastructure.Configuration;
using StickyNotes.Infrastructure.Repositories;
using StickyNotes.Infrastructure.StickyNotesApp;

namespace StickyNotes.Infrastructure.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<StickyNotesOptions>(configuration.GetSection(StickyNotesOptions.SectionName));
        services.AddScoped<INoteRepository, NoteRepository>();
        services.AddSingleton<IStickyNotesAppService, StickyNotesAppService>();
        return services;
    }
}