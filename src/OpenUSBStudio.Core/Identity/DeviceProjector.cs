// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Models;

namespace OpenUSBStudio.Core.Identity;

public sealed record PropertySource(PropertyEvidence Evidence, DeviceObservation Observation);

public sealed record DeviceProjection(UsbDevice Device, IReadOnlyDictionary<string, PropertySource> Provenance);

public static class DeviceProjector
{
    /// <summary>
    /// Takes the newest readable value of each property. A later failed read does not erase an older value.
    /// Connection and disabled state count only if a live source reported them since <paramref name="liveSinceUtc"/>.
    /// </summary>
    public static DeviceProjection Project(IEnumerable<DeviceObservation> observations, DateTimeOffset liveSinceUtc)
    {
        var ordered = observations.OrderBy(o => o.CollectedUtc).ToList();
        if (ordered.Count == 0) throw new ArgumentException("No observations.", nameof(observations));
        var identity = ordered[0].Identity;
        if (ordered.Any(o => !o.Identity.Equals(identity)))
            throw new ArgumentException("Observations belong to different devices.", nameof(observations));

        var found = new Dictionary<string, PropertySource>(StringComparer.Ordinal);
        foreach (var observation in ordered)
            foreach (var property in observation.Properties)
            {
                if (property.Status != ReadStatus.Ok || string.IsNullOrEmpty(property.Value)) continue;
                var isState = property.Name is PropertyNames.IsPresent or PropertyNames.IsDisabled;
                var isLive = observation.Source is SourceKind.SetupApi or SourceKind.ConfigurationManager
                    && observation.CollectedUtc >= liveSinceUtc;
                if (isState && !isLive) continue;
                found[property.Name] = new PropertySource(property, observation);
            }

        string? Text(string name) => found.GetValueOrDefault(name)?.Evidence.Value;
        byte? Number(string name) =>
            byte.TryParse(Text(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;
        bool? Flag(string name) => bool.TryParse(Text(name), out var b) ? b : null;

        var parsed = InstanceId.TryParse(identity.InstanceId);
        var device = new UsbDevice
        {
            Identity = identity,
            Vid = parsed?.Vid,
            Pid = parsed?.Pid,
            SerialNumber = parsed?.SerialNumber,
            Revision = InstanceId.RevisionFromHardwareId(Text(PropertyNames.HardwareId)),
            VendorName = Text(PropertyNames.VendorName),
            ProductName = Text(PropertyNames.ProductName),
            FriendlyName = Text(PropertyNames.FriendlyName),
            Class = Number(PropertyNames.Class),
            SubClass = Number(PropertyNames.SubClass),
            Protocol = Number(PropertyNames.Protocol),
            ContainerId = Guid.TryParse(Text(PropertyNames.ContainerId), out var container) ? container : null,
            DriverKey = Text(PropertyNames.DriverKey),
            InfPath = Text(PropertyNames.InfPath),
            IsConnected = Flag(PropertyNames.IsPresent),
            IsDisabled = Flag(PropertyNames.IsDisabled),
        };
        return new DeviceProjection(device, found);
    }
}
