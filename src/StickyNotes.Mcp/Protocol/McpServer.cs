using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StickyNotes.Core.Repositories;
using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace StickyNotes.Mcp.Protocol;

internal sealed class McpServer(
    IEnumerable<McpTool> tools,
    IServiceScopeFactory scopeFactory,
    ILogger<McpServer> logger) : IDisposable
{
    private readonly ProtocolNegotiator _negotiator = new();
    private readonly SemaphoreSlim _outputLock = new(1, 1);
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _runningCallList = new();
    private readonly List<McpTool> _toolList = tools.ToList();

    public void Dispose()
    {
        _outputLock.Dispose();
    }

    public async Task RunAsync(TextReader input, TextWriter output, CancellationToken cancellationToken)
    {
        var callList = new List<Task>();

        try
        {
            while (await input.ReadLineAsync(cancellationToken).AsTask().WaitAsync(cancellationToken) is { } line)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                callList.RemoveAll(c => c.IsCompleted);
                callList.Add(await HandleLineAsync(line, output, cancellationToken));
            }
        }
        finally
        {
            await Task.WhenAll(callList);
        }
    }

    private static void AddRequestMetadataFields(JsonObject result)
    {
        result["resultType"] = "complete";
        result["_meta"] = new JsonObject { ["io.modelcontextprotocol/serverInfo"] = CreateServerInfo() };
    }

    private async Task<JsonObject> CallToolAsync(
        JsonRpcMessage request,
        bool usesMetadata,
        CancellationToken cancellationToken)
    {
        var name = ReadToolName(request);
        var tool = _toolList.Find(t => t.Name == name) ??
                   throw new ProtocolException(ProtocolException.InvalidParams, $"Unknown tool: '{name}'");
        var arguments = ReadArguments(request);

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            return await tool.CallAsync(scope.ServiceProvider, arguments, usesMetadata, cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(e, "{Tool} failed.", name);
            var reason = e is NoteOperationException ? $": {e.Message}" : ".";
            return new JsonObject
            {
                ["content"] = McpTool.CreateContent($"An error occurred invoking '{name}'{reason}"),
                ["isError"] = true
            };
        }
    }

    private void Cancel(JsonRpcMessage notification)
    {
        var id = notification.Params.GetMember("requestId")?.GetRawText();

        if (id is not null && _runningCallList.TryGetValue(id, out var cancellation))
        {
            cancellation.Cancel();
        }
    }

    private static JsonObject CreateAcknowledgement(JsonRpcMessage request)
    {
        var notifications = request.Params.GetMember("notifications") ??
                            throw new JsonException("The request doesn't say what to listen for.");
        var granted = new JsonObject();

        if (((JsonElement?)notifications).GetMember("toolsListChanged") is { ValueKind: JsonValueKind.True })
        {
            granted["toolsListChanged"] = true;
        }

        return new JsonObject
        {
            ["method"] = McpMethod.SubscriptionAcknowledged,
            ["params"] = new JsonObject
            {
                ["notifications"] = granted,
                ["_meta"] = new JsonObject
                {
                    ["io.modelcontextprotocol/subscriptionId"] = request.Id!.DeepClone()
                }
            },
            ["jsonrpc"] = "2.0"
        };
    }

    private static JsonObject CreateCapabilities(bool usesMetadata)
    {
        var capabilities = new JsonObject();

        if (!usesMetadata)
        {
            capabilities["logging"] = new JsonObject();
        }

        capabilities["tools"] = new JsonObject { ["listChanged"] = true };
        return capabilities;
    }

    private static JsonObject CreateError(JsonNode id, int code, string message, JsonObject? details = null)
    {
        var error = new JsonObject
        {
            ["code"] = code,
            ["message"] = message
        };

        if (details is not null)
        {
            error["data"] = details;
        }

        return new JsonObject
        {
            ["error"] = error,
            ["id"] = id.DeepClone(),
            ["jsonrpc"] = "2.0"
        };
    }

    private static JsonObject CreateResponse(JsonNode id, JsonObject result)
    {
        return new JsonObject
        {
            ["result"] = result,
            ["id"] = id.DeepClone(),
            ["jsonrpc"] = "2.0"
        };
    }

    private static JsonObject CreateServerInfo()
    {
        var assemblyName = typeof(McpServer).Assembly.GetName();
        return new JsonObject
        {
            ["name"] = assemblyName.Name,
            ["version"] = assemblyName.Version?.ToString()
        };
    }

    private static JsonObject Discover()
    {
        return new JsonObject
        {
            ["supportedVersions"] = ProtocolVersion.RequestMetadataList.ToJsonArray(),
            ["capabilities"] = CreateCapabilities(true),
            ["ttlMs"] = 0,
            ["cacheScope"] = "private"
        };
    }

    private JsonObject GetResult(JsonRpcMessage request, bool usesMetadata)
    {
        return request.Method switch
        {
            McpMethod.Discover => Discover(),
            McpMethod.ListTools => ListTools(request, usesMetadata),
            McpMethod.Ping => new JsonObject(),
            McpMethod.SetLogLevel => SetLogLevel(request),
            _ => throw new ProtocolException(
                ProtocolException.MethodNotFound,
                $"Method '{request.Method}' is not available.")
        };
    }

    private async Task<Task> HandleLineAsync(string line, TextWriter output, CancellationToken cancellationToken)
    {
        JsonRpcMessage message;

        try
        {
            message = JsonRpcMessage.Parse(line);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            logger.LogWarning(e, "A message from the client couldn't be read.");

            if (JsonRpcMessage.TryReadId(line, out var id))
            {
                await WriteAsync(
                    output,
                    CreateError(id, ProtocolException.ParseError, "Failed to parse the JSON-RPC request."));
            }

            return Task.CompletedTask;
        }

        if (message.Method == McpMethod.Cancelled)
        {
            Cancel(message);
        }

        if (message.Method is null || message.Id is null)
        {
            return Task.CompletedTask;
        }

        return await StartRequestAsync(message, output, cancellationToken);
    }

    private JsonObject Initialize(JsonRpcMessage request)
    {
        return new JsonObject
        {
            ["protocolVersion"] = _negotiator.Initialize(request.Params),
            ["capabilities"] = CreateCapabilities(false),
            ["serverInfo"] = CreateServerInfo()
        };
    }

    private JsonObject ListTools(JsonRpcMessage request, bool usesMetadata)
    {
        var isFirstPage = request.Params.GetMember("cursor").GetText() is null;
        var definitionList = _toolList.Where(_ => isFirstPage).Select(t => (JsonNode?)t.CreateDefinition(usesMetadata)).ToArray();
        var result = new JsonObject { ["tools"] = new JsonArray(definitionList) };

        if (usesMetadata)
        {
            result["ttlMs"] = 0;
            result["cacheScope"] = "private";
        }

        return result;
    }

    private static ToolArguments ReadArguments(JsonRpcMessage request)
    {
        var arguments = request.Params.GetMember("arguments");

        if (arguments is not (null or { ValueKind: JsonValueKind.Object or JsonValueKind.Null }))
        {
            throw new JsonException("The arguments aren't an object.");
        }

        return new ToolArguments(arguments);
    }

    private static string? ReadToolName(JsonRpcMessage request)
    {
        if (request.Params is null)
        {
            return null;
        }

        var name = request.Params.GetMember("name") ?? throw new JsonException("The tool has no name.");
        return name.GetString();
    }

    private async Task RunCallAsync(
        JsonRpcMessage request,
        bool usesMetadata,
        TextWriter output,
        CancellationTokenSource cancellation)
    {
        var key = request.Id!.ToJsonString();

        try
        {
            var result = await CallToolAsync(request, usesMetadata, cancellation.Token);
            await WriteResultAsync(request, result, usesMetadata, output);
        }
        catch (OperationCanceledException e)
        {
            logger.LogInformation(e, "Request {Id} was cancelled.", key);
        }
        catch (Exception e)
        {
            await WriteFailureAsync(request, e, output);
        }
        finally
        {
            _runningCallList.TryRemove(KeyValuePair.Create(key, cancellation));
            cancellation.Dispose();
        }
    }

    private static JsonObject SetLogLevel(JsonRpcMessage request)
    {
        if (request.Params is not null)
        {
            ProtocolNegotiator.CheckLogLevel(request.Params.GetMember("level"));
        }

        return new JsonObject();
    }

    private async Task<Task> StartRequestAsync(
        JsonRpcMessage request,
        TextWriter output,
        CancellationToken cancellationToken)
    {
        try
        {
            if (request.Method == McpMethod.Initialize)
            {
                await WriteResultAsync(request, Initialize(request), false, output);
                return Task.CompletedTask;
            }

            var usesMetadata = _negotiator.CheckRequest(request);

            if (request.Method == McpMethod.CallTool)
            {
                var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                _runningCallList[request.Id!.ToJsonString()] = cancellation;
                return Task.Run(() => RunCallAsync(request, usesMetadata, output, cancellation), CancellationToken.None);
            }

            if (request.Method == McpMethod.Listen)
            {
                await WriteAsync(output, CreateAcknowledgement(request));
                return Task.CompletedTask;
            }

            await WriteResultAsync(request, GetResult(request, usesMetadata), usesMetadata, output);
        }
        catch (Exception e)
        {
            await WriteFailureAsync(request, e, output);
        }

        return Task.CompletedTask;
    }

    private async Task WriteAsync(TextWriter output, JsonObject message)
    {
        await _outputLock.WaitAsync(CancellationToken.None);

        try
        {
            await output.WriteAsync($"{message.ToJsonString()}\n");
            await output.FlushAsync(CancellationToken.None);
        }
        finally
        {
            _outputLock.Release();
        }
    }

    private async Task WriteFailureAsync(JsonRpcMessage request, Exception exception, TextWriter output)
    {
        logger.LogWarning(exception, "The request {Method} failed.", request.Method);
        var error = exception is ProtocolException protocolException
            ? CreateError(request.Id!, protocolException.Code, protocolException.Message, protocolException.Details)
            : CreateError(request.Id!, ProtocolException.InternalError, "An error occurred.");
        await WriteAsync(output, error);
    }

    private async Task WriteResultAsync(
        JsonRpcMessage request,
        JsonObject result,
        bool usesMetadata,
        TextWriter output)
    {
        if (usesMetadata)
        {
            AddRequestMetadataFields(result);
        }

        await WriteAsync(output, CreateResponse(request.Id!, result));
        logger.LogInformation("The request {Method} was answered.", request.Method);
    }
}