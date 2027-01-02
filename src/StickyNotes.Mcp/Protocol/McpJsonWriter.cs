using StickyNotes.Mcp.ViewModels;
using System.Buffers;
using System.Text;
using System.Text.Json;

namespace StickyNotes.Mcp.Protocol;

internal static class McpJsonWriter
{
    public const string ServerName = "StickyNotesMcp";

    public static string SerializeNote(NoteViewModel note)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        WriteNote(writer, note);
        writer.Flush();
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    public static string SerializeNoteList(IReadOnlyList<NoteViewModel> noteList)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        WriteNoteArray(writer, noteList);
        writer.Flush();
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    public static string SerializeWrappedNoteList(IReadOnlyList<NoteViewModel> noteList)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStartObject();
        writer.WritePropertyName("result");
        WriteNoteArray(writer, noteList);
        writer.WriteEndObject();
        writer.Flush();
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    public static byte[] WriteDiscoverResponse(JsonElement id, string serverVersion)
    {
        return WriteResponse(writer =>
        {
            writer.WritePropertyName("result");
            writer.WriteStartObject();
            writer.WriteStartArray("supportedVersions");
            writer.WriteStringValue("2026-07-28");
            writer.WriteEndArray();
            writer.WriteStartObject("capabilities");
            writer.WriteStartObject("tools");
            writer.WriteBoolean("listChanged", true);
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteNumber("ttlMs", 0);
            writer.WriteString("cacheScope", "private");
            writer.WriteString("resultType", "complete");
            WriteServerInfoMeta(writer, serverVersion);
            writer.WriteEndObject();
            WriteId(writer, id);
            writer.WriteString("jsonrpc", "2.0");
        });
    }

    public static byte[] WriteEmptyObjectResponse(JsonElement id)
    {
        return WriteResponse(writer =>
        {
            writer.WriteStartObject("result");
            writer.WriteEndObject();
            WriteId(writer, id);
            writer.WriteString("jsonrpc", "2.0");
        });
    }

    public static byte[] WriteErrorResponse(JsonElement? id, int code, string message)
    {
        return WriteResponse(writer =>
        {
            writer.WriteStartObject("error");
            writer.WriteNumber("code", code);
            writer.WriteString("message", message);
            writer.WriteEndObject();

            if (id.HasValue)
            {
                WriteId(writer, id.Value);
            }
            else
            {
                writer.WriteNull("id");
            }

            writer.WriteString("jsonrpc", "2.0");
        });
    }

    public static byte[] WriteInitializeResponse(JsonElement id, string protocolVersion, string serverVersion)
    {
        return WriteResponse(writer =>
        {
            writer.WriteStartObject("result");
            writer.WriteString("protocolVersion", protocolVersion);
            writer.WriteStartObject("capabilities");
            writer.WriteStartObject("logging");
            writer.WriteEndObject();
            writer.WriteStartObject("tools");
            writer.WriteBoolean("listChanged", true);
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteStartObject("serverInfo");
            writer.WriteString("name", ServerName);
            writer.WriteString("version", serverVersion);
            writer.WriteEndObject();
            writer.WriteEndObject();
            WriteId(writer, id);
            writer.WriteString("jsonrpc", "2.0");
        });
    }

    public static byte[] WriteToolCallResponse(
        JsonElement id,
        McpToolCallResult result,
        bool isV2026,
        string serverVersion)
    {
        return WriteResponse(writer =>
        {
            writer.WriteStartObject("result");
            writer.WriteStartArray("content");
            writer.WriteStartObject();
            writer.WriteString("type", "text");
            writer.WriteString("text", result.ContentText);
            writer.WriteEndObject();
            writer.WriteEndArray();

            var structuredContent = result.GetStructuredContent(isV2026);

            if (structuredContent is not null)
            {
                writer.WritePropertyName("structuredContent");
                writer.WriteRawValue(structuredContent);
            }

            if (result.IsError)
            {
                writer.WriteBoolean("isError", true);
            }

            if (isV2026)
            {
                writer.WriteString("resultType", "complete");
                WriteServerInfoMeta(writer, serverVersion);
            }

            writer.WriteEndObject();
            WriteId(writer, id);
            writer.WriteString("jsonrpc", "2.0");
        });
    }

    public static byte[] WriteToolsListResponse(
        JsonElement id,
        IReadOnlyList<McpToolDefinition> toolList,
        bool isV2026,
        string serverVersion)
    {
        return WriteResponse(writer =>
        {
            writer.WriteStartObject("result");
            writer.WriteStartArray("tools");

            foreach (var tool in toolList)
            {
                writer.WriteStartObject();
                writer.WriteString("name", tool.Name);
                writer.WriteString("description", tool.Description);
                writer.WritePropertyName("inputSchema");
                writer.WriteRawValue(tool.InputSchemaJson);

                var outputSchema = tool.GetOutputSchema(isV2026);

                if (outputSchema is not null)
                {
                    writer.WritePropertyName("outputSchema");
                    writer.WriteRawValue(outputSchema);
                }

                writer.WritePropertyName("annotations");
                writer.WriteRawValue(tool.AnnotationsJson);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            if (isV2026)
            {
                writer.WriteNumber("ttlMs", 0);
                writer.WriteString("cacheScope", "private");
                writer.WriteString("resultType", "complete");
                WriteServerInfoMeta(writer, serverVersion);
            }

            writer.WriteEndObject();
            WriteId(writer, id);
            writer.WriteString("jsonrpc", "2.0");
        });
    }

    public static byte[] WriteUnsupportedProtocolVersionError(
        JsonElement id,
        string requestedVersion,
        IReadOnlyList<string> supportedVersions)
    {
        return WriteResponse(writer =>
        {
            writer.WriteStartObject("error");
            writer.WriteNumber("code", -32022);
            writer.WriteString(
                "message",
                $"Protocol version '{requestedVersion}' is not available through the initialize handshake.");
            writer.WriteStartObject("data");
            writer.WriteStartArray("supported");

            foreach (var version in supportedVersions)
            {
                writer.WriteStringValue(version);
            }

            writer.WriteEndArray();
            writer.WriteString("requested", requestedVersion);
            writer.WriteEndObject();
            writer.WriteEndObject();
            WriteId(writer, id);
            writer.WriteString("jsonrpc", "2.0");
        });
    }

    private static void WriteId(Utf8JsonWriter writer, JsonElement id)
    {
        writer.WritePropertyName("id");
        id.WriteTo(writer);
    }

    private static void WriteNote(Utf8JsonWriter writer, NoteViewModel note)
    {
        writer.WriteStartObject();

        if (note.Text is null)
        {
            writer.WriteNull("text");
        }
        else
        {
            writer.WriteString("text", note.Text);
        }

        if (note.UpdatedAt.HasValue)
        {
            writer.WriteString("updatedAt", note.UpdatedAt.Value);
        }
        else
        {
            writer.WriteNull("updatedAt");
        }

        writer.WriteString("id", note.Id);
        writer.WriteEndObject();
    }

    private static void WriteNoteArray(Utf8JsonWriter writer, IReadOnlyList<NoteViewModel> noteList)
    {
        writer.WriteStartArray();

        foreach (var note in noteList)
        {
            WriteNote(writer, note);
        }

        writer.WriteEndArray();
    }

    private static byte[] WriteResponse(Action<Utf8JsonWriter> writeContent)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStartObject();
        writeContent(writer);
        writer.WriteEndObject();
        writer.Flush();
        return buffer.WrittenSpan.ToArray();
    }

    private static void WriteServerInfoMeta(Utf8JsonWriter writer, string serverVersion)
    {
        writer.WriteStartObject("_meta");
        writer.WriteStartObject("io.modelcontextprotocol/serverInfo");
        writer.WriteString("name", ServerName);
        writer.WriteString("version", serverVersion);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }
}
