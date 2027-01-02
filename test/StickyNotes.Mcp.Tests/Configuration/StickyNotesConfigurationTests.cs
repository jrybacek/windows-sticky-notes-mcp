using StickyNotes.Mcp.Configuration;
using StickyNotes.Mcp.Constants;

namespace StickyNotes.Mcp.Tests.Configuration;

public class StickyNotesConfigurationTests
{
    [Theory]
    [InlineData(null, StickyNotesMode.ReadOnly)]
    [InlineData("ReadOnly", StickyNotesMode.ReadOnly)]
    [InlineData("ReadWrite", StickyNotesMode.ReadWrite)]
    [InlineData("readwrite", StickyNotesMode.ReadWrite)]
    public void Load_ResolvesMode(string? mode, string expected)
    {
        var environment = new Dictionary<string, string?>();

        if (mode is not null)
        {
            environment["StickyNotes__Mode"] = mode;
        }

        var configuration = StickyNotesConfigurationLoader.Load(
            Path.GetTempPath(),
            environment,
            Array.Empty<string>());

        Assert.Equal(expected, configuration.Mode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Write")]
    public void Load_UnknownMode_Throws(string mode)
    {
        var environment = new Dictionary<string, string?> { ["StickyNotes__Mode"] = mode };

        Assert.Throws<InvalidOperationException>(() =>
            StickyNotesConfigurationLoader.Load(Path.GetTempPath(), environment, Array.Empty<string>()));
    }

    [Theory]
    [InlineData("true", null, StickyNotesMode.ReadWrite)]
    [InlineData("false", null, StickyNotesMode.ReadOnly)]
    [InlineData("true", "ReadOnly", StickyNotesMode.ReadWrite)]
    [InlineData("false", "ReadWrite", StickyNotesMode.ReadOnly)]
    public void Load_AllowChanges_WinsOverMode(string allowChanges, string? mode, string expected)
    {
        var environment = new Dictionary<string, string?>
        {
            ["StickyNotes__AllowChanges"] = allowChanges
        };

        if (mode is not null)
        {
            environment["StickyNotes__Mode"] = mode;
        }

        var configuration = StickyNotesConfigurationLoader.Load(
            Path.GetTempPath(),
            environment,
            Array.Empty<string>());

        Assert.Equal(expected, configuration.Mode);
    }

    [Fact]
    public void Load_UnknownAllowChanges_Throws()
    {
        var environment = new Dictionary<string, string?> { ["StickyNotes__AllowChanges"] = "yes" };

        Assert.Throws<InvalidOperationException>(() =>
            StickyNotesConfigurationLoader.Load(Path.GetTempPath(), environment, Array.Empty<string>()));
    }

    [Fact]
    public void Load_ReadsAppSettingsFromBaseDirectory_AndEnvironmentWinsOverFile()
    {
        var directory = Directory.CreateTempSubdirectory("sticky_cfg_");

        try
        {
            File.WriteAllText(
                Path.Combine(directory.FullName, "appsettings.json"),
                """
                {
                  "StickyNotes": {
                    "Mode": "ReadWrite",
                    "SourceDirectory": "C:\\from-file",
                    "DatabaseFileName": "custom.sqlite",
                  }
                }
                """);

            var fromFileOnly = StickyNotesConfigurationLoader.Load(
                directory.FullName,
                new Dictionary<string, string?>(),
                Array.Empty<string>());

            Assert.Equal(StickyNotesMode.ReadWrite, fromFileOnly.Mode);
            Assert.Equal(@"C:\from-file", fromFileOnly.Options.SourceDirectory);
            Assert.Equal("custom.sqlite", fromFileOnly.Options.DatabaseFileName);

            var withEnvOverride = StickyNotesConfigurationLoader.Load(
                directory.FullName,
                new Dictionary<string, string?>
                {
                    ["StickyNotes__AllowChanges"] = "false",
                    ["StickyNotes__SourceDirectory"] = @"C:\from-env"
                },
                Array.Empty<string>());

            Assert.Equal(StickyNotesMode.ReadOnly, withEnvOverride.Mode);
            Assert.Equal(@"C:\from-env", withEnvOverride.Options.SourceDirectory);
            Assert.Equal("custom.sqlite", withEnvOverride.Options.DatabaseFileName);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void Load_CommandLineArgsWinOverEnvironment()
    {
        var environment = new Dictionary<string, string?>
        {
            ["StickyNotes__Mode"] = "ReadOnly",
            ["StickyNotes__DatabaseFileName"] = "env.sqlite"
        };

        var configuration = StickyNotesConfigurationLoader.Load(
            Path.GetTempPath(),
            environment,
            new[] { "--StickyNotes:Mode=ReadWrite", "/StickyNotes:DatabaseFileName", "cli.sqlite" });

        Assert.Equal(StickyNotesMode.ReadWrite, configuration.Mode);
        Assert.Equal("cli.sqlite", configuration.Options.DatabaseFileName);
    }
}
