// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Identity;

namespace OpenUSBStudio.Core.Models;

/// <summary>A summary built from observations. Null means unknown.</summary>
public sealed class UsbDevice
{
    public required DeviceIdentity Identity { get; init; }

    public ushort? Vid { get; init; }
    public ushort? Pid { get; init; }
    public string? Revision { get; init; }
    public string? SerialNumber { get; init; }

    public string? VendorName { get; init; }
    public string? ProductName { get; init; }
    public string? FriendlyName { get; init; }

    public byte? Class { get; init; }
    public byte? SubClass { get; init; }
    public byte? Protocol { get; init; }

    public Guid? ContainerId { get; init; }
    public string? DriverKey { get; init; }
    public string? InfPath { get; init; }

    public bool? IsConnected { get; init; }
    public bool? IsDisabled { get; init; }
}
