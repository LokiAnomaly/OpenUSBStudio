// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Models;
using OpenUSBStudio.Core.Platform;

namespace OpenUSBStudio.Services;

public sealed record ActionPrompt(string Title, string Message, string Acknowledgement, string Button);

public sealed class DeviceManagementService(IDeviceControl control, IEventRepository events)
{
    /// <summary>Why the action is not offered for this device, or null.</summary>
    public static string? Refusal(DeviceAction action, UsbDevice device)
    {
        if (action != DeviceAction.Enable && device.IsConnected != true && action != DeviceAction.Uninstall)
            return "The device is not connected.";
        if (action != DeviceAction.Enable
            && device.Identity.InstanceId.Contains("ROOT_HUB", StringComparison.OrdinalIgnoreCase))
            return "A root hub carries every device on its controller, so this application does not change it.";
        return null;
    }

    public static ActionPrompt Prompt(DeviceAction action, string name, UsbDevice device)
    {
        var id = $"{name}\n{device.Identity.InstanceId}\n\n";
        var input = "If this is your only keyboard or mouse, or the drive Windows runs from, you can lock yourself out.";
        return action switch
        {
            DeviceAction.Enable => new("Enable device", id + "Windows will start the device again.",
                "I want to enable this device", "Enable"),
            DeviceAction.Disable => new("Disable device",
                id + "The device stops working until it is enabled again. " + input,
                "I understand and want to disable it", "Disable"),
            DeviceAction.Eject => new("Eject device",
                id + "Windows prepares the device for unplugging. It stays installed. Close open files first.",
                "I have saved my work on this device", "Eject"),
            _ => new("Uninstall device",
                id + "Removes this device and its settings from Windows. This is not ejecting. "
                + "Windows may install it again when it is next detected. " + input,
                "I understand and want to uninstall it", "Uninstall"),
        };
    }

    public async Task<OperationResult> RunAsync(DeviceAction action, DeviceIdentity identity)
    {
        var result = await control.RunAsync(action, identity.InstanceId);
        DeviceEventType? type = action switch
        {
            DeviceAction.Enable => DeviceEventType.Enabled,
            DeviceAction.Disable => DeviceEventType.Disabled,
            DeviceAction.Uninstall => DeviceEventType.Uninstalled,
            _ => null, // the removal notification records an eject
        };
        if (result.Success && type is { } t)
            await events.AddDeviceEventAsync(new(identity, t, DateTimeOffset.UtcNow, SourceKind.ConfigurationManager,
                "Requested in this application"));
        return result;
    }
}
