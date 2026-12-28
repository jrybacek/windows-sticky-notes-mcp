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
        foreach (var suffix in FileSuffixList)
        {
            var fileName = databaseFileName + suffix;
            var source = Path.Combine(sourceDirectory, fileName);

            if (File.Exists(source))
            {
                var copy = Path.Combine(_directory, fileName);
                File.Copy(source, copy);
                File.SetAttributes(copy, FileAttributes.Normal);
            }
        }

        return Path.Combine(_directory, databaseFileName);
    }
}