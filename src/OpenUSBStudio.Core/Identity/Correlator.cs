// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Models;

namespace OpenUSBStudio.Core.Identity;

public enum CorrelationKind { SameSerial, SameContainer, DuplicateSerial }

/// <summary>A link between two instances. It never merges them.</summary>
public sealed record Correlation(DeviceIdentity First, DeviceIdentity Second, CorrelationKind Kind, Confidence Confidence);

public static class Correlator
{
    // Windows puts devices that are part of the computer in this shared container.
    private static readonly Guid SystemContainer = new("00000000-0000-0000-ffff-ffffffffffff");

    public static IEnumerable<Correlation> Correlate(UsbDevice a, UsbDevice b)
    {
        if (a.Identity.Equals(b.Identity)) yield break;
        var sameMachine = string.Equals(a.Identity.MachineId, b.Identity.MachineId, StringComparison.OrdinalIgnoreCase);

        if (a.Vid != null && a.Pid != null && a.Vid == b.Vid && a.Pid == b.Pid
            && !string.IsNullOrEmpty(a.SerialNumber)
            && string.Equals(a.SerialNumber, b.SerialNumber, StringComparison.OrdinalIgnoreCase))
        {
            // Two units present at once cannot be the same unit, so the serial is duplicated.
            yield return sameMachine && a.IsConnected == true && b.IsConnected == true
                ? new Correlation(a.Identity, b.Identity, CorrelationKind.DuplicateSerial, Confidence.High)
                : new Correlation(a.Identity, b.Identity, CorrelationKind.SameSerial, Confidence.Medium);
        }

        if (sameMachine && a.ContainerId is { } container && container == b.ContainerId
            && container != Guid.Empty && container != SystemContainer)
            yield return new Correlation(a.Identity, b.Identity, CorrelationKind.SameContainer, Confidence.High);
    }
}
