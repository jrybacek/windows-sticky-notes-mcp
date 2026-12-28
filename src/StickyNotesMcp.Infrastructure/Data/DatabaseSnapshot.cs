using Microsoft.Extensions.Logging;

namespace StickyNotesMcp.Infrastructure.Data;

internal sealed class DatabaseSnapshot(ILogger logger) : IDisposable
{
    private static readonly string[] FileSuffixList = { "", "-wal", "-shm" };

    private readonly string _directory = Directory.CreateTempSubdirectory("sticky_mcp_").FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(e, "Could not delete the copy of the Sticky Notes database in {Directory}.", _directory);
        }
    }

    public string Copy(string sourceDirectory, string databaseFileName)
    {
        var databaseFilePath = Path.Combine(_directory, Path.GetFileName(databaseFileName));

        foreach (var suffix in FileSuffixList)
        {
            var source = Path.Combine(sourceDirectory, databaseFileName + suffix);

            if (File.Exists(source))
            {
                var copy = databaseFilePath + suffix;
                File.Copy(source, copy);
                File.SetAttributes(copy, FileAttributes.Normal);
            }
        }

        return databaseFilePath;
    }
}