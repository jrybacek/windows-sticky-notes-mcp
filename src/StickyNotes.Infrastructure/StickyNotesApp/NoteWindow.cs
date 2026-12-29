using System.Runtime.InteropServices;

namespace StickyNotes.Infrastructure.StickyNotesApp;

internal static partial class NoteWindow
{
    private const string Title = "Sticky Notes";

    public static bool IsInUse(TimeSpan quietTime)
    {
        var characterList = new char[256];
        var titleLength = GetWindowText(GetForegroundWindow(), characterList, characterList.Length);

        if (new string(characterList, 0, titleLength) != Title)
        {
            return false;
        }

        var lastInput = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        return GetLastInputInfo(ref lastInput)
               && unchecked((uint)Environment.TickCount - lastInput.Time) < quietTime.TotalMilliseconds;
    }

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetLastInputInfo(ref LastInput lastInput);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetWindowText(IntPtr window, [Out] char[] characterList, int maxLength);

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput
    {
        public uint Size;
        public uint Time;
    }
}