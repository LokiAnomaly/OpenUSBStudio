// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Core.Storage;

namespace OpenUSBStudio.Win32;

/// <summary>
/// Empties the Windows event channels that storage history is read from. Needs administrator rights, so it
/// starts the same program elevated. The channel names are fixed; nothing is taken from the command line.
/// </summary>
public sealed class StorageLogCleaner : IStorageLogCleaner
{
    public const string Argument = "--clear-storage-logs";
    private const int ChannelNotFound = 15007;

    [DllImport("wevtapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool EvtClearLog(IntPtr session, string channel, string? backupPath, int flags);

    public async Task<OperationResult> ClearAsync()
    {
        if (DeviceControl.IsElevated) return Result(await Task.Run(Clear));
        try
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
            start.ArgumentList.Add(Argument);
            using var process = Process.Start(start) ?? throw new Win32Exception(1223);
            await process.WaitForExitAsync();
            return Result(process.ExitCode);
        }
        catch (Win32Exception e) { return new(e.NativeErrorCode, e.Message); }
    }

    /// <summary>The elevated side. Returns 0 or the first Win32 error.</summary>
    public static int Clear()
    {
        var failed = 0;
        foreach (var (channel, _) in StorageChannels.All)
        {
            if (EvtClearLog(IntPtr.Zero, channel, null, 0)) continue;
            var error = Marshal.GetLastWin32Error();
            if (error != ChannelNotFound && failed == 0) failed = error;
        }
        return failed;
    }

    private static OperationResult Result(int code) =>
        code == 0 ? new(0, "Done.") : new(code, $"Error {code}: {new Win32Exception(code).Message}");
}
