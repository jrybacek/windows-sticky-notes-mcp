using Microsoft.Extensions.Options;
using StickyNotes.Application.Services;
using StickyNotes.Infrastructure.Repositories;
using StickyNotes.Infrastructure.StickyNotesApp;
using StickyNotes.Mcp.Configuration;
using StickyNotes.Mcp.Constants;
using StickyNotes.Mcp.Logging;
using StickyNotes.Mcp.Protocol;
using StickyNotes.Mcp.Tools;

var configuration = StickyNotesConfigurationLoader.LoadDefault(args);
var logLock = new Lock();
var options = Options.Create(configuration.Options);
var appService = new StickyNotesAppService(
    options,
    new StderrLogger<StickyNotesAppService>(Console.Error, logLock));
var noteRepository = new NoteRepository(
    options,
    appService,
    new StderrLogger<NoteRepository>(Console.Error, logLock));
var noteService = new NoteService(noteRepository);
var readTools = new StickyNotesTools(noteService);
var writeTools = configuration.Mode.Equals(StickyNotesMode.ReadWrite, StringComparison.OrdinalIgnoreCase)
    ? new StickyNotesWriteTools(noteService)
    : null;
var toolRegistry = new McpToolRegistry(configuration.Mode, readTools, writeTools);
var serverVersion = typeof(McpStdioServer).Assembly.GetName().Version?.ToString() ?? "0.0.0.0";
using var server = new McpStdioServer(
    toolRegistry,
    new StderrLogger<McpStdioServer>(Console.Error, logLock),
    serverVersion);

using var cancellationTokenSource = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellationTokenSource.Cancel();
};

await server.RunAsync(Console.OpenStandardInput(), Console.OpenStandardOutput(), cancellationTokenSource.Token);
