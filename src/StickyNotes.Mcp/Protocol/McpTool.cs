using System.Text.Json.Nodes;

namespace StickyNotes.Mcp.Protocol;

internal sealed class McpTool
{
    private readonly Func<IServiceProvider, ToolArguments, CancellationToken, Task<JsonNode>> _call;
    private readonly string _definition;
    private readonly bool _returnsList;

    public McpTool(
        string definition,
        Func<IServiceProvider, ToolArguments, CancellationToken, Task<JsonNode>> call)
    {
        _call = call;
        _definition = definition;
        var tool = JsonNode.Parse(definition)!;
        Name = tool["name"]!.GetValue<string>();
        HasOutputSchema = tool["outputSchema"] is not null;
        _returnsList = tool["outputSchema"]?["type"]?.GetValue<string>() == "array";
    }

    public bool HasOutputSchema { get; }

    public string Name { get; }

    public async Task<JsonObject> CallAsync(
        IServiceProvider services,
        ToolArguments arguments,
        bool allowsLists,
        CancellationToken cancellationToken)
    {
        var output = await _call(services, arguments, cancellationToken);
        var result = new JsonObject
        {
            ["content"] = CreateContent(HasOutputSchema ? output.ToJsonString() : output.GetValue<string>())
        };

        if (HasOutputSchema)
        {
            result["structuredContent"] = _returnsList && !allowsLists ? new JsonObject { ["result"] = output } : output;
        }

        return result;
    }

    public static JsonArray CreateContent(string text)
    {
        return new JsonArray(
            new JsonObject
            {
                ["type"] = "text",
                ["text"] = text
            });
    }

    public JsonObject CreateDefinition(bool allowsLists)
    {
        var tool = JsonNode.Parse(_definition)!.AsObject();

        if (_returnsList && !allowsLists)
        {
            var listSchema = tool["outputSchema"]!.DeepClone();
            tool["outputSchema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject { ["result"] = listSchema },
                ["required"] = new JsonArray("result")
            };
        }

        return tool;
    }
}