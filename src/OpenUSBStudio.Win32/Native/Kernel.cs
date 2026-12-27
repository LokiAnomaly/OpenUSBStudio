// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace OpenUSBStudio.Win32.Native;

internal static class Kernel
{
    public const uint GenericWrite = 0x40000000;
    public const uint ShareReadWrite = 3, OpenExisting = 3;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security,
        uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize,
        byte[] output, int outputSize, out int returned, IntPtr overlapped);

    /// <summary>Null if the device cannot be opened.</summary>
    public static SafeFileHandle? Open(string path, uint access)
    {
        var handle = CreateFileW(path, access, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (!handle.IsInvalid) return handle;
        handle.Dispose();
        return null;
    }

    /// <summary>The bytes returned, or null with the Win32 error. <paramref name="buffer"/> is input and output.</summary>
    public static byte[]? Ioctl(SafeFileHandle device, uint code, byte[] buffer, out int error)
    {
        var output = new byte[buffer.Length];
        var ok = DeviceIoControl(device, code, buffer, buffer.Length, output, output.Length, out var returned, IntPtr.Zero);
        error = ok ? 0 : Marshal.GetLastWin32Error();
        return ok ? output[..returned] : null;
    }
}
