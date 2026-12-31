// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Platform;

namespace OpenUSBStudio.Services;

public sealed record CleanupResult(int Removed, int Failed, bool Cancelled = false, bool NeedsRestart = false,
    string? Message = null);

/// <summary>Removes devices that are not connected, from Windows and from this application's history.</summary>
public sealed class DeviceCleanupService(IDeviceRemover remover, IDeviceSource source,
    IObservationRepository observations, DeviceInventoryService inventory)
{
    private const int UserCancelled = 1223;

    public static IReadOnlyList<DeviceRecord> Candidates(IEnumerable<DeviceRecord> records) => records
        .Where(r => r.Device.IsConnected != true
            && !r.Device.Identity.InstanceId.Contains("ROOT_HUB", StringComparison.OrdinalIgnoreCase))
        .ToList();

    public async Task<CleanupResult> RunAsync(IReadOnlyList<DeviceRecord> candidates)
    {
        // Ask Windows again: a device may have been plugged in since the list was read.
        var (absent, known) = await Task.Run(() =>
        {
            var gone = new List<DeviceRecord>();
            var installed = new List<string>();
            foreach (var record in candidates)
            {
                var now = source.Read(record.Device.Identity.InstanceId);
                if (IsPresent(now)) continue;
                gone.Add(record);
                if (now != null) installed.Add(record.Device.Identity.InstanceId);
            }
            return (gone, installed);
        });

        OperationResult? result = null;
        if (known.Count > 0)
        {
            result = await remover.RemoveAsync(known);
            if (result.Error == UserCancelled) return new(0, 0, Cancelled: true);
        }

        // What Windows says now is the result, whatever the helper reported.
        var removed = await Task.Run(() => absent
            .Where(r => source.Read(r.Device.Identity.InstanceId) is null)
            .Select(r => r.Device.Identity).ToList());
        await observations.DeleteAsync(removed);
        inventory.Forget(removed);
        return new(removed.Count, absent.Count - removed.Count, NeedsRestart: result?.NeedsRestart == true,
            Message: result is { Success: false } ? result.Message : null);
    }

    private static bool IsPresent(DeviceObservation? observation) => observation?.Properties
        .Any(p => p.Name == PropertyNames.IsPresent && p.Value == bool.TrueString) == true;
}
