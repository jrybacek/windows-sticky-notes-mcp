using AutoMapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StickyNotesMcp.Application.Extensions;
using StickyNotesMcp.Infrastructure.Extensions;
using StickyNotesMcp.Server.Mapper;

var builder = Host.CreateApplicationBuilder(args);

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
    .WithToolsFromAssembly();

using var host = builder.Build();
host.Services.GetRequiredService<IMapper>().ConfigurationProvider.AssertConfigurationIsValid();
await host.RunAsync();