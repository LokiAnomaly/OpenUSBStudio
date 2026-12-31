// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Platform;

namespace OpenUSBStudio.Tests;

// Synthetic data for tests only. Nothing here ships in the application.
internal sealed class FakeDevices : IDeviceSource
{
    public string MachineId => "test-pc";
    public List<DeviceObservation> Items { get; } = [];
    // Stamped at read time, as the real source does.
    public IReadOnlyList<DeviceObservation> Enumerate(CancellationToken ct) =>
        Items.Select(o => o with { CollectedUtc = DateTimeOffset.UtcNow }).ToList();
    public DeviceObservation? Read(string instanceId) =>
        Items.FirstOrDefault(o => o.Identity.InstanceId.Equals(instanceId, StringComparison.OrdinalIgnoreCase));

    public static DeviceObservation Observation(string instanceId, bool present,
        params (string Name, string Value)[] values) =>
        new(new DeviceIdentity("test-pc", instanceId), SourceKind.ConfigurationManager, DateTimeOffset.UtcNow,
            values.Append((Name: PropertyNames.IsPresent, Value: present.ToString()))
                .Select(v => new PropertyEvidence(v.Name, v.Value, "test")).ToList());
}

internal sealed class FakeObservations : IObservationRepository
{
    public List<DeviceObservation> Added { get; } = [];
    public Task AddAsync(DeviceObservation observation, CancellationToken ct = default)
    {
        Added.Add(observation);
        return Task.CompletedTask;
    }
    public Task TouchAsync(DeviceIdentity identity, DateTimeOffset seenUtc, CancellationToken ct = default) =>
        Task.CompletedTask;
    public Task DeleteAsync(IReadOnlyCollection<DeviceIdentity> identities, CancellationToken ct = default)
    {
        Added.RemoveAll(o => identities.Contains(o.Identity));
        return Task.CompletedTask;
    }
    public Task<IReadOnlyList<DeviceObservation>> GetAsync(DeviceIdentity identity, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DeviceObservation>>(Added.Where(o => o.Identity.Equals(identity)).ToList());
    public Task<IReadOnlyList<DeviceHistory>> GetDevicesAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DeviceHistory>>(Added.GroupBy(o => o.Identity)
            .Select(g => new DeviceHistory(g.Key, g.Min(o => o.CollectedUtc), g.Max(o => o.CollectedUtc))).ToList());
}

internal sealed class FakeCorrelations : ICorrelationRepository
{
    public IReadOnlyList<Correlation> All { get; private set; } = [];
    public Task ReplaceAllAsync(IReadOnlyCollection<Correlation> correlations, CancellationToken ct = default)
    {
        All = correlations.ToList();
        return Task.CompletedTask;
    }
    public Task<IReadOnlyList<Correlation>> GetAllAsync(CancellationToken ct = default) => Task.FromResult(All);
}
