// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;

namespace OpenUSBStudio.Core.Identity;

/// <summary>USB class triple, read from a compatible ID such as USB\Class_08&amp;SubClass_06&amp;Prot_50.</summary>
public static class ClassCodes
{
    public static (byte? Class, byte? SubClass, byte? Protocol) FromCompatibleIds(IEnumerable<string> ids)
    {
        foreach (var id in ids)
        {
            var parts = id.Split('\\', '&');
            byte? Find(string prefix)
            {
                var part = parts.FirstOrDefault(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
                return part != null && byte.TryParse(part.AsSpan(prefix.Length), NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out var value) ? value : null;
            }
            // The first ID that names a class is the most specific one.
            if (Find("Class_") is { } c) return (c, Find("SubClass_"), Find("Prot_"));
        }
        return (null, null, null);
    }

    public static string Name(byte code) => code switch
    {
        0x00 => "Defined per interface", 0x01 => "Audio", 0x02 => "Communications", 0x03 => "Human interface",
        0x05 => "Physical", 0x06 => "Still image", 0x07 => "Printer", 0x08 => "Mass storage", 0x09 => "Hub",
        0x0A => "CDC data", 0x0B => "Smart card", 0x0D => "Content security", 0x0E => "Video",
        0x0F => "Personal healthcare", 0x10 => "Audio/video", 0x11 => "Billboard", 0x12 => "Type-C bridge",
        0xDC => "Diagnostic", 0xE0 => "Wireless", 0xEF => "Miscellaneous", 0xFE => "Application specific",
        0xFF => "Vendor specific", _ => "Unassigned",
    };
}
