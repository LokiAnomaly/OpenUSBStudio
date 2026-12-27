// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;

namespace OpenUSBStudio.Core.Identity;

/// <summary>The parts that can be read from a PnP instance ID. Anything not there stays null.</summary>
public sealed record InstanceId(string Enumerator, string DeviceId, string Suffix)
{
    public ushort? Vid => Hex("VID_");
    public ushort? Pid => Hex("PID_");

    /// <summary>Interface number of a composite device's child node.</summary>
    public byte? InterfaceNumber => Hex("MI_") is { } value and <= byte.MaxValue ? (byte)value : null;

    /// <summary>Windows makes up the suffix when the device has no usable serial; its second character is then '&amp;'.</summary>
    public bool IsSuffixGenerated => Suffix.Length > 1 && Suffix[1] == '&';

    public string? SerialNumber
    {
        get
        {
            if (IsSuffixGenerated) return null;
            if (Is("USB")) return Suffix;
            if (!Is("USBSTOR")) return null;

            // USBSTOR appends "&<logical unit>" to the serial.
            var cut = Suffix.LastIndexOf('&');
            var hasUnit = cut > 0 && cut < Suffix.Length - 1 && Suffix[(cut + 1)..].All(char.IsAsciiDigit);
            return hasUnit ? Suffix[..cut] : Suffix;
        }
    }

    public static InstanceId? TryParse(string? text)
    {
        var parts = text?.Split('\\');
        return parts is { Length: 3 } && parts.All(p => p.Length > 0)
            ? new InstanceId(parts[0], parts[1], parts[2])
            : null;
    }

    /// <summary>
    /// The instance ID inside a device interface path such as
    /// \\?\USB#VID_1234&amp;PID_ABCD#SERIAL#{interface-class}.
    /// </summary>
    public static string? FromInterfacePath(string? path)
    {
        if (path is null || !path.StartsWith(@"\\?\", StringComparison.Ordinal)) return null;
        var end = path.LastIndexOf("#{", StringComparison.Ordinal);
        if (end <= 4) return null;
        var id = path[4..end].Replace('#', '\\');
        return TryParse(id) is null ? null : id;
    }

    /// <summary>The revision is in a hardware ID (…&amp;REV_0100), not in a USB instance ID.</summary>
    public static string? RevisionFromHardwareId(string? hardwareId) =>
        hardwareId?.Split('\\', '&')
            .FirstOrDefault(p => p.StartsWith("REV_", StringComparison.OrdinalIgnoreCase) && p.Length > 4)?[4..];

    private bool Is(string enumerator) => Enumerator.Equals(enumerator, StringComparison.OrdinalIgnoreCase);

    private ushort? Hex(string prefix)
    {
        var token = DeviceId.Split('&').FirstOrDefault(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        return token != null && ushort.TryParse(token.AsSpan(prefix.Length), NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture, out var value) ? value : null;
    }
}
