using StickyNotes.Infrastructure.Configuration;
using StickyNotes.Mcp.Constants;
using System.Collections;
using System.Text.Json;

namespace StickyNotes.Mcp.Configuration;

public sealed record StickyNotesConfiguration(string Mode, StickyNotesOptions Options);

public static class StickyNotesConfigurationLoader
{
    private const string AllowChangesKey = "AllowChanges";
    private const string DatabaseFileNameKey = "DatabaseFileName";
    private const string ModeKey = "Mode";
    private const string SectionPrefixColon = "StickyNotes:";
    private const string SectionPrefixDoubleUnderscore = "StickyNotes__";
    private const string SourceDirectoryKey = "SourceDirectory";

    private static readonly JsonDocumentOptions AppSettingsJsonOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip
    };

    public static StickyNotesConfiguration Load(
        string baseDirectory,
        IReadOnlyDictionary<string, string?> environment,
        string[] args)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        LoadFromAppSettings(baseDirectory, values);
        LoadFromEnvironment(environment, values);
        LoadFromArgs(args, values);

        var mode = ResolveMode(values);
        var options = new StickyNotesOptions
        {
            SourceDirectory = GetValue(values, SourceDirectoryKey)
        };

        var databaseFileName = GetValue(values, DatabaseFileNameKey);

        if (!string.IsNullOrEmpty(databaseFileName))
        {
            options.DatabaseFileName = databaseFileName;
        }

        return new StickyNotesConfiguration(mode, options);
    }

    public static StickyNotesConfiguration LoadDefault(string[] args)
    {
        var environment = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string key)
            {
                environment[key] = entry.Value as string;
            }
        }

        return Load(AppContext.BaseDirectory, environment, args);
    }

    private static string? ExtractSectionKey(string fullKey)
    {
        if (fullKey.StartsWith(SectionPrefixDoubleUnderscore, StringComparison.OrdinalIgnoreCase))
        {
            return fullKey[SectionPrefixDoubleUnderscore.Length..];
        }

        if (fullKey.StartsWith(SectionPrefixColon, StringComparison.OrdinalIgnoreCase))
        {
            return fullKey[SectionPrefixColon.Length..];
        }

        return null;
    }

    private static string? GetValue(Dictionary<string, string?> values, string key)
    {
        return values.TryGetValue(key, out var value) ? value : null;
    }

    private static string? JsonValueToString(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Number => element.GetRawText(),
            JsonValueKind.Null => null,
            _ => null
        };
    }

    private static void LoadFromAppSettings(string baseDirectory, Dictionary<string, string?> values)
    {
        var appSettingsPath = Path.Combine(baseDirectory, "appsettings.json");

        if (!File.Exists(appSettingsPath))
        {
            return;
        }

        var json = File.ReadAllText(appSettingsPath);
        using var document = JsonDocument.Parse(json, AppSettingsJsonOptions);

        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (property.Name.Equals(StickyNotesOptions.SectionName, StringComparison.OrdinalIgnoreCase) &&
                property.Value.ValueKind == JsonValueKind.Object)
            {
                ReadSectionObject(property.Value, values);
            }
        }
    }

    private static void LoadFromArgs(string[] args, Dictionary<string, string?> values)
    {
        var index = 0;

        while (index < args.Length)
        {
            var raw = TrimArgPrefix(args[index]);
            var separatorIndex = raw.IndexOf('=');

            if (separatorIndex > 0)
            {
                var sectionKey = ExtractSectionKey(raw[..separatorIndex]);

                if (sectionKey is not null)
                {
                    values[sectionKey] = raw[(separatorIndex + 1)..];
                }

                index++;
            }
            else if (index + 1 < args.Length)
            {
                var sectionKey = ExtractSectionKey(raw);

                if (sectionKey is not null)
                {
                    values[sectionKey] = args[index + 1];
                    index += 2;
                }
                else
                {
                    index++;
                }
            }
            else
            {
                index++;
            }
        }
    }

    private static string TrimArgPrefix(string arg)
    {
        if (arg.StartsWith("--", StringComparison.Ordinal))
        {
            return arg[2..];
        }

        if (arg.StartsWith('/'))
        {
            return arg[1..];
        }

        return arg;
    }

    private static void LoadFromEnvironment(
        IReadOnlyDictionary<string, string?> environment,
        Dictionary<string, string?> values)
    {
        foreach (var pair in environment)
        {
            var sectionKey = ExtractSectionKey(pair.Key);

            if (sectionKey is not null)
            {
                values[sectionKey] = pair.Value;
            }
        }
    }

    private static void ReadSectionObject(JsonElement section, Dictionary<string, string?> values)
    {
        foreach (var property in section.EnumerateObject())
        {
            values[property.Name] = JsonValueToString(property.Value);
        }
    }

    private static string ResolveMode(Dictionary<string, string?> values)
    {
        var allowChanges = GetValue(values, AllowChangesKey);

        if (!string.IsNullOrEmpty(allowChanges))
        {
            if (bool.TryParse(allowChanges, out var allow))
            {
                return allow ? StickyNotesMode.ReadWrite : StickyNotesMode.ReadOnly;
            }

            throw new InvalidOperationException(
                $"Failed to convert configuration value at 'StickyNotes:AllowChanges' to type 'System.Nullable`1[System.Boolean]'.");
        }

        var mode = GetValue(values, ModeKey) ?? StickyNotesMode.ReadOnly;

        if (mode.Equals(StickyNotesMode.ReadOnly, StringComparison.OrdinalIgnoreCase))
        {
            return StickyNotesMode.ReadOnly;
        }

        if (mode.Equals(StickyNotesMode.ReadWrite, StringComparison.OrdinalIgnoreCase))
        {
            return StickyNotesMode.ReadWrite;
        }

        throw new InvalidOperationException(
            $"StickyNotes:Mode is \"{mode}\". Set it to {StickyNotesMode.ReadOnly} or {StickyNotesMode.ReadWrite}.");
    }
}
