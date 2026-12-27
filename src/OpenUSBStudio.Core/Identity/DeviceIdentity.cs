// SPDX-License-Identifier: GPL-3.0-or-later
namespace OpenUSBStudio.Core.Identity;

/// <summary>One device instance on one machine. Windows compares these IDs without regard to case.</summary>
public sealed record DeviceIdentity
{
    public DeviceIdentity(string machineId, string instanceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(machineId);
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        MachineId = machineId;
        InstanceId = instanceId;
    }

    public string MachineId { get; }
    public string InstanceId { get; }

    public bool Equals(DeviceIdentity? other) =>
        other is not null
        && string.Equals(MachineId, other.MachineId, StringComparison.OrdinalIgnoreCase)
        && string.Equals(InstanceId, other.InstanceId, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => HashCode.Combine(
        StringComparer.OrdinalIgnoreCase.GetHashCode(MachineId),
        StringComparer.OrdinalIgnoreCase.GetHashCode(InstanceId));
}
