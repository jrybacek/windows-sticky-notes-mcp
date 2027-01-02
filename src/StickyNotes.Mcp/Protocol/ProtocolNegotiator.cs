using System.Text.Json;

namespace StickyNotes.Mcp.Protocol;

internal sealed class ProtocolNegotiator
{
    private const string CapabilitiesKey = "io.modelcontextprotocol/clientCapabilities";
    private const string ClientKey = "io.modelcontextprotocol/clientInfo";
    private const string LogLevelKey = "io.modelcontextprotocol/logLevel";
    private const string VersionKey = "io.modelcontextprotocol/protocolVersion";

    private static readonly string[] LogLevelList =
    {
        "debug",
        "info",
        "notice",
        "warning",
        "error",
        "critical",
        "alert",
        "emergency"
    };

    private string? _version;

    public static void CheckLogLevel(JsonElement? level)
    {
        if (!LogLevelList.Contains(level.GetText()))
        {
            throw new JsonException("The log level isn't known.");
        }
    }

    public bool CheckRequest(JsonRpcMessage request)
    {
        var usesMetadata = ReadMetadata(request);

        if (!usesMetadata && (request.Method is McpMethod.Discover or McpMethod.Listen))
        {
            throw new ProtocolException(
                ProtocolException.MethodNotFound,
                $"The method '{request.Method}' requires a newer protocol revision that supports per-request metadata; the negotiated protocol version is '{_version ?? "(none)"}'.");
        }

        if (usesMetadata && GetRemovedMethodHint(request.Method) is { } hint)
        {
            throw new ProtocolException(
                ProtocolException.MethodNotFound,
                $"The method '{request.Method}' is not available on protocol version '{ProtocolVersion.WithRequestMetadata}'.{hint}");
        }

        return usesMetadata;
    }

    public string Initialize(JsonElement? parameters)
    {
        if (_version is not null && ProtocolVersion.RequestMetadataList.Contains(_version))
        {
            throw new ProtocolException(
                ProtocolException.MethodNotFound,
                $"Method '{McpMethod.Initialize}' is not available on protocol version '{_version}'. Use '{McpMethod.Discover}' and per-request metadata instead.");
        }

        var requestedVersion = ReadRequestedVersion(parameters);

        if (requestedVersion is not null && ProtocolVersion.IsAfterHandshakes(requestedVersion))
        {
            throw ProtocolException.CreateUnsupportedVersion(
                requestedVersion,
                ProtocolVersion.HandshakeList,
                $"Protocol version '{requestedVersion}' is not available through the initialize handshake.");
        }

        _version = requestedVersion is not null && ProtocolVersion.HandshakeList.Contains(requestedVersion)
            ? requestedVersion
            : ProtocolVersion.LatestWithHandshake;
        return _version;
    }

    private static void CheckClient(JsonElement? client)
    {
        if (client.GetMember("name").GetText() is null || client.GetMember("version").GetText() is null)
        {
            throw new JsonException("The client has no name or version.");
        }
    }

    private static void CheckMetadata(JsonElement? metadata)
    {
        if (metadata.GetMember(CapabilitiesKey) is not { } capabilities)
        {
            throw CreateMissingMetadata(ProtocolVersion.WithRequestMetadata, CapabilitiesKey);
        }

        if (capabilities.ValueKind != JsonValueKind.Object)
        {
            throw CreateInvalidMetadata(CapabilitiesKey);
        }

        CheckOptionalMetadata(metadata, ClientKey, CheckClient);
        CheckOptionalMetadata(metadata, LogLevelKey, CheckLogLevel);
    }

    private static void CheckOptionalMetadata(JsonElement? metadata, string key, Action<JsonElement?> check)
    {
        var value = metadata.GetMember(key);

        if (value is null or { ValueKind: JsonValueKind.Null })
        {
            return;
        }

        try
        {
            check(value);
        }
        catch (JsonException)
        {
            throw CreateInvalidMetadata(key);
        }
    }

    private static ProtocolException CreateInvalidMetadata(string key)
    {
        return new ProtocolException(
            ProtocolException.InvalidParams,
            $"The per-request metadata key '_meta/{key}' has an invalid value.");
    }

    private static ProtocolException CreateMissingMetadata(string version, string key)
    {
        return new ProtocolException(
            ProtocolException.InvalidParams,
            $"Requests using protocol version '{version}' must include '_meta/{key}'.");
    }

    private static string? GetRemovedMethodHint(string? method)
    {
        return method switch
        {
            McpMethod.Ping => string.Empty,
            McpMethod.SetLogLevel => $" Use the per-request '_meta/{LogLevelKey}' field instead.",
            McpMethod.SubscribeToResource or McpMethod.UnsubscribeFromResource =>
                $" Use '{McpMethod.Listen}' with 'resourceSubscriptions' instead.",
            _ => null
        };
    }

    private bool ReadMetadata(JsonRpcMessage request)
    {
        if (_version is not null && ProtocolVersion.HandshakeList.Contains(_version))
        {
            return false;
        }

        var metadata = request.Params.GetMember("_meta");

        if (metadata is not (null or { ValueKind: JsonValueKind.Object or JsonValueKind.Null }))
        {
            throw new JsonException("The metadata isn't an object.");
        }

        var requestedVersion = metadata.GetMember(VersionKey).GetText();

        if (_version is null && (requestedVersion is null || ProtocolVersion.HandshakeList.Contains(requestedVersion)))
        {
            if (request.Method == McpMethod.Discover)
            {
                throw new ProtocolException(
                    ProtocolException.InvalidParams,
                    $"The '{McpMethod.Discover}' request requires per-request metadata declaring a supported protocol version.");
            }

            return false;
        }

        if (requestedVersion is null)
        {
            throw CreateMissingMetadata(_version!, VersionKey);
        }

        SelectVersion(request, metadata, requestedVersion);
        return true;
    }

    private static string? ReadRequestedVersion(JsonElement? parameters)
    {
        if (parameters is null)
        {
            return null;
        }

        if (parameters.GetMember("protocolVersion") is not { } version ||
            parameters.GetMember("capabilities") is null)
        {
            throw new JsonException("The initialize request isn't complete.");
        }

        var client = parameters.GetMember("clientInfo") ?? throw new JsonException("The client is missing.");

        if (client.ValueKind != JsonValueKind.Null)
        {
            CheckClient(client);
        }

        return version.GetString();
    }

    private void SelectVersion(JsonRpcMessage request, JsonElement? metadata, string requestedVersion)
    {
        var isSupported = ProtocolVersion.RequestMetadataList.Contains(requestedVersion);

        if (!isSupported && !ProtocolVersion.HandshakeList.Contains(requestedVersion))
        {
            throw ProtocolException.CreateUnsupportedVersion(
                requestedVersion,
                ProtocolVersion.RequestMetadataList,
                $"Unsupported protocol version '{requestedVersion}'.");
        }

        if (!isSupported)
        {
            throw new ProtocolException(
                ProtocolException.InvalidRequest,
                $"The negotiated protocol version cannot change within a session. The session negotiated '{_version}', but a request specified '{requestedVersion}'.");
        }

        CheckMetadata(metadata);

        if (request.Method != McpMethod.Discover)
        {
            _version = requestedVersion;
        }
    }
}