// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Win32.Native;

namespace OpenUSBStudio.Win32;

/// <summary>Mounted volumes and the disks and device instances behind them. Queries only.</summary>
public sealed class VolumeSource : IVolumeSource
{
    private static readonly Guid Disk = new("53f56307-b6bf-11d0-94f2-00a0c91efb8b");
    private const uint GetDeviceNumber = 0x2D1080, QueryProperty = 0x2D1400;
    private const int BusTypeUsb = 7;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetVolumeNameForVolumeMountPointW(string mountPoint, StringBuilder name, int length);

    public IReadOnlyList<VolumeInfo> Volumes()
    {
        var chains = DiskChains();
        var volumes = new List<VolumeInfo>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable) || !drive.IsReady) continue;
                var (number, usb) = Query($@"\\.\{drive.Name[..2]}");
                var guid = new StringBuilder(64);
                volumes.Add(new(drive.Name,
                    GetVolumeNameForVolumeMountPointW(drive.Name, guid, guid.Capacity) ? guid.ToString() : null,
                    drive.VolumeLabel, drive.DriveFormat, drive.AvailableFreeSpace, drive.TotalSize, number, usb,
                    number is { } n && chains.TryGetValue(n, out var chain) ? chain : []));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // removed while reading
        }
        return volumes;
    }

    private static (int? DiskNumber, bool IsUsb) Query(string path)
    {
        // Access 0 is enough for these two requests and needs no administrator rights.
        using var handle = Kernel.Open(path, 0);
        if (handle is null) return (null, false);
        var number = Kernel.Ioctl(handle, GetDeviceNumber, new byte[12], out _) is { Length: >= 8 } n
            ? BinaryPrimitives.ReadInt32LittleEndian(n.AsSpan(4)) : (int?)null;
        // STORAGE_DEVICE_DESCRIPTOR.BusType is at offset 28.
        var usb = Kernel.Ioctl(handle, QueryProperty, new byte[1024], out _) is { Length: >= 32 } d
            && BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(28)) == BusTypeUsb;
        return (number, usb);
    }

    private static Dictionary<int, IReadOnlyList<string>> DiskChains()
    {
        var chains = new Dictionary<int, IReadOnlyList<string>>();
        foreach (var (path, node) in SetupApi.Interfaces(Disk))
        {
            if (Query(path).DiskNumber is not { } number) continue;
            var chain = new List<string>();
            var current = node;
            do
            {
                if (CfgMgr.InstanceId(current) is { } id) chain.Add(id);
            }
            while (CfgMgr.CM_Get_Parent(out current, current, 0) == CfgMgr.Success);
            chains[number] = chain;
        }
        return chains;
    }
}
