// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Text;

namespace OpenUSBStudio.UsbIds;

/// <summary>Vendor and product names from usb.ids. Works offline.</summary>
public sealed class UsbIdDatabase
{
    private readonly Dictionary<ushort, string> _vendors = [];
    private readonly Dictionary<(ushort, ushort), string> _products = [];

    public string? Version { get; private set; }
    public int VendorCount => _vendors.Count;

    public string? Vendor(ushort? vid) => vid is { } v ? _vendors.GetValueOrDefault(v) : null;

    public string? Product(ushort? vid, ushort? pid) =>
        vid is { } v && pid is { } p ? _products.GetValueOrDefault((v, p)) : null;

    public static UsbIdDatabase Parse(TextReader reader)
    {
        var database = new UsbIdDatabase();
        ushort? vendor = null;
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith('#'))
            {
                var at = line.IndexOf("Version:", StringComparison.Ordinal);
                if (at >= 0) database.Version ??= line[(at + 8)..].Trim();
                continue;
            }
            if (line.Length == 0) continue;
            if (line[0] != '\t')
            {
                // Class and language tables follow the vendors and do not start with four hex digits.
                vendor = TryEntry(line, out var id, out var name) ? id : null;
                if (vendor is { } v) database._vendors[v] = name;
            }
            else if (vendor is { } v && line.Length > 1 && line[1] != '\t'
                     && TryEntry(line[1..], out var id, out var name))
                database._products[(v, id)] = name;
        }
        return database;
    }

    /// <summary>The file at <paramref name="overridePath"/> if it is a usable list, otherwise the bundled copy.</summary>
    public static UsbIdDatabase Load(string? overridePath = null)
    {
        if (overridePath != null && File.Exists(overridePath))
        {
            using var file = new StreamReader(overridePath, Encoding.UTF8);
            var custom = Parse(file);
            if (custom.VendorCount > 0) return custom;
        }
        using var stream = typeof(UsbIdDatabase).Assembly.GetManifestResourceStream("usb.ids")
            ?? throw new InvalidOperationException("The bundled usb.ids is missing.");
        using var bundled = new StreamReader(stream, Encoding.UTF8);
        return Parse(bundled);
    }

    private static bool TryEntry(string line, out ushort id, out string name)
    {
        name = "";
        id = 0;
        if (line.Length < 7 || line[4] != ' ' || line[5] != ' ') return false;
        if (!ushort.TryParse(line.AsSpan(0, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out id))
            return false;
        name = line[6..].Trim();
        return name.Length > 0;
    }
}
