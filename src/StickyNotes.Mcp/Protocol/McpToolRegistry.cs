using StickyNotes.Mcp.Constants;
using StickyNotes.Mcp.Tools;
using System.Text.Json;

namespace StickyNotes.Mcp.Protocol;

internal sealed class McpToolRegistry
{
    private const string NoteObjectSchemaJson =
        """{"type":"object","properties":{"text":{"type":["string","null"]},"updatedAt":{"type":["string","null"],"format":"date-time"},"id":{"type":"string","format":"uuid"}},"required":["text","updatedAt","id"]}""";

    private const string NoteListSchemaJson =
        """{"type":"object","properties":{"result":{"type":"array","items":""" +
        NoteObjectSchemaJson +
        """}},"required":["result"]}""";

    private const string NoteListV2026SchemaJson =
        """{"type":"array","items":""" + NoteObjectSchemaJson + """}""";

    private readonly Dictionary<string, McpToolDefinition> _toolByName;
    private readonly List<McpToolDefinition> _toolList;

    public McpToolRegistry(string mode, StickyNotesTools readTools, StickyNotesWriteTools? writeTools)
    {
        _toolList = new List<McpToolDefinition> { CreateGetStickyNotesTool(readTools) };

        if (mode.Equals(StickyNotesMode.ReadWrite, StringComparison.OrdinalIgnoreCase))
        {
            ArgumentNullException.ThrowIfNull(writeTools);
            _toolList.Add(CreateCreateStickyNoteTool(writeTools));
            _toolList.Add(CreateDeleteStickyNoteTool(writeTools));
            _toolList.Add(CreateEditStickyNoteTool(writeTools));
        }
        else if (!mode.Equals(StickyNotesMode.ReadOnly, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"StickyNotes:Mode is \"{mode}\". Set it to {StickyNotesMode.ReadOnly} or {StickyNotesMode.ReadWrite}.");
        }

        _toolByName = _toolList.ToDictionary(t => t.Name, StringComparer.Ordinal);
    }

    public IReadOnlyList<McpToolDefinition> Tools => _toolList;

    public bool TryGetTool(string name, out McpToolDefinition? tool)
    {
        return _toolByName.TryGetValue(name, out tool);
    }

    private static McpToolDefinition CreateCreateStickyNoteTool(StickyNotesWriteTools writeTools)
    {
        return new McpToolDefinition(
            "create_sticky_note",
            "Creates a yellow note in the user's Windows Sticky Notes and returns it. Sticky Notes closes and reopens for a second or two.",
            """{"type":"object","properties":{"text":{"description":"The note\u0027s plain text.","type":"string"}},"required":["text"]}""",
            NoteObjectSchemaJson,
            NoteObjectSchemaJson,
            """{"destructiveHint":false,"openWorldHint":false}""",
            async (arguments, cancellationToken) =>
            {
                var text = GetRequiredString(arguments, "text");
                var note = await writeTools.CreateStickyNote(text, cancellationToken);
                var json = McpJsonWriter.SerializeNote(note);
                return new McpToolCallResult(json, json, json, false);
            });
    }

    private static McpToolDefinition CreateDeleteStickyNoteTool(StickyNotesWriteTools writeTools)
    {
        return new McpToolDefinition(
            "delete_sticky_note",
            "Deletes one of the user's Windows Sticky Notes, with its pictures, on every device. Fails without deleting if the note changed since it was read. Sticky Notes closes and reopens for a second or two.",
            """{"type":"object","properties":{"id":{"description":"The note\u0027s id from get_sticky_notes.","type":"string","format":"uuid"},"updatedAt":{"description":"The note\u0027s updatedAt from get_sticky_notes, exactly as it was returned.","type":"string","format":"date-time"}},"required":["id","updatedAt"]}""",
            null,
            null,
            """{"destructiveHint":true,"openWorldHint":false}""",
            async (arguments, cancellationToken) =>
            {
                var id = GetRequiredGuid(arguments, "id");
                var updatedAt = GetRequiredDateTimeOffset(arguments, "updatedAt");
                var message = await writeTools.DeleteStickyNote(id, updatedAt, cancellationToken);
                return new McpToolCallResult(message, null, null, false);
            });
    }

    private static McpToolDefinition CreateEditStickyNoteTool(StickyNotesWriteTools writeTools)
    {
        return new McpToolDefinition(
            "edit_sticky_note",
            "Changes or adds text in one of the user's Windows Sticky Notes and returns the note. The rest of the note keeps its formatting, pictures and color. Sticky Notes closes and reopens for a second or two.",
            """{"type":"object","properties":{"id":{"description":"The note\u0027s id from get_sticky_notes.","type":"string","format":"uuid"},"newText":{"description":"The replacement for oldText, or the lines to add. Plain text.","type":"string"},"oldText":{"description":"The text to replace, exactly as get_sticky_notes returned it. It must be part of one line and appear only once in the note. Leave it out to add newText at the end of the note.","type":["string","null"],"default":null}},"required":["id","newText"]}""",
            NoteObjectSchemaJson,
            NoteObjectSchemaJson,
            """{"destructiveHint":true,"openWorldHint":false}""",
            async (arguments, cancellationToken) =>
            {
                var id = GetRequiredGuid(arguments, "id");
                var newText = GetRequiredString(arguments, "newText");
                var oldText = GetOptionalString(arguments, "oldText");
                var note = await writeTools.EditStickyNote(id, newText, oldText, cancellationToken);
                var json = McpJsonWriter.SerializeNote(note);
                return new McpToolCallResult(json, json, json, false);
            });
    }

    private static McpToolDefinition CreateGetStickyNotesTool(StickyNotesTools readTools)
    {
        return new McpToolDefinition(
            "get_sticky_notes",
            "Returns the user's current (non-deleted) Windows Sticky Notes as structured JSON (id + text + last-updated timestamp), most-recently-updated first. Read-only.",
            """{"type":"object","properties":{}}""",
            NoteListSchemaJson,
            NoteListV2026SchemaJson,
            """{"openWorldHint":false,"readOnlyHint":true}""",
            async (_, cancellationToken) =>
            {
                var noteList = await readTools.GetStickyNotes(cancellationToken);
                var bareJson = McpJsonWriter.SerializeNoteList(noteList);
                var wrappedJson = McpJsonWriter.SerializeWrappedNoteList(noteList);
                return new McpToolCallResult(bareJson, wrappedJson, bareJson, false);
            });
    }

    private static string? GetOptionalString(JsonElement? arguments, string name)
    {
        if (!TryGetArgument(arguments, name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            throw new McpToolArgumentException($"Parameter '{name}' must be a string.");
        }

        return element.GetString();
    }

    private static DateTimeOffset GetRequiredDateTimeOffset(JsonElement? arguments, string name)
    {
        var element = GetRequiredElement(arguments, name);

        if (element.ValueKind != JsonValueKind.String || !element.TryGetDateTimeOffset(out var value))
        {
            throw new McpToolArgumentException($"Parameter '{name}' must be a valid ISO-8601 date-time.");
        }

        return value;
    }

    private static JsonElement GetRequiredElement(JsonElement? arguments, string name)
    {
        if (!TryGetArgument(arguments, name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            throw new McpToolArgumentException($"Missing required parameter '{name}'.");
        }

        return element;
    }

    private static Guid GetRequiredGuid(JsonElement? arguments, string name)
    {
        var element = GetRequiredElement(arguments, name);

        if (element.ValueKind != JsonValueKind.String || !element.TryGetGuid(out var value))
        {
            throw new McpToolArgumentException($"Parameter '{name}' must be a valid UUID.");
        }

        return value;
    }

    private static string GetRequiredString(JsonElement? arguments, string name)
    {
        var element = GetRequiredElement(arguments, name);

        if (element.ValueKind != JsonValueKind.String)
        {
            throw new McpToolArgumentException($"Parameter '{name}' must be a string.");
        }

        return element.GetString()!;
    }

    private static bool TryGetArgument(JsonElement? arguments, string name, out JsonElement value)
    {
        if (arguments.HasValue && arguments.Value.ValueKind == JsonValueKind.Object)
        {
            return arguments.Value.TryGetProperty(name, out value);
        }

        value = default;
        return false;
    }
}
