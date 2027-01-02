using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
#if SDK || HOSTING
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
#endif
#if HOSTING || HOST || HOSTDATA
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
#endif

#if FLOOR
Console.Error.WriteLine("hi");
#endif
#if JSON
var line = Console.In.ReadLine() ?? "{}";
using var document = JsonDocument.Parse(line);
Console.Out.WriteLine(JsonSerializer.Serialize(new[] { new NoteProbe(Guid.NewGuid(), DateTimeOffset.UtcNow, document.RootElement.GetRawText()) }, ProbeJson.Default.NoteProbeArray));
#endif
#if SDK
var options = new McpServerOptions { ServerInfo = new Implementation { Name = "probe", Version = "1" } };
options.ToolCollection = new McpServerPrimitiveCollection<McpServerTool>
{
    McpServerTool.Create(ProbeTools.Get, new McpServerToolCreateOptions { Name = "get", UseStructuredContent = true, SerializerOptions = ProbeJson.Default.Options })
};
await using var transport = new StdioServerTransport("probe");
await using var server = McpServer.Create(transport, options);
await server.RunAsync();
#endif
#if HOSTING
var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddMcpServer().WithStdioServerTransport().WithTools<ProbeTools>(ProbeJson.Default.Options);
await builder.Build().RunAsync();
#endif

#if NODES || HOST || DATA || HOSTDATA
var request = System.Text.Json.Nodes.JsonNode.Parse(Console.In.ReadLine() ?? "{}")!;
var answer = new System.Text.Json.Nodes.JsonObject { ["id"] = request["id"]?.DeepClone(), ["at"] = DateTimeOffset.UtcNow, ["note"] = Guid.NewGuid() };
Console.Out.WriteLine(answer.ToJsonString());
#endif
#if HOST || HOSTDATA
var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddScoped<ProbeTools>();
await builder.Build().RunAsync();
#endif
#if DATA || HOSTDATA
SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:;Pooling=False");
await connection.OpenAsync();
await using var transaction = await connection.BeginTransactionAsync();
await using var command = connection.CreateCommand();
command.CommandText = "SELECT $a";
command.Parameters.AddWithValue("$a", 5L);
await using var reader = await command.ExecuteReaderAsync();
await reader.ReadAsync();
Console.Out.WriteLine(reader.GetInt64(0));
#endif

public sealed record NoteProbe(Guid Id, DateTimeOffset? UpdatedAt, string? Text);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(NoteProbe[]))]
[JsonSerializable(typeof(IReadOnlyList<NoteProbe>))]
internal sealed partial class ProbeJson : JsonSerializerContext;

#if SDK || HOSTING
[McpServerToolType]
#endif
public sealed class ProbeTools
{
#if SDK || HOSTING
    [McpServerTool(Name = "get", UseStructuredContent = true)]
#endif
    [Description("Gets.")]
    public static Task<IReadOnlyList<NoteProbe>> Get(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<NoteProbe>>(new[] { new NoteProbe(Guid.NewGuid(), DateTimeOffset.UtcNow, "x") });
}
