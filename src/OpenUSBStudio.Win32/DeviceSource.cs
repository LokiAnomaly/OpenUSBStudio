// SPDX-License-Identifier: GPL-3.0-or-later
using Microsoft.Win32;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Win32.Native;

namespace OpenUSBStudio.Win32;

/// <summary>
/// USB and USBSTOR instances through SetupAPI and Configuration Manager. Past devices come from the
/// enumeration without DIGCF_PRESENT, which reads what Windows kept in the registry.
/// </summary>
public sealed class DeviceSource : IDeviceSource
{
    private static readonly string[] Enumerators = ["USB", "USBSTOR"];

    public string MachineId { get; } = ReadMachineId();

    public IReadOnlyList<DeviceObservation> Enumerate(CancellationToken ct)
    {
        var observations = new List<DeviceObservation>();
        foreach (var enumerator in Enumerators)
        {
            var present = SetupApi.DevNodes(enumerator, presentOnly: true).ToHashSet();
            foreach (var node in SetupApi.DevNodes(enumerator, presentOnly: false))
            {
                ct.ThrowIfCancellationRequested();
                if (Observe(node, present.Contains(node)) is { } observation) observations.Add(observation);
            }
        }
        return observations;
    }

    public DeviceObservation? Read(string instanceId)
    {
        // A normal locate succeeds only for a present device.
        if (CfgMgr.CM_Locate_DevNodeW(out var node, instanceId, 0) == CfgMgr.Success) return Observe(node, true);
        return CfgMgr.CM_Locate_DevNodeW(out node, instanceId, CfgMgr.LocatePhantom) == CfgMgr.Success
            ? Observe(node, false) : null;
    }

    private DeviceObservation? Observe(uint node, bool present)
    {
        var instanceId = CfgMgr.InstanceId(node);
        if (string.IsNullOrWhiteSpace(instanceId)) return null;

        var properties = DeviceProperties.All.Select(p => CfgMgr.Property(node, p.Name, p.Key, p.KeyName)).ToList();
        properties.Add(new(PropertyNames.IsPresent, present.ToString(), "SetupDiGetClassDevsW(DIGCF_PRESENT)"));

        var problem = properties.First(p => p.Name == PropertyNames.ProblemCode);
        if (present)
        {
            // CM_PROB_DISABLED is 22. A present device without a problem code is enabled.
            var disabled = problem.Value == "22";
            properties.Add(new(PropertyNames.IsDisabled, disabled.ToString(), "DEVPKEY_Device_ProblemCode",
                ValueOrigin.Derived));
        }
        return new DeviceObservation(new DeviceIdentity(MachineId, instanceId), SourceKind.ConfigurationManager,
            DateTimeOffset.UtcNow, properties);
    }

    private static string ReadMachineId()
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            if (key?.GetValue("MachineGuid") is string { Length: > 0 } guid) return guid;
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
        return Environment.MachineName;
    }
}
