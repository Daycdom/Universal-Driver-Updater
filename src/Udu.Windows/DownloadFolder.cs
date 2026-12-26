using System.Runtime.InteropServices;

namespace Udu.Windows;

/// <summary>Finds the user's download folder, which can be moved to another drive.</summary>
public static partial class DownloadFolder
{
    private static readonly Guid Downloads = new("374DE290-123F-4565-9164-39C4925E467B");

    public static string Find()
    {
        var result = SHGetKnownFolderPath(Downloads, 0, 0, out var text);
        try
        {
            return result == 0 && Marshal.PtrToStringUni(text) is { Length: > 0 } path
                ? path
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }
        finally
        {
            Marshal.FreeCoTaskMem(text);
        }
    }

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHGetKnownFolderPath(in Guid folder, uint flags, nint user, out nint path);
}
