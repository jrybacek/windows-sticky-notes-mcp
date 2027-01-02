using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace StickyNotes.Mcp.Protocol;

internal sealed record JsonRpcMessage(JsonNode? Id, string? Method, JsonElement? Params)
{
    public static JsonRpcMessage Parse(string line)
    {
        JsonElement? message = JsonElement.Parse(line);

        if (message.GetMember("jsonrpc").GetText() != "2.0")
        {
            throw new JsonException("The message isn't JSON-RPC 2.0.");
        }

        var id = message.GetMember("id");
        var method = message.GetMember("method").GetText();
        var parameters = message.GetMember("params");

        if (method is null && message.GetMember("error") is null && message.GetMember("result") is null)
        {
            throw new JsonException("The message is neither a request nor a response.");
        }

        return new JsonRpcMessage(
            id is null ? null : ReadId(id.Value),
            method,
            parameters is { ValueKind: JsonValueKind.Null } ? null : parameters);
    }

    public static bool TryReadId(string line, [NotNullWhen(true)] out JsonNode? id)
    {
        id = null;

        try
        {
            var reader = new Utf8JsonReader(
                Encoding.UTF8.GetBytes(line),
                new JsonReaderOptions { MaxDepth = int.MaxValue });
            reader.Read();

            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                var isId = reader.ValueTextEquals("id"u8);
                reader.Read();

                if (isId)
                {
                    id = ReadId(JsonElement.ParseValue(ref reader));
                    return true;
                }

                reader.Skip();
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return false;
        }

        return false;
    }

    private static JsonValue ReadId(JsonElement id)
    {
        if (id.ValueKind == JsonValueKind.String)
        {
            return JsonValue.Create(id.GetString()!);
        }

        if (id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out var number))
        {
            return JsonValue.Create(number);
        }

        throw new JsonException("The id isn't text or a whole number.");
    }
}