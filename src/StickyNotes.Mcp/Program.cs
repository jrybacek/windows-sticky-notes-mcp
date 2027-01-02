using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StickyNotes.Application.Extensions;
using StickyNotes.Infrastructure.Extensions;
using StickyNotes.Mcp.Extensions;

var configuration = new ConfigurationManager();
configuration.AddEnvironmentVariables("DOTNET_").AddCommandLine(args);

var builder = Host.CreateEmptyApplicationBuilder(
    new HostApplicationBuilderSettings
    {
        Configuration = configuration,
        ContentRootPath = AppContext.BaseDirectory
    });

builder.Configuration
    .AddJsonFile("appsettings.json", true, false)
    .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", true, false)
    .AddEnvironmentVariables()
    .AddCommandLine(args);

builder.ConfigureContainer(
    new DefaultServiceProviderFactory(
        new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        }));

builder.Logging
    .AddConfiguration(builder.Configuration.GetSection("Logging"))
    .AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddMcpServer()
    .AddStickyNotesTools(builder.Configuration);

using var host = builder.Build();
await host.RunAsync();