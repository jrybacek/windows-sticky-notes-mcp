using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StickyNotes.Application.Services;
using StickyNotes.Infrastructure.Configuration;
using StickyNotes.Infrastructure.Repositories;
using StickyNotes.Infrastructure.StickyNotesApp;
using StickyNotes.Mcp;
using StickyNotes.Mcp.Tools;
using System.Text;

var settings = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddEnvironmentVariables()
    .Build();
var section = settings.GetSection(StickyNotesOptions.SectionName);
var configuration = new StickyNotesOptions { SourceDirectory = section["SourceDirectory"] };
configuration.DatabaseFileName = section["DatabaseFileName"] ?? configuration.DatabaseFileName;
var options = Options.Create(configuration);
SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
var app = new StickyNotesAppService(options, NullLogger<StickyNotesAppService>.Instance);
var repository = new NoteRepository(options, app, NullLogger<NoteRepository>.Instance);
var service = new NoteService(repository);
var catalog = new ToolCatalog(section["Mode"], section["AllowChanges"]);
var server = new StdioServer(new StickyNotesTools(service), catalog.AllowChanges ? new StickyNotesWriteTools(service) : null, catalog);
Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = new UTF8Encoding(false);
while (Console.ReadLine() is { } line)
{
    var response = await server.HandleAsync(line, CancellationToken.None);
    if (response is not null)
    {
        await Console.Out.WriteLineAsync(response.ToJsonString());
    }
}
