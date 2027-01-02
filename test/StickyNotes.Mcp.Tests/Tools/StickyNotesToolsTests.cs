using Microsoft.Extensions.Logging.Abstractions;
using StickyNotes.Application.Interfaces;
using StickyNotes.Application.Models;
using StickyNotes.Core.Repositories;
using StickyNotes.Mcp.Constants;
using StickyNotes.Mcp.Mapper;
using StickyNotes.Mcp.Protocol;
using StickyNotes.Mcp.Tools;
using System.Text;
using System.Text.Json;

namespace StickyNotes.Mcp.Tests.Tools;

public class StickyNotesToolsTests
{
    private static readonly DateTimeOffset Timestamp = new(2024, 6, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void GetStickyNotes_AdvertisesReadOnlyToolWithOutputSchema()
    {
        var registry = CreateRegistry(StickyNotesMode.ReadOnly, new FakeNoteService());

        var tool = Assert.Single(registry.Tools);
        Assert.Equal("get_sticky_notes", tool.Name);
        Assert.NotNull(tool.GetOutputSchema(false));
        Assert.NotNull(tool.GetOutputSchema(true));

        using var annotations = JsonDocument.Parse(tool.AnnotationsJson);
        Assert.True(annotations.RootElement.GetProperty("readOnlyHint").GetBoolean());
        Assert.False(annotations.RootElement.GetProperty("openWorldHint").GetBoolean());
    }

    [Theory]
    [InlineData(StickyNotesMode.ReadOnly, "get_sticky_notes")]
    [InlineData(StickyNotesMode.ReadWrite, "create_sticky_note, delete_sticky_note, edit_sticky_note, get_sticky_notes")]
    public void ToolRegistry_OffersOnlyTheToolsOfTheMode(string mode, string expected)
    {
        var registry = CreateRegistry(mode, new FakeNoteService());

        var names = string.Join(", ", registry.Tools.Select(t => t.Name).Order());
        Assert.Equal(expected, names);
    }

    [Fact]
    public void ViewModelMapper_CopiesAllProperties()
    {
        var id = Guid.CreateVersion7();
        var model = new NoteModel(id, Timestamp, Timestamp, Timestamp, "Buy milk");

        var viewModel = ViewModelMapper.ToViewModel(model);

        Assert.Equal(id, viewModel.Id);
        Assert.Equal(Timestamp, viewModel.CreatedAt);
        Assert.Equal(Timestamp, viewModel.UpdatedAt);
        Assert.Equal(Timestamp, viewModel.DeletedAt);
        Assert.Equal("Buy milk", viewModel.Text);
    }

    [Fact]
    public async Task Initialize_NegotiatesSupportedAndRejectsUnsupportedVersions()
    {
        using var server = CreateServer(StickyNotesMode.ReadOnly, new FakeNoteService());

        var okResponse = await SendAsync(
            server,
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-11-25","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""");
        using var okDoc = JsonDocument.Parse(okResponse!);
        Assert.Equal("2025-11-25", okDoc.RootElement.GetProperty("result").GetProperty("protocolVersion").GetString());
        Assert.Equal("StickyNotesMcp", okDoc.RootElement.GetProperty("result").GetProperty("serverInfo").GetProperty("name").GetString());
        Assert.Equal("1.2.3.0", okDoc.RootElement.GetProperty("result").GetProperty("serverInfo").GetProperty("version").GetString());

        var errResponse = await SendAsync(
            server,
            """{"jsonrpc":"2.0","id":2,"method":"initialize","params":{"protocolVersion":"2026-07-28","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""");
        using var errDoc = JsonDocument.Parse(errResponse!);
        Assert.Equal(-32022, errDoc.RootElement.GetProperty("error").GetProperty("code").GetInt32());

        var fallbackResponse = await SendAsync(
            server,
            """{"jsonrpc":"2.0","id":3,"method":"initialize","params":{"protocolVersion":"1999-01-01","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""");
        using var fallbackDoc = JsonDocument.Parse(fallbackResponse!);
        Assert.Equal("2025-11-25", fallbackDoc.RootElement.GetProperty("result").GetProperty("protocolVersion").GetString());

        var discoverAfterInit = await SendAsync(
            server,
            """{"jsonrpc":"2.0","id":4,"method":"server/discover","params":{"_meta":{"io.modelcontextprotocol/protocolVersion":"2026-07-28","io.modelcontextprotocol/clientCapabilities":{}}}}""");
        using var discoverAfterInitDoc = JsonDocument.Parse(discoverAfterInit!);
        Assert.Equal(-32601, discoverAfterInitDoc.RootElement.GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task ProtocolV2026_SupportsDiscoverAndBareArrayOutput()
    {
        var note = new NoteModel(Guid.CreateVersion7(), Timestamp, Timestamp, null, "Buy milk");
        using var server = CreateServer(StickyNotesMode.ReadOnly, new FakeNoteService(note));

        var discoverResponse = await SendAsync(
            server,
            """{"jsonrpc":"2.0","id":1,"method":"server/discover","params":{"_meta":{"io.modelcontextprotocol/protocolVersion":"2026-07-28","io.modelcontextprotocol/clientCapabilities":{}}}}""");
        using var discoverDoc = JsonDocument.Parse(discoverResponse!);
        Assert.Equal("complete", discoverDoc.RootElement.GetProperty("result").GetProperty("resultType").GetString());

        var listResponse = await SendAsync(
            server,
            """{"jsonrpc":"2.0","id":2,"method":"tools/list","params":{"_meta":{"io.modelcontextprotocol/protocolVersion":"2026-07-28","io.modelcontextprotocol/clientCapabilities":{}}}}""");
        using var listDoc = JsonDocument.Parse(listResponse!);
        var outputSchema = listDoc.RootElement.GetProperty("result").GetProperty("tools")[0].GetProperty("outputSchema");
        Assert.Equal("array", outputSchema.GetProperty("type").GetString());

        var callResponse = await SendAsync(
            server,
            """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"get_sticky_notes","arguments":{},"_meta":{"io.modelcontextprotocol/protocolVersion":"2026-07-28","io.modelcontextprotocol/clientCapabilities":{}}}}""");
        using var callDoc = JsonDocument.Parse(callResponse!);
        var structured = callDoc.RootElement.GetProperty("result").GetProperty("structuredContent");
        Assert.Equal(JsonValueKind.Array, structured.ValueKind);
        Assert.Equal("Buy milk", structured[0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task ToolsCall_ReturnsStructuredContentAndErrorsMatchingBaseline()
    {
        var note = new NoteModel(Guid.CreateVersion7(), Timestamp, Timestamp, null, "Buy milk");
        var service = new FakeNoteService(note);
        using var server = CreateServer(StickyNotesMode.ReadWrite, service);

        var getResponse = await SendAsync(
            server,
            """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"get_sticky_notes","arguments":{}}}""");
        using var getDoc = JsonDocument.Parse(getResponse!);
        var structuredResult = getDoc.RootElement.GetProperty("result").GetProperty("structuredContent").GetProperty("result");
        Assert.Equal(note.Id.ToString(), structuredResult[0].GetProperty("id").GetString());
        Assert.Equal("Buy milk", structuredResult[0].GetProperty("text").GetString());
        Assert.Equal("2024-06-01T00:00:00+00:00", structuredResult[0].GetProperty("updatedAt").GetString());

        var createResponse = await SendAsync(
            server,
            """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"create_sticky_note","arguments":{"text":"New note"}}}""");
        using var createDoc = JsonDocument.Parse(createResponse!);
        Assert.Equal("New note", createDoc.RootElement.GetProperty("result").GetProperty("structuredContent").GetProperty("text").GetString());

        var editResponse = await SendAsync(
            server,
            $$$$"""{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"edit_sticky_note","arguments":{"id":"{{{{note.Id}}}}","oldText":"milk","newText":"oat milk"}}}""");
        using var editDoc = JsonDocument.Parse(editResponse!);
        Assert.Equal("oat milk", editDoc.RootElement.GetProperty("result").GetProperty("structuredContent").GetProperty("text").GetString());

        var deleteResponse = await SendAsync(
            server,
            $$$$"""{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"delete_sticky_note","arguments":{"id":"{{{{note.Id}}}}","updatedAt":"2024-06-01T00:00:00+00:00"}}}""");
        using var deleteDoc = JsonDocument.Parse(deleteResponse!);
        Assert.Equal("Deleted.", deleteDoc.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString());
        Assert.False(deleteDoc.RootElement.GetProperty("result").TryGetProperty("structuredContent", out _));

        service.ExceptionToThrow = new NoteOperationException("A new note needs text.");
        var noteErrResponse = await SendAsync(
            server,
            """{"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"create_sticky_note","arguments":{"text":" "}}}""");
        using var noteErrDoc = JsonDocument.Parse(noteErrResponse!);
        Assert.True(noteErrDoc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
        Assert.Equal("A new note needs text.", noteErrDoc.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString());

        service.ExceptionToThrow = new FileNotFoundException("missing");
        var unexpectedErrResponse = await SendAsync(
            server,
            """{"jsonrpc":"2.0","id":6,"method":"tools/call","params":{"name":"get_sticky_notes","arguments":{}}}""");
        using var unexpectedErrDoc = JsonDocument.Parse(unexpectedErrResponse!);
        Assert.True(unexpectedErrDoc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
        Assert.Equal("An error occurred invoking 'get_sticky_notes'.", unexpectedErrDoc.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString());

        var unknownToolResponse = await SendAsync(
            server,
            """{"jsonrpc":"2.0","id":7,"method":"tools/call","params":{"name":"no_such_tool","arguments":{}}}""");
        using var unknownToolDoc = JsonDocument.Parse(unknownToolResponse!);
        Assert.Equal(-32602, unknownToolDoc.RootElement.GetProperty("error").GetProperty("code").GetInt32());
        Assert.Equal("Unknown tool: 'no_such_tool'", unknownToolDoc.RootElement.GetProperty("error").GetProperty("message").GetString());
    }

    private static McpToolRegistry CreateRegistry(string mode, INoteService noteService)
    {
        var readTools = new StickyNotesTools(noteService);
        var writeTools = mode.Equals(StickyNotesMode.ReadWrite, StringComparison.OrdinalIgnoreCase)
            ? new StickyNotesWriteTools(noteService)
            : null;
        return new McpToolRegistry(mode, readTools, writeTools);
    }

    private static McpStdioServer CreateServer(string mode, INoteService noteService)
    {
        return new McpStdioServer(
            CreateRegistry(mode, noteService),
            NullLogger<McpStdioServer>.Instance,
            "1.2.3.0");
    }

    private static async Task<string?> SendAsync(McpStdioServer server, string requestJson)
    {
        var bytes = await server.HandleMessageAsync(requestJson, CancellationToken.None);
        return bytes is null ? null : Encoding.UTF8.GetString(bytes);
    }

    private sealed class FakeNoteService(params NoteModel[] notes) : INoteService
    {
        public Exception? ExceptionToThrow { get; set; }

        public Task<NoteModel> Create(string text, CancellationToken cancellationToken)
        {
            ThrowIfConfigured();
            return Task.FromResult(new NoteModel(Guid.CreateVersion7(), Timestamp, Timestamp, null, text));
        }

        public Task Delete(Guid id, DateTimeOffset updatedAt, CancellationToken cancellationToken)
        {
            ThrowIfConfigured();
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<NoteModel>> GetNoteList(CancellationToken cancellationToken)
        {
            ThrowIfConfigured();
            return Task.FromResult<IReadOnlyList<NoteModel>>(notes);
        }

        public Task<NoteModel> Update(Guid id, string? oldText, string newText, CancellationToken cancellationToken)
        {
            ThrowIfConfigured();
            return Task.FromResult(new NoteModel(id, Timestamp, Timestamp, null, newText));
        }

        private void ThrowIfConfigured()
        {
            if (ExceptionToThrow is not null)
            {
                throw ExceptionToThrow;
            }
        }
    }
}
