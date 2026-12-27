// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Usb;

namespace OpenUSBStudio.Core.Platform;

public interface ITopologySource
{
    /// <summary>Controllers, hubs and port states as they are now. Read-only requests.</summary>
    BusData Read(CancellationToken ct);
}

public sealed record DeviceChange(string InstanceId, bool Arrived, DateTimeOffset TimeUtc);

public interface IDeviceNotifications : IDisposable
{
    /// <summary>Raised on a system thread. Handlers must return quickly.</summary>
    event Action<DeviceChange>? Changed;
    void Start();
    void Stop();
}

public enum ChannelState { Available, Disabled, NotFound, AccessDenied, Failed }

public sealed record ChannelStatus(ChannelState State, string? Message = null);

/// <summary>Reads event logs. It never changes, enables or clears a channel.</summary>
public interface IEventLogReader
{
    ChannelStatus Check(string channel);

    /// <summary>Newest first, as XML. <paramref name="source"/> is a channel name or an .evtx path.</summary>
    IEnumerable<string> Query(string source, bool isFile, string xpath, int limit, CancellationToken ct);
}
