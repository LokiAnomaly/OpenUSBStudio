// SPDX-License-Identifier: GPL-3.0-or-later
using System.Text.Json;
using System.Xml.Linq;
using OpenUSBStudio.Core.Export;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Presentation;
using OpenUSBStudio.UsbIds;
using Xunit;

namespace OpenUSBStudio.Tests;

public class ExportTests
{
    private static ExportTable Table(params string?[] cells) => new("T <1>",
        cells.Select((_, i) => new ExportColumn($"c{i}", $"C{i}")).ToList(), [cells]);

    [Fact]
    public void Csv_quotes_and_neutralises_formulas()
    {
        var csv = Exporter.Write(Table("=cmd|'/c calc'!A1", "a,\"b\"", null), ExportFormat.Csv);
        Assert.Equal("C0,C1,C2\r\n'=cmd|'/c calc'!A1,\"a,\"\"b\"\"\",\r\n", csv);
    }

    [Fact]
    public void Html_and_xml_escape_device_strings()
    {
        var table = Table("<script>\u0001&");
        Assert.DoesNotContain("<script>", Exporter.Write(table, ExportFormat.Html));
        Assert.Equal("<script>&", XDocument.Parse(Exporter.Write(table, ExportFormat.Xml)).Root!.Value);
    }

    [Fact]
    public void Json_keeps_unknown_as_null()
    {
        using var json = JsonDocument.Parse(Exporter.Write(Table([null]), ExportFormat.Json));
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("rows")[0].GetProperty("c0").ValueKind);
    }

    [Fact]
    public void Hidden_columns_and_filtered_rows_are_not_exported()
    {
        var table = new TableViewModel(("a", "A", true), ("b", "B", false));
        table.SetRows([new TableRow(["one", "x"]), new TableRow(["two", "y"])]);
        table.SearchText = "TWO";
        var export = table.ToExport("t");
        Assert.Equal("two", Assert.Single(export.Rows).Single());
    }

    [Theory]
    [InlineData("port 9", "port 10")]
    [InlineData("abc", "ABD")]
    [InlineData("", "0")]
    public void Sorting_is_natural(string first, string second) =>
        Assert.True(NaturalComparer.Text(first, second) < 0);

    [Fact]
    public void UsbIds_parses_vendors_and_products_and_stops_at_other_tables()
    {
        var database = UsbIdDatabase.Parse(new StringReader(
            "# Version: 1.2\n1234  Vendor\n\tabcd  Product\n\t\t01  Interface\nC 00  Class\n\t01  Sub\n"));
        Assert.Equal("1.2", database.Version);
        Assert.Equal("Product", database.Product(0x1234, 0xABCD));
        Assert.Equal(1, database.VendorCount);
        Assert.Null(database.Vendor(0x0001));
    }

    [Fact]
    public void Class_codes_come_from_the_first_compatible_id_that_has_them()
    {
        Assert.Equal(((byte?)3, (byte?)1, (byte?)2),
            ClassCodes.FromCompatibleIds([@"USB\COMPOSITE", @"USB\Class_03&SubClass_01&Prot_02"]));
        Assert.Equal(((byte?)null, (byte?)null, (byte?)null), ClassCodes.FromCompatibleIds([@"USB\COMPOSITE"]));
    }
}
