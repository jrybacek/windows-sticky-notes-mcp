using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StickyNotes.Mcp.Constants;
using StickyNotes.Mcp.Protocol;
using StickyNotes.Mcp.Tools;

namespace StickyNotes.Mcp.Extensions;

internal static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMcpServer(this IServiceCollection services)
    {
        services.AddSingleton<McpServer>();
        services.AddHostedService<StdioService>();
        return services;
    }

    public static IServiceCollection AddStickyNotesTools(this IServiceCollection services, IConfiguration configuration)
    {
        var mode = GetMode(configuration);
        services.AddScoped<StickyNotesTools>();
        services.AddSingleton(StickyNotesTools.GetStickyNotesTool);

        if (mode.Equals(StickyNotesMode.ReadOnly, StringComparison.OrdinalIgnoreCase))
        {
            return services;
        }

        if (mode.Equals(StickyNotesMode.ReadWrite, StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<StickyNotesWriteTools>();
            services.AddSingleton(StickyNotesWriteTools.CreateStickyNoteTool);
            services.AddSingleton(StickyNotesWriteTools.DeleteStickyNoteTool);
            services.AddSingleton(StickyNotesWriteTools.EditStickyNoteTool);
            return services;
        }

        throw new InvalidOperationException(
            $"StickyNotes:Mode is \"{mode}\". Set it to {StickyNotesMode.ReadOnly} or {StickyNotesMode.ReadWrite}.");
    }

    private static string GetMode(IConfiguration configuration)
    {
        return configuration.GetValue<bool?>("StickyNotes:AllowChanges") switch
        {
            true => StickyNotesMode.ReadWrite,
            false => StickyNotesMode.ReadOnly,
            null => configuration["StickyNotes:Mode"] ?? StickyNotesMode.ReadOnly
        };
    }
}