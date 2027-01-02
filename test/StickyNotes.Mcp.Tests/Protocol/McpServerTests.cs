using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StickyNotes.Application.Interfaces;
using StickyNotes.Application.Models;
using StickyNotes.Core.Repositories;
using StickyNotes.Mcp.Protocol;
using StickyNotes.Mcp.Tools;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace StickyNotes.Mcp.Tests.Protocol;

public class McpServerTests
{
    private const string Metadata =
        """
        "_meta":{"io.modelcontextprotocol/protocolVersion":"2026-07-28","io.modelcontextprotocol/clientCapabilities":{}}
        """;

    private const string NoNotifications = "\"notifications\":{}";

    private readonly FakeNoteService _noteService = new();

    [Fact]
    public async Task CallTool_BadArguments_GivesNoDetails()
    {
        var answer = await AskAsync(Call("edit_sticky_note", """{"id":"not an id","newText":"a"}"""));

        Assert.True(answer["result"]!["isError"]!.GetValue<bool>());
        Assert.Equal("An error occurred invoking 'edit_sticky_note'.", GetText(answer));
    }

    [Fact]
    public async Task CallTool_Delete_ReturnsPlainText()
    {
        var id = Guid.NewGuid();

        var answer = await AskAsync(
            Call("delete_sticky_note", $$"""{"id":"{{id}}","updatedAt":"2024-04-29T15:06:40.1234567+00:00"}"""));

        Assert.Equal("""{"content":[{"type":"text","text":"Deleted."}]}""", answer["result"]!.ToJsonString());
        Assert.Equal((id, 638500000001234567), _noteService.Deleted);
    }

    [Fact]
    public async Task CallTool_Edit_PassesTheArguments()
    {
        var id = Guid.NewGuid();

        var answer = await AskAsync(Call("edit_sticky_note", $$"""{"id":"{{id}}","newText":"new","oldText":"old"}"""));
        await AskAsync(Call("edit_sticky_note", $$"""{"id":"{{id}}","newText":"more"}"""));

        Assert.Equal(new[] { (id, "old", "new"), (id, null, "more") }, _noteService.UpdatedList);
        Assert.Equal(id.ToString(), answer["result"]!["structuredContent"]!["id"]!.GetValue<string>());
        Assert.Equal($$"""{"text":"new","updatedAt":"1970-01-01T00:00:00+00:00","id":"{{id}}"}""", GetText(answer));
    }

    [Fact]
    public async Task CallTool_NoteOperationException_ShowsTheReason()
    {
        var answer = await AskAsync(Call("create_sticky_note", """{"text":""}"""));

        Assert.Equal("An error occurred invoking 'create_sticky_note': A new note needs text.", GetText(answer));
    }

    [Theory]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"nope"}}""", -32602)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{}}""", -32603)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"nope"}""", -32601)]
    [InlineData("""{"jsonrpc":"1.0","id":1,"method":"ping"}""", -32700)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"server/discover"}""", -32602)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}""", -32603)]
    public async Task Errors_HaveTheRightCode(string request, int code)
    {
        Assert.Equal(code, (await AskAsync(request))["error"]!["code"]!.GetValue<int>());
    }

    [Fact]
    public async Task GetStickyNotes_WrapsTheListOnlyForOldClients()
    {
        var oldAnswer = await AskAsync(Call("get_sticky_notes", "{}"));
        var newAnswer = await AskAsync(Call("get_sticky_notes", "{}", $",{Metadata}"));

        Assert.Single(oldAnswer["result"]!["structuredContent"]!["result"]!.AsArray());
        Assert.Single(newAnswer["result"]!["structuredContent"]!.AsArray());
        Assert.Equal("complete", newAnswer["result"]!["resultType"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("2024-11-05", "2024-11-05")]
    [InlineData("2025-06-18", "2025-06-18")]
    [InlineData("1999-01-01", "2025-11-25")]
    public async Task Initialize_AgreesOnAVersion(string requested, string expected)
    {
        var answer = await AskAsync(Initialize(requested));

        Assert.Equal(expected, answer["result"]!["protocolVersion"]!.GetValue<string>());
        Assert.Equal("StickyNotesMcp", answer["result"]!["serverInfo"]!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task Initialize_NewerRevision_ListsTheSupportedOnes()
    {
        var error = (await AskAsync(Initialize("2026-07-28")))["error"]!;

        Assert.Equal(-32022, error["code"]!.GetValue<int>());
        Assert.Equal(4, error["data"]!["supported"]!.AsArray().Count);
    }

    [Fact]
    public async Task Run_CancelledCall_StopsItAndAnswersNothing()
    {
        _noteService.WaitsForever = true;
        var input = new ChannelReaderInput();
        await using var output = new StringWriter();
        using var provider = CreateServices();
        using var server = CreateServer(provider);

        var run = server.RunAsync(input, output, CancellationToken.None);
        input.Write(Call("get_sticky_notes", "{}"));
        await _noteService.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        input.Write("""{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":1}}""");
        input.Complete();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Empty(output.ToString());
    }

    [Fact]
    public async Task Run_Stopped_WaitsForARunningCall()
    {
        _noteService.Unfinished = new TaskCompletionSource();
        using var stop = new CancellationTokenSource();
        var input = new ChannelReaderInput();
        await using var output = new StringWriter();
        using var provider = CreateServices();
        using var server = CreateServer(provider);

        var run = server.RunAsync(input, output, stop.Token);
        input.Write(Call("get_sticky_notes", "{}"));
        await _noteService.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await stop.CancelAsync();
        await Task.Delay(200);

        Assert.False(run.IsCompleted);
        _noteService.Unfinished.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task Run_IgnoresNotificationsBlankLinesAndNonsense()
    {
        var answerList = await AskAllAsync(
            "",
            "not json",
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
            """{"jsonrpc":"2.0","id":null,"method":"ping"}""",
            """{"jsonrpc":"2.0","id":"a","method":"ping"}""");

        Assert.Equal("""{"result":{},"id":"a","jsonrpc":"2.0"}""", Assert.Single(answerList).ToJsonString());
    }

    [Fact]
    public async Task Run_MetadataRevision_StaysSelected()
    {
        var answerList = await AskAllAsync(
            CreateRequest(1, "server/discover", Metadata),
            CreateRequest(2, "tools/list", Metadata),
            """{"jsonrpc":"2.0","id":3,"method":"tools/list"}""",
            Initialize("2025-06-18"),
            CreateRequest(5, "subscriptions/listen", $"{NoNotifications},{Metadata}"));

        Assert.Equal("2026-07-28", answerList[0]["result"]!["supportedVersions"]![0]!.GetValue<string>());
        Assert.Equal("private", answerList[1]["result"]!["cacheScope"]!.GetValue<string>());
        Assert.Equal(-32602, answerList[2]["error"]!["code"]!.GetValue<int>());
        Assert.Equal(-32601, answerList[3]["error"]!["code"]!.GetValue<int>());
        Assert.Equal("notifications/subscriptions/acknowledged", answerList[4]["method"]!.GetValue<string>());
    }

    private async Task<List<JsonNode>> AskAllAsync(params string[] lineList)
    {
        using var input = new StringReader(string.Join('\n', lineList));
        await using var output = new StringWriter();
        using var provider = CreateServices();
        using var server = CreateServer(provider);
        await server.RunAsync(input, output, CancellationToken.None);
        return output.ToString()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => JsonNode.Parse(l)!)
            .ToList();
    }

    private async Task<JsonNode> AskAsync(string line)
    {
        return Assert.Single(await AskAllAsync(line));
    }

    private static string Call(string tool, string arguments, string metadata = "")
    {
        return CreateRequest(1, "tools/call", $"\"name\":\"{tool}\",\"arguments\":{arguments}{metadata}");
    }

    private static string CreateRequest(int id, string method, string parameters)
    {
        return $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"method\":\"{method}\",\"params\":{{{parameters}}}}}";
    }

    private static McpServer CreateServer(IServiceProvider provider)
    {
        return new McpServer(
            new[]
            {
                StickyNotesTools.GetStickyNotesTool,
                StickyNotesWriteTools.CreateStickyNoteTool,
                StickyNotesWriteTools.DeleteStickyNoteTool,
                StickyNotesWriteTools.EditStickyNoteTool
            },
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<McpServer>.Instance);
    }

    private ServiceProvider CreateServices()
    {
        return new ServiceCollection()
            .AddSingleton<INoteService>(_noteService)
            .AddScoped<StickyNotesTools>()
            .AddScoped<StickyNotesWriteTools>()
            .BuildServiceProvider();
    }

    private static string GetText(JsonNode answer)
    {
        return answer["result"]!["content"]![0]!["text"]!.GetValue<string>();
    }

    private static string Initialize(string version)
    {
        return CreateRequest(
            1,
            "initialize",
            $$""" "protocolVersion":"{{version}}","capabilities":{},"clientInfo":{"name":"t","version":"0"} """);
    }

    private sealed class ChannelReaderInput : TextReader
    {
        private readonly Channel<string> _lines = Channel.CreateUnbounded<string>();

        public void Complete()
        {
            _lines.Writer.Complete();
        }

        public override async ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
        {
            return await _lines.Reader.WaitToReadAsync(cancellationToken)
                ? await _lines.Reader.ReadAsync(cancellationToken)
                : null;
        }

        public void Write(string line)
        {
            _lines.Writer.TryWrite(line);
        }
    }

    private sealed class FakeNoteService : INoteService
    {
        public (Guid Id, long Ticks)? Deleted { get; private set; }

        public TaskCompletionSource Started { get; } = new();

        public List<(Guid Id, string? OldText, string NewText)> UpdatedList { get; } = new();

        public TaskCompletionSource? Unfinished { get; set; }

        public bool WaitsForever { get; set; }

        public Task<NoteModel> Create(string text, CancellationToken cancellationToken)
        {
            throw new NoteOperationException("A new note needs text.");
        }

        public Task Delete(Guid id, DateTimeOffset updatedAt, CancellationToken cancellationToken)
        {
            Deleted = (id, updatedAt.UtcTicks);
            return Task.CompletedTask;
        }

        public async Task<IReadOnlyList<NoteModel>> GetNoteList(CancellationToken cancellationToken)
        {
            Started.TrySetResult();

            if (Unfinished is not null)
            {
                await Unfinished.Task;
            }

            if (WaitsForever)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return new[] { new NoteModel(Guid.NewGuid(), null, DateTimeOffset.UnixEpoch, null, "note") };
        }

        public Task<NoteModel> Update(Guid id, string? oldText, string newText, CancellationToken cancellationToken)
        {
            UpdatedList.Add((id, oldText, newText));
            return Task.FromResult(new NoteModel(id, null, DateTimeOffset.UnixEpoch, null, newText));
        }
    }
}