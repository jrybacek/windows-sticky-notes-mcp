using Microsoft.Extensions.Logging;
using StickyNotes.Core.Repositories;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

namespace StickyNotes.Mcp.Protocol;

internal sealed class McpStdioServer(
    McpToolRegistry toolRegistry,
    ILogger<McpStdioServer> logger,
    string serverVersion) : IDisposable
{
    private const string ClientCapabilitiesMetaKey = "io.modelcontextprotocol/clientCapabilities";
    private const string ProtocolVersionMetaKey = "io.modelcontextprotocol/protocolVersion";
    private const string ProtocolVersionV2026 = "2026-07-28";

    private static readonly string[] InitializeSupportedVersions =
    {
        "2024-11-05",
        "2025-03-26",
        "2025-06-18",
        "2025-11-25"
    };

    private readonly ConcurrentDictionary<string, CancellationTokenSource> _activeRequests = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private string? _negotiatedProtocolVersion;

    public void Dispose()
    {
        _writeLock.Dispose();
    }

    public async Task<byte[]?> HandleMessageAsync(string line, CancellationToken cancellationToken)
    {
        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(line);
        }
        catch (JsonException e)
        {
            logger.LogWarning(e, "Failed to parse JSON-RPC message.");
            return McpJsonWriter.WriteErrorResponse(null, -32700, "Invalid JSON.");
        }

        using (document)
        {
            return await DispatchRootAsync(document.RootElement, cancellationToken);
        }
    }

    public async Task RunAsync(Stream input, Stream output, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(input, new UTF8Encoding(false), false, 4096, true);
        var inFlightTasks = new List<Task>();

        while (!cancellationToken.IsCancellationRequested)
        {
            string? line;

            try
            {
                line = await reader.ReadLineAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (line is null)
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var task = ProcessLineAsync(line, output, cancellationToken);
            inFlightTasks.Add(task);
            inFlightTasks.RemoveAll(t => t.IsCompleted);
        }

        await Task.WhenAll(inFlightTasks);
    }

    private async Task<byte[]?> DispatchRootAsync(JsonElement root, CancellationToken cancellationToken)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return McpJsonWriter.WriteErrorResponse(null, -32600, "Invalid Request.");
        }

        var hasId = root.TryGetProperty("id", out var idElement);
        var method = root.TryGetProperty("method", out var methodElement) && methodElement.ValueKind == JsonValueKind.String
            ? methodElement.GetString()
            : null;
        var hasParams = root.TryGetProperty("params", out var paramsElement) &&
            paramsElement.ValueKind == JsonValueKind.Object;
        JsonElement? requestParams = hasParams ? paramsElement : null;

        if (!hasId)
        {
            HandleNotification(method, requestParams);
            return null;
        }

        if (string.IsNullOrEmpty(method))
        {
            return McpJsonWriter.WriteErrorResponse(idElement, -32600, "Invalid Request.");
        }

        var requestKey = idElement.GetRawText();
        using var requestCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _activeRequests[requestKey] = requestCts;

        try
        {
            return await HandleRequestAsync(idElement, method, requestParams, requestCts.Token);
        }
        finally
        {
            _activeRequests.TryRemove(requestKey, out _);
        }
    }

    private byte[] HandleDiscover(JsonElement id, JsonElement? requestParams)
    {
        if (_negotiatedProtocolVersion is not null)
        {
            return McpJsonWriter.WriteErrorResponse(
                id,
                -32601,
                $"The method 'server/discover' requires a newer protocol revision that supports per-request metadata; the negotiated protocol version is '{_negotiatedProtocolVersion}'.");
        }

        if (!TryReadV2026Meta(id, requestParams, requireVersion: true, out _, out var errorResponse))
        {
            return errorResponse!;
        }

        return McpJsonWriter.WriteDiscoverResponse(id, serverVersion);
    }

    private byte[] HandleInitialize(JsonElement id, JsonElement? requestParams)
    {
        var requestedVersion = InitializeSupportedVersions[^1];

        if (requestParams.HasValue &&
            requestParams.Value.TryGetProperty("protocolVersion", out var versionElement) &&
            versionElement.ValueKind == JsonValueKind.String &&
            !string.IsNullOrEmpty(versionElement.GetString()))
        {
            requestedVersion = versionElement.GetString()!;
        }

        if (string.CompareOrdinal(requestedVersion, ProtocolVersionV2026) >= 0)
        {
            return McpJsonWriter.WriteUnsupportedProtocolVersionError(
                id,
                requestedVersion,
                InitializeSupportedVersions);
        }

        var negotiatedVersion = InitializeSupportedVersions.Contains(requestedVersion, StringComparer.Ordinal)
            ? requestedVersion
            : InitializeSupportedVersions[^1];
        _negotiatedProtocolVersion = negotiatedVersion;
        return McpJsonWriter.WriteInitializeResponse(id, negotiatedVersion, serverVersion);
    }

    private void HandleNotification(string? method, JsonElement? requestParams)
    {
        if (method == "notifications/cancelled" &&
            requestParams.HasValue &&
            requestParams.Value.TryGetProperty("requestId", out var requestIdElement))
        {
            var key = requestIdElement.GetRawText();

            if (_activeRequests.TryGetValue(key, out var cts))
            {
                cts.Cancel();
            }
        }
    }

    private async Task<byte[]> HandleRequestAsync(
        JsonElement id,
        string method,
        JsonElement? requestParams,
        CancellationToken cancellationToken)
    {
        return method switch
        {
            "initialize" => HandleInitialize(id, requestParams),
            "server/discover" => HandleDiscover(id, requestParams),
            "ping" or "logging/setLevel" => McpJsonWriter.WriteEmptyObjectResponse(id),
            "tools/list" => HandleToolsList(id, requestParams),
            "tools/call" => await HandleToolsCallAsync(id, requestParams, cancellationToken),
            _ => McpJsonWriter.WriteErrorResponse(id, -32601, $"Method '{method}' is not available.")
        };
    }

    private async Task<byte[]> HandleToolsCallAsync(
        JsonElement id,
        JsonElement? requestParams,
        CancellationToken cancellationToken)
    {
        if (!TryReadV2026Meta(id, requestParams, requireVersion: false, out var isV2026, out var errorResponse))
        {
            return errorResponse!;
        }

        if (!requestParams.HasValue ||
            !requestParams.Value.TryGetProperty("name", out var nameElement) ||
            nameElement.ValueKind != JsonValueKind.String)
        {
            return McpJsonWriter.WriteErrorResponse(id, -32602, "Missing tool name.");
        }

        var toolName = nameElement.GetString()!;

        if (!toolRegistry.TryGetTool(toolName, out var tool) || tool is null)
        {
            return McpJsonWriter.WriteErrorResponse(id, -32602, $"Unknown tool: '{toolName}'");
        }

        JsonElement? arguments = requestParams.Value.TryGetProperty("arguments", out var argsElement)
            ? argsElement
            : null;

        try
        {
            var callResult = await tool.InvokeAsync(arguments, cancellationToken);
            return McpJsonWriter.WriteToolCallResponse(id, callResult, isV2026, serverVersion);
        }
        catch (Exception e) when (e is NoteOperationException or McpToolArgumentException)
        {
            var errorResult = new McpToolCallResult(e.Message, null, null, true);
            return McpJsonWriter.WriteToolCallResponse(id, errorResult, isV2026, serverVersion);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return McpJsonWriter.WriteErrorResponse(id, -32800, "Request cancelled.");
        }
        catch (Exception e)
        {
            logger.LogError(e, "Error invoking tool {ToolName}.", toolName);
            var errorResult = new McpToolCallResult($"An error occurred invoking '{toolName}'.", null, null, true);
            return McpJsonWriter.WriteToolCallResponse(id, errorResult, isV2026, serverVersion);
        }
    }

    private byte[] HandleToolsList(JsonElement id, JsonElement? requestParams)
    {
        if (!TryReadV2026Meta(id, requestParams, requireVersion: false, out var isV2026, out var errorResponse))
        {
            return errorResponse!;
        }

        return McpJsonWriter.WriteToolsListResponse(id, toolRegistry.Tools, isV2026, serverVersion);
    }

    private async Task ProcessLineAsync(string line, Stream output, CancellationToken cancellationToken)
    {
        var responseBytes = await HandleMessageAsync(line, cancellationToken);

        if (responseBytes is null)
        {
            return;
        }

        await _writeLock.WaitAsync(CancellationToken.None);

        try
        {
            await output.WriteAsync(responseBytes, CancellationToken.None);
            output.WriteByte((byte)'\n');
            await output.FlushAsync(CancellationToken.None);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private bool TryReadV2026Meta(
        JsonElement id,
        JsonElement? requestParams,
        bool requireVersion,
        out bool isV2026,
        out byte[]? errorResponse)
    {
        isV2026 = false;
        errorResponse = null;

        if (_negotiatedProtocolVersion is not null)
        {
            return true;
        }

        if (!requestParams.HasValue ||
            !requestParams.Value.TryGetProperty("_meta", out var metaElement) ||
            metaElement.ValueKind != JsonValueKind.Object ||
            !metaElement.TryGetProperty(ProtocolVersionMetaKey, out var versionElement) ||
            versionElement.ValueKind != JsonValueKind.String)
        {
            if (requireVersion)
            {
                errorResponse = McpJsonWriter.WriteErrorResponse(
                    id,
                    -32602,
                    "The 'server/discover' request requires per-request metadata declaring a supported protocol version.");
                return false;
            }

            return true;
        }

        var version = versionElement.GetString();

        if (!string.Equals(version, ProtocolVersionV2026, StringComparison.Ordinal))
        {
            if (requireVersion)
            {
                errorResponse = McpJsonWriter.WriteErrorResponse(
                    id,
                    -32602,
                    "The 'server/discover' request requires per-request metadata declaring a supported protocol version.");
                return false;
            }

            return true;
        }

        if (!metaElement.TryGetProperty(ClientCapabilitiesMetaKey, out var capabilitiesElement) ||
            capabilitiesElement.ValueKind != JsonValueKind.Object)
        {
            errorResponse = McpJsonWriter.WriteErrorResponse(
                id,
                -32602,
                "Requests using protocol version '2026-07-28' must include '_meta/io.modelcontextprotocol/clientCapabilities'.");
            return false;
        }

        isV2026 = true;
        return true;
    }
}
