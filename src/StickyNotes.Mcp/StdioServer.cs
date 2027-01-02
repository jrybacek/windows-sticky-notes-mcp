using StickyNotes.Core.Repositories;
using StickyNotes.Mcp.Tools;
using StickyNotes.Mcp.ViewModels;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace StickyNotes.Mcp;

internal sealed class StdioServer(StickyNotesTools read, StickyNotesWriteTools? write, ToolCatalog catalog)
{
    private static readonly string[] Versions = { "2024-11-05", "2025-03-26", "2025-06-18", "2025-11-25" };

    public async Task<JsonObject?> HandleAsync(string line, CancellationToken cancellationToken)
    {
        JsonNode? id = null;
        try
        {
            var request = JsonNode.Parse(line);
            id = request?["id"]?.DeepClone();
            if (id is null)
            {
                return null;
            }

            var method = request?["method"]?.GetValue<string>();
            var parameters = request?["params"];
            var response = method switch
            {
                "initialize" => Initialize(parameters?["protocolVersion"]?.GetValue<string>()),
                "ping" or "logging/setLevel" => Result(new JsonObject()),
                "tools/list" => Result(new JsonObject { ["tools"] = catalog.List() }),
                "tools/call" => await CallAsync(parameters, cancellationToken),
                _ => Error(-32601, $"Method '{method}' is not available.")
            };
            return Envelope(response, id);
        }
        catch (JsonException)
        {
            return Envelope(Error(-32700, "Parse error"), id);
        }
        catch (InvalidOperationException)
        {
            return Envelope(Error(-32603, "An error occurred."), id);
        }
    }

    private static JsonObject Initialize(string? version)
    {
        if (!Versions.Contains(version))
        {
            var data = new JsonObject { ["supported"] = new JsonArray(Versions.Select(v => (JsonNode?)v).ToArray()), ["requested"] = version };
            return Error(-32022, $"Protocol version '{version}' is not available through the initialize handshake.", data);
        }

        return Result(new JsonObject
        {
            ["protocolVersion"] = version,
            ["capabilities"] = new JsonObject
            {
                ["logging"] = new JsonObject(),
                ["tools"] = new JsonObject { ["listChanged"] = true }
            },
            ["serverInfo"] = new JsonObject
            {
                ["name"] = "StickyNotesMcp",
                ["version"] = typeof(StdioServer).Assembly.GetName().Version?.ToString()
            }
        });
    }

    private async Task<JsonObject> CallAsync(JsonNode? parameters, CancellationToken cancellationToken)
    {
        var name = parameters?["name"]?.GetValue<string>();
        var args = parameters?["arguments"] ?? new JsonObject();
        try
        {
            if (name == "get_sticky_notes")
            {
                var notes = await read.GetStickyNotes(cancellationToken);
                var array = new JsonArray(notes.Select(Note).ToArray());
                return Content(array.ToJsonString(), new JsonObject { ["result"] = array });
            }

            if (write is not null && catalog.AllowChanges)
            {
                switch (name)
                {
                    case "create_sticky_note":
                        return Single(await write.CreateStickyNote(Required(args, "text"), cancellationToken));
                    case "edit_sticky_note":
                        return Single(await write.EditStickyNote(
                            Guid.ParseExact(Required(args, "id"), "D"), Required(args, "newText"),
                            args["oldText"]?.GetValue<string>(), cancellationToken));
                    case "delete_sticky_note":
                        return Content(await write.DeleteStickyNote(
                            Guid.ParseExact(Required(args, "id"), "D"),
                            args["updatedAt"]?.GetValue<DateTimeOffset>() ?? throw new FormatException(), cancellationToken));
                }
            }

            return name is null ? Error(-32603, "An error occurred.") : Error(-32602, $"Unknown tool: '{name}'");
        }
        catch (NoteOperationException e)
        {
            return Content($"An error occurred invoking '{name}': {e.Message}", isError: true);
        }
        catch (Exception)
        {
            return Content($"An error occurred invoking '{name}'.", isError: true);
        }
    }

    private static string Required(JsonNode args, string key)
    {
        return args[key]?.GetValue<string>() ?? throw new FormatException();
    }

    private static JsonObject Note(NoteViewModel note)
    {
        return new JsonObject { ["text"] = note.Text, ["updatedAt"] = note.UpdatedAt, ["id"] = note.Id };
    }

    private static JsonObject Single(NoteViewModel note)
    {
        var value = Note(note);
        return Content(value.ToJsonString(), value);
    }

    private static JsonObject Content(string text, JsonObject? structured = null, bool isError = false)
    {
        var result = new JsonObject
        {
            ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text })
        };
        if (structured is not null)
        {
            result["structuredContent"] = structured;
        }

        if (isError)
        {
            result["isError"] = true;
        }

        return Result(result);
    }

    private static JsonObject Envelope(JsonObject response, JsonNode? id)
    {
        response["id"] = id;
        response["jsonrpc"] = "2.0";
        return response;
    }

    private static JsonObject Result(JsonObject result)
    {
        return new JsonObject { ["result"] = result };
    }

    private static JsonObject Error(int code, string message, JsonObject? data = null)
    {
        var error = new JsonObject { ["code"] = code, ["message"] = message };
        if (data is not null)
        {
            error["data"] = data;
        }

        return new JsonObject { ["error"] = error };
    }
}
