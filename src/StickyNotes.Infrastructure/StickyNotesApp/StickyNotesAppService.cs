using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StickyNotes.Core.Repositories;
using StickyNotes.Core.StickyNotesApp;
using StickyNotes.Infrastructure.Configuration;
using System.Diagnostics;

namespace StickyNotes.Infrastructure.StickyNotesApp;

internal sealed class StickyNotesAppService(
    IOptions<StickyNotesOptions> options,
    ILogger<StickyNotesAppService> logger) : IStickyNotesAppService
{
    private const string AppId = @"shell:AppsFolder\Microsoft.MicrosoftStickyNotes_8wekyb3d8bbwe!App";
    private const string ProcessName = "Microsoft.Notes";

    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan QuietTime = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(30);

    public async Task RunWhileClosedAsync(Func<Task> action, CancellationToken cancellationToken)
    {
        await using var writeLock = await LockAsync(cancellationToken);
        var processList = Process.GetProcessesByName(ProcessName);

        if (processList.Length == 0)
        {
            await action();
            return;
        }

        await WaitUntilQuietAsync(processList, cancellationToken);

        try
        {
            logger.LogInformation("Closing Sticky Notes to change its database.");
            await CloseAsync(processList);
            await action();
        }
        finally
        {
            await OpenAsync();
        }
    }

    private static async Task CloseAsync(Process[] processList)
    {
        using var timeout = new CancellationTokenSource(CloseTimeout);

        foreach (var process in processList)
        {
            using (process)
            {
                process.Kill();
                await process.WaitForExitAsync(timeout.Token);
            }
        }
    }

    private static async Task<FileStream> LockAsync(CancellationToken cancellationToken)
    {
        var lockFilePath = Path.Combine(Path.GetTempPath(), "sticky_notes_mcp.lock");
        var stopwatch = Stopwatch.StartNew();

        while (true)
        {
            try
            {
                return new FileStream(
                    lockFilePath,
                    FileMode.OpenOrCreate,
                    FileAccess.ReadWrite,
                    FileShare.None,
                    1,
                    FileOptions.DeleteOnClose);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (stopwatch.Elapsed > WaitTimeout)
                {
                    throw new NoteOperationException("Another change to the notes is still running. Try again.", e);
                }
            }

            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    private static async Task OpenAsync()
    {
        var explorerPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            "explorer.exe");
        Process.Start(new ProcessStartInfo(explorerPath, AppId) { UseShellExecute = true })?.Dispose();
        var stopwatch = Stopwatch.StartNew();

        while (Process.GetProcessesByName(ProcessName).Length == 0 && stopwatch.Elapsed < StartTimeout)
        {
            await Task.Delay(PollInterval);
        }
    }

    private async Task WaitUntilQuietAsync(Process[] processList, CancellationToken cancellationToken)
    {
        var walFilePath = Path.Combine(
            options.Value.ResolveSourceDirectory(),
            $"{options.Value.DatabaseFileName}-wal");
        var startedAt = processList.Max(p => p.StartTime.ToUniversalTime());
        var stopwatch = Stopwatch.StartNew();

        while (DateTime.UtcNow - startedAt < QuietTime
               || DateTime.UtcNow - File.GetLastWriteTimeUtc(walFilePath) < QuietTime)
        {
            if (stopwatch.Elapsed > WaitTimeout)
            {
                throw new NoteOperationException(
                    "Sticky Notes is busy saving, so nothing was changed. Try again when nobody is typing in a note.");
            }

            await Task.Delay(PollInterval, cancellationToken);
        }
    }
}