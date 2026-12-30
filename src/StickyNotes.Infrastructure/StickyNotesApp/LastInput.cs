using System.Runtime.InteropServices;

namespace StickyNotes.Infrastructure.StickyNotesApp;

internal static partial class LastInput
{
    public static bool IsRecent(TimeSpan quietTime)
    {
        var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
        return GetLastInputInfo(ref info)
               && unchecked((uint)Environment.TickCount - info.Time) < quietTime.TotalMilliseconds;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetLastInputInfo(ref LastInputInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint Size;
        public uint Time;
    }
}