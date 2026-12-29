using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StickyNotes.Core.Repositories;
using StickyNotes.Core.StickyNotesApp;
using StickyNotes.Infrastructure.Configuration;
using System.ComponentModel;
using System.Diagnostics;

namespace StickyNotes.Infrastructure.StickyNotesApp;

internal sealed class StickyNotesAppService(
    IOptions<StickyNotesOptions> options,
    ILogger<StickyNotesAppService> logger) : IStickyNotesAppService
{
    private const string AppId = @"shell:AppsFolder\Microsoft.MicrosoftStickyNotes_8wekyb3d8bbwe!App";
    private const string ProcessName = "Microsoft.Notes";

    private static readonly TimeSpan InputQuietTime = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan QuietTime = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(30);

    public async Task RunWhileClosedAsync(Func<Task> action, CancellationToken cancellationToken)
    {
        await using var writeLock = await LockAsync(cancellationToken);
        await WaitUntilQuietAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var wasRunning = IsRunning();
        var isOpen = true;

        if (!await CloseAsync())
        {
            throw new NoteOperationException("Sticky Notes couldn't be closed, so nothing was changed.");
        }

        try
        {
            await action();
        }
        finally
        {
            if (wasRunning || IsRunning())
            {
                isOpen = await CloseAsync() && await OpenAsync();
            }
        }

        if (!isOpen)
        {
            throw new NoteOperationException(
                "The change was saved, so don't repeat it. But Sticky Notes didn't open again. It syncs the change the next time it's opened.");
        }
    }

    private static async Task<bool> CloseAsync()
    {
        var stopwatch = Stopwatch.StartNew();

        while (IsRunning())
        {
            if (stopwatch.Elapsed > StartTimeout)
            {
                return false;
            }

            foreach (var process in GetProcessList())
            {
                using (process)
                {
                    process.Kill();
                }
            }

            await Task.Delay(PollInterval);
        }

        return true;
    }

    private static List<Process> GetProcessList()
    {
        using var currentProcess = Process.GetCurrentProcess();
        var sessionId = currentProcess.SessionId;
        return Process.GetProcessesByName(ProcessName).Where(p => p.SessionId == sessionId).ToList();
    }

    private static bool IsRunning()
    {
        var processList = GetProcessList();
        processList.ForEach(p => p.Dispose());
        return processList.Count > 0;
    }

    private bool IsSavedRecently()
    {
        var walFilePath = Path.Combine(
            options.Value.ResolveSourceDirectory(),
            $"{options.Value.DatabaseFileName}-wal");
        return DateTime.UtcNow - File.GetLastWriteTimeUtc(walFilePath) < QuietTime;
    }

    private static bool IsStartedRecently()
    {
        var processList = GetProcessList();

        try
        {
            return processList.Exists(p => DateTime.UtcNow - p.StartTime.ToUniversalTime() < QuietTime);
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception)
        {
            return true;
        }
        finally
        {
            processList.ForEach(p => p.Dispose());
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

    private async Task<bool> OpenAsync()
    {
        var explorerPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            "explorer.exe");

        try
        {
            Process.Start(new ProcessStartInfo(explorerPath, AppId) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception e)
        {
            logger.LogWarning(e, "Could not open Sticky Notes again.");
            return false;
        }

        var stopwatch = Stopwatch.StartNew();

        while (!IsRunning())
        {
            if (stopwatch.Elapsed > StartTimeout)
            {
                return false;
            }

            await Task.Delay(PollInterval);
        }

        return true;
    }

    private async Task WaitUntilQuietAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        while (IsRunning() && (IsStartedRecently() || IsSavedRecently() || LastInput.IsRecent(InputQuietTime)))
        {
            if (stopwatch.Elapsed > WaitTimeout)
            {
                throw new NoteOperationException(
                    "Someone is using this PC or Sticky Notes is still saving, so nothing was changed. Try again after a few seconds without typing.");
            }

            await Task.Delay(PollInterval, cancellationToken);
        }
    }
}