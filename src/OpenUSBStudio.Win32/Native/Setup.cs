// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace OpenUSBStudio.Win32.Native;

[StructLayout(LayoutKind.Sequential)]
internal struct SpDevinfoData
{
    public uint Size;
    public Guid ClassGuid;
    public uint DevInst;
    public IntPtr Reserved;
    public static SpDevinfoData Create() => new() { Size = (uint)Marshal.SizeOf<SpDevinfoData>() };
}

[StructLayout(LayoutKind.Sequential)]
internal struct SpDeviceInterfaceData
{
    public uint Size;
    public Guid InterfaceClassGuid;
    public uint Flags;
    public IntPtr Reserved;
}

internal static class SetupApi
{
    public const uint Present = 0x02, AllClasses = 0x04, DeviceInterface = 0x10;
    public static readonly IntPtr Invalid = new(-1);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string? enumerator, IntPtr parent, uint flags);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr SetupDiGetClassDevsW(in Guid classGuid, string? enumerator, IntPtr parent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref SpDevinfoData data);

    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, in Guid classGuid, uint index,
        ref SpDeviceInterfaceData data);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr set, ref SpDeviceInterfaceData data,
        IntPtr detail, uint size, out uint required, ref SpDevinfoData info);

    [DllImport("setupapi.dll")]
    public static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern IntPtr SetupDiCreateDeviceInfoList(IntPtr classGuid, IntPtr parent);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool SetupDiOpenDeviceInfoW(IntPtr set, string instanceId, IntPtr parent, uint flags,
        ref SpDevinfoData data);

    [DllImport("newdev.dll", SetLastError = true)]
    public static extern bool DiUninstallDevice(IntPtr parent, IntPtr set, ref SpDevinfoData data, uint flags,
        out bool needReboot);

    /// <summary>The device nodes of one enumerator (USB, USBSTOR).</summary>
    public static List<uint> DevNodes(string enumerator, bool presentOnly)
    {
        var set = SetupDiGetClassDevsW(IntPtr.Zero, enumerator, IntPtr.Zero,
            AllClasses | (presentOnly ? Present : 0));
        if (set == Invalid) throw new Win32Exception();
        try
        {
            var nodes = new List<uint>();
            var data = SpDevinfoData.Create();
            for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref data); i++) nodes.Add(data.DevInst);
            return nodes;
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    /// <summary>Path and device node of every present interface of a class.</summary>
    public static List<(string Path, uint DevInst)> Interfaces(Guid classGuid)
    {
        var set = SetupDiGetClassDevsW(classGuid, null, IntPtr.Zero, Present | DeviceInterface);
        if (set == Invalid) throw new Win32Exception();
        try
        {
            var found = new List<(string, uint)>();
            var item = new SpDeviceInterfaceData { Size = (uint)Marshal.SizeOf<SpDeviceInterfaceData>() };
            for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, classGuid, i, ref item); i++)
            {
                var info = SpDevinfoData.Create();
                SetupDiGetDeviceInterfaceDetailW(set, ref item, IntPtr.Zero, 0, out var size, ref info);
                if (size == 0) continue;
                var detail = Marshal.AllocHGlobal((int)size);
                try
                {
                    // cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA_W differs between 64 and 32 bit.
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetailW(set, ref item, detail, size, out _, ref info))
                        found.Add((Marshal.PtrToStringUni(detail + 4)!, info.DevInst));
                }
                finally { Marshal.FreeHGlobal(detail); }
            }
            return found;
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }
}
