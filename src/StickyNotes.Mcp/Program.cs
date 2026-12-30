using AutoMapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StickyNotes.Application.Extensions;
using StickyNotes.Infrastructure.Extensions;
using StickyNotes.Mcp.Extensions;
using StickyNotes.Mcp.Filters;
using StickyNotes.Mcp.Mapper;

var builder = Host.CreateApplicationBuilder(
    new HostApplicationBuilderSettings
    {
        Args = args,
        ContentRootPath = AppContext.BaseDirectory
    });

builder.ConfigureContainer(
    new DefaultServiceProviderFactory(
        new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        }));

builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddAutoMapper(typeof(ViewModelMapper).Assembly)
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithRequestFilters(f => f.AddCallToolFilter(ToolErrorFilter.ShowNoteErrors))
    .WithStickyNotesTools(builder.Configuration);

using var host = builder.Build();
host.Services.GetRequiredService<IMapper>().ConfigurationProvider.AssertConfigurationIsValid();
await host.RunAsync();