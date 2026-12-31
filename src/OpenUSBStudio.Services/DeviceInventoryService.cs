// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Models;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.UsbIds;

namespace OpenUSBStudio.Services;

/// <param name="FirstObservedUtc">When this application first saw it. Not a connection time.</param>
public sealed record DeviceRecord(DeviceProjection Projection, DateTimeOffset FirstObservedUtc,
    DateTimeOffset LastObservedUtc, DeviceObservation Latest)
{
    public UsbDevice Device => Projection.Device;
    public string? Value(string name) => Projection.Provenance.GetValueOrDefault(name)?.Evidence.Value;

    public string Name => Device.FriendlyName ?? Value(PropertyNames.BusReportedName)
        ?? Device.ProductName ?? Value(PropertyNames.DeviceDescription) ?? Device.Identity.InstanceId;
}

public sealed class DeviceInventoryService(IDeviceSource source, IObservationRepository observations,
    ICorrelationRepository correlations, UsbIdDatabase usbIds)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<DeviceIdentity, DeviceObservation> _stored = [];

    public IReadOnlyList<DeviceRecord> Current { get; private set; } = [];
    public UsbIdDatabase UsbIds { get; set; } = usbIds;

    /// <summary>Called after the database was cleared.</summary>
    public void ForgetStored()
    {
        _stored.Clear();
        Current = [];
    }

    /// <summary>Called after these devices were deleted.</summary>
    public void Forget(IReadOnlyCollection<DeviceIdentity> identities)
    {
        var gone = identities.ToHashSet();
        foreach (var id in gone) _stored.Remove(id);
        Current = Current.Where(r => !gone.Contains(r.Device.Identity)).ToList();
    }

    public async Task<IReadOnlyList<DeviceRecord>> RefreshAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var start = DateTimeOffset.UtcNow;
            var fresh = await Task.Run(() => source.Enumerate(ct), ct).ConfigureAwait(false);
            var history = (await observations.GetDevicesAsync(ct).ConfigureAwait(false))
                .ToDictionary(h => h.Identity);
            var records = new List<DeviceRecord>(fresh.Count);

            foreach (var raw in fresh)
            {
                var observation = AddNames(raw);
                var id = observation.Identity;
                if (!_stored.TryGetValue(id, out var previous) && history.ContainsKey(id))
                    previous = (await observations.GetAsync(id, ct).ConfigureAwait(false)).LastOrDefault();

                // Store only changes, so that refreshing does not grow the database.
                if (previous != null && Same(previous, observation))
                {
                    await observations.TouchAsync(id, observation.CollectedUtc, ct).ConfigureAwait(false);
                    _stored[id] = previous;
                }
                else
                {
                    await observations.AddAsync(observation, ct).ConfigureAwait(false);
                    _stored[id] = observation;
                }

                DeviceObservation[] evidence = previous is null ? [observation] : [previous, observation];
                var first = history.TryGetValue(id, out var h) ? h.FirstSeenUtc : observation.CollectedUtc;
                records.Add(new DeviceRecord(DeviceProjector.Project(evidence, start), first, observation.CollectedUtc, observation));
            }

            // Devices Windows no longer reports, remembered only by this application.
            var reported = fresh.Select(o => o.Identity).ToHashSet();
            foreach (var item in history.Values.Where(h => !reported.Contains(h.Identity)))
            {
                var old = await observations.GetAsync(item.Identity, ct).ConfigureAwait(false);
                if (old.Count > 0)
                    records.Add(new DeviceRecord(DeviceProjector.Project(old, start), item.FirstSeenUtc, item.LastSeenUtc, old[^1]));
            }

            await correlations.ReplaceAllAsync(Correlate(records), ct).ConfigureAwait(false);
            return Current = records;
        }
        finally { _gate.Release(); }
    }

    private static List<Correlation> Correlate(List<DeviceRecord> records)
    {
        var found = new List<Correlation>();
        for (var i = 0; i < records.Count; i++)
            for (var j = i + 1; j < records.Count; j++)
                found.AddRange(Correlator.Correlate(records[i].Device, records[j].Device));
        return found;
    }

    /// <summary>Adds class codes and usb.ids names, marked as derived.</summary>
    public DeviceObservation AddNames(DeviceObservation observation)
    {
        var properties = observation.Properties.ToList();
        void Derive(string name, string? value, string from, Confidence confidence = Confidence.High)
        {
            if (value != null)
                properties.Add(new(name, value, from, ValueOrigin.Derived, confidence));
        }

        var id = InstanceId.TryParse(observation.Identity.InstanceId);
        var database = $"usb.ids {UsbIds.Version}";
        Derive(PropertyNames.VendorName, UsbIds.Vendor(id?.Vid), database, Confidence.Medium);
        Derive(PropertyNames.ProductName, UsbIds.Product(id?.Vid, id?.Pid), database, Confidence.Medium);

        var compatible = properties.FirstOrDefault(p => p.Name == PropertyNames.CompatibleIds)?.Value?.Split('\n') ?? [];
        var (type, sub, protocol) = ClassCodes.FromCompatibleIds(compatible);
        Derive(PropertyNames.Class, type?.ToString(CultureInfo.InvariantCulture), "Compatible ID");
        Derive(PropertyNames.SubClass, sub?.ToString(CultureInfo.InvariantCulture), "Compatible ID");
        Derive(PropertyNames.Protocol, protocol?.ToString(CultureInfo.InvariantCulture), "Compatible ID");
        return observation with { Properties = properties };
    }

    private static bool Same(DeviceObservation a, DeviceObservation b) =>
        a.Source == b.Source && a.Properties.SequenceEqual(b.Properties);
}
