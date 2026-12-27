// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Diagnostics;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Models;
using OpenUSBStudio.Core.Storage;
using OpenUSBStudio.Core.Usb;

namespace OpenUSBStudio.Services;

public sealed class DiagnosticsService(DeviceInventoryService inventory, TopologyService topology,
    IEventRepository events, IFindingRepository findings)
{
    public async Task<IReadOnlyList<DiagnosticFinding>> RunAsync(CancellationToken ct = default)
    {
        var records = await inventory.RefreshAsync(ct);
        var extra = new List<DiagnosticFinding>();
        var ports = new Dictionary<string, PortData>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var roots = await topology.RefreshAsync(ct);
            foreach (var node in roots.SelectMany(TopologyBuilder.Flatten))
            {
                if (node.InstanceId != null && node.Port != null) ports[node.InstanceId] = node.Port;
                foreach (var child in node.Children)
                    if (child.Port != null && node.InstanceId != null
                        && DiagnosticEngine.PortFailure(child.Port, node.InstanceId, DateTimeOffset.UtcNow) is { } f)
                        extra.Add(f);
            }
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException)
        {
            extra.Add(new("TOPOLOGY_UNAVAILABLE", null, e.Message, "Hub queries", DateTimeOffset.UtcNow,
                Confidence.High, "Port and speed checks did not run.", "Nothing about any device."));
        }

        // State comes from the latest read only. An older value must not outlive a change.
        var facts = records.Select(r =>
        {
            string? Now(string name) => r.Latest.Properties
                .FirstOrDefault(p => p.Name == name && p.Status == ReadStatus.Ok)?.Value;
            return new DeviceFacts(r.Device,
                int.TryParse(Now(PropertyNames.ProblemCode), NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out var code) ? code : null,
                Now(PropertyNames.Parent), r.Latest.CollectedUtc, r.Latest.Properties,
                ports.GetValueOrDefault(r.Device.Identity.InstanceId));
        });

        var devices = records.Select(r => r.Device).ToList();
        var storage = await events.GetStorageEventsAsync(1000, ct);
        var unmatched = storage.Count(e => StorageEventParser.IsUsb(e) && StorageCorrelator.Match(e, devices) is null);
        if (unmatched > 0)
            extra.Add(new("STORAGE_UNMATCHED", null, $"{unmatched} stored USB storage records match no known instance.",
                "Storage history", DateTimeOffset.UtcNow, Confidence.High, "No link to a current record was found.",
                "Not that the records are wrong; Windows may have removed the device entry since."));

        var all = DiagnosticEngine.Run(facts, await events.GetDeviceEventsAsync(2000, ct)).Concat(extra).ToList();

        // Keep one stored copy of each distinct finding.
        var stored = (await findings.GetAllAsync(ct)).Select(f => (f.Code, f.Device, f.Observed)).ToHashSet();
        foreach (var finding in all.Where(f => stored.Add((f.Code, f.Device, f.Observed))))
            await findings.AddAsync(finding, ct);
        return all;
    }
}
