// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Runtime.InteropServices;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Win32.Native;

namespace OpenUSBStudio.Win32;

/// <summary>Device interface arrival and removal through CM_Register_Notification.</summary>
public sealed class DeviceNotifications : IDeviceNotifications
{
    // The hub driver registers these two classes for USB devices and hubs.
    private static readonly Guid[] Classes =
    [
        new("A5DCBF10-6530-11D2-901F-00C04FB951ED"),
        new("F18A0E88-C30C-11D0-8815-00A0C906BED8"),
    ];

    private const int FilterSize = 416; // sizeof(CM_NOTIFY_FILTER)

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint Callback(IntPtr handle, IntPtr context, int action, IntPtr data, uint size);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Register_Notification(byte[] filter, IntPtr context, Callback callback, out IntPtr handle);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Unregister_Notification(IntPtr handle);

    private readonly Callback _callback; // held so that it is not collected while registered
    private readonly List<IntPtr> _handles = [];

    public DeviceNotifications() => _callback = OnNotification;

    public event Action<DeviceChange>? Changed;

    public void Start()
    {
        if (_handles.Count > 0) return;
        foreach (var guid in Classes)
        {
            var filter = new byte[FilterSize];
            BitConverter.TryWriteBytes(filter, FilterSize); // cbSize; flags and type 0 = device interface
            guid.TryWriteBytes(filter.AsSpan(16));
            var result = CM_Register_Notification(filter, IntPtr.Zero, _callback, out var handle);
            if (result != CfgMgr.Success)
            {
                Stop();
                throw new Win32Exception(CfgMgr.CM_MapCrToWin32Err(result, 31));
            }
            _handles.Add(handle);
        }
    }

    public void Stop()
    {
        foreach (var handle in _handles) CM_Unregister_Notification(handle);
        _handles.Clear();
    }

    private uint OnNotification(IntPtr handle, IntPtr context, int action, IntPtr data, uint size)
    {
        // 0 is interface arrival, 1 removal. The symbolic link starts at offset 24 of CM_NOTIFY_EVENT_DATA.
        // An exception must not leave a native callback.
        try
        {
            if (action is 0 or 1 && size > 26
                && InstanceId.FromInterfacePath(Marshal.PtrToStringUni(data + 24)) is { } id)
                Changed?.Invoke(new(id, action == 0, DateTimeOffset.UtcNow));
        }
        catch (Exception e) { System.Diagnostics.Trace.TraceError(e.ToString()); }
        return 0;
    }

    public void Dispose() => Stop();
}
