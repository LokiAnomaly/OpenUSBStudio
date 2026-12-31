// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Evidence;

namespace OpenUSBStudio.Core.Platform;

/// <summary>Reads devices from Windows. Implementations never change device state.</summary>
public interface IDeviceSource
{
    string MachineId { get; }

    /// <summary>One observation per USB and USB storage instance that Windows knows, present or not.</summary>
    IReadOnlyList<DeviceObservation> Enumerate(CancellationToken ct);

    /// <summary>A fresh read of one instance, or null if Windows has no record of it.</summary>
    DeviceObservation? Read(string instanceId);
}

public enum DeviceAction { Enable, Disable, Eject, Uninstall }

/// <param name="Error">A Win32 error code, 0 on success.</param>
public sealed record OperationResult(int Error, string Message, bool NeedsRestart = false)
{
    public bool Success => Error == 0;
}

/// <summary>Changes device state. Callers confirm with the user first.</summary>
public interface IDeviceControl
{
    Task<OperationResult> RunAsync(DeviceAction action, string instanceId);
}

/// <summary>Uninstalls devices that are not connected. Connected ones are left alone.</summary>
public interface IDeviceRemover
{
    Task<OperationResult> RemoveAsync(IReadOnlyList<string> instanceIds);
}

/// <summary>Empties the Windows event logs behind storage history. Callers confirm with the user first.</summary>
public interface IStorageLogCleaner
{
    Task<OperationResult> ClearAsync();
}

/// <param name="Root">For example E:\.</param>
/// <param name="VolumeId">The volume GUID path. The drive letter is only where it is mounted now.</param>
/// <param name="DeviceChain">The disk's instance ID followed by its parents.</param>
public sealed record VolumeInfo(string Root, string? VolumeId, string? Label, string? FileSystem, long FreeBytes,
    long TotalBytes, int? DiskNumber, bool IsUsb, IReadOnlyList<string> DeviceChain);

public interface IVolumeSource
{
    IReadOnlyList<VolumeInfo> Volumes();
}
