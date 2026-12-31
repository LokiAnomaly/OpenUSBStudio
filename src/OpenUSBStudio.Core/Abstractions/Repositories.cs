// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Models;

namespace OpenUSBStudio.Core.Abstractions;

public sealed record DeviceHistory(DeviceIdentity Identity, DateTimeOffset FirstSeenUtc, DateTimeOffset LastSeenUtc);

public interface IObservationRepository
{
    Task AddAsync(DeviceObservation observation, CancellationToken ct = default);
    Task<IReadOnlyList<DeviceObservation>> GetAsync(DeviceIdentity identity, CancellationToken ct = default);
    /// <summary>Records that a known device was observed again, unchanged.</summary>
    Task TouchAsync(DeviceIdentity identity, DateTimeOffset seenUtc, CancellationToken ct = default);
    /// <summary>Forgets these devices and everything observed about them.</summary>
    Task DeleteAsync(IReadOnlyCollection<DeviceIdentity> identities, CancellationToken ct = default);
    /// <summary>First and last time this application observed each device. Not connection times.</summary>
    Task<IReadOnlyList<DeviceHistory>> GetDevicesAsync(CancellationToken ct = default);
}

public interface IEventRepository
{
    Task AddDeviceEventAsync(DeviceEvent item, CancellationToken ct = default);
    Task<IReadOnlyList<DeviceEvent>> GetDeviceEventsAsync(int limit, CancellationToken ct = default);
    /// <summary>Deletes the recorded arrivals, removals and device actions. Nothing else.</summary>
    Task ClearDeviceEventsAsync(CancellationToken ct = default);
    /// <summary>Deletes this application's copy of the storage records. Windows logs are not touched.</summary>
    Task ClearStorageEventsAsync(CancellationToken ct = default);
    /// <summary>Returns false if the record was already stored.</summary>
    Task<bool> AddStorageEventAsync(StorageEvent item, CancellationToken ct = default);
    Task<IReadOnlyList<StorageEvent>> GetStorageEventsAsync(int limit, CancellationToken ct = default);
}

public interface IFindingRepository
{
    Task AddAsync(DiagnosticFinding finding, CancellationToken ct = default);
    Task<IReadOnlyList<DiagnosticFinding>> GetAllAsync(CancellationToken ct = default);
}

public interface ICorrelationRepository
{
    Task ReplaceAllAsync(IReadOnlyCollection<Correlation> correlations, CancellationToken ct = default);
    Task<IReadOnlyList<Correlation>> GetAllAsync(CancellationToken ct = default);
}

public interface ISettingsRepository
{
    Task SetAsync(string key, string value, CancellationToken ct = default);
    Task<string?> GetAsync(string key, CancellationToken ct = default);
}

public interface IHistoryMaintenance
{
    /// <summary>Deletes what this application collected. Settings and Windows records are not touched.</summary>
    Task ClearHistoryAsync(CancellationToken ct = default);
}
