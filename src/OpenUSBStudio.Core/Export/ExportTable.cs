// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Xml;

namespace OpenUSBStudio.Core.Export;

public enum ExportFormat { Csv, Json, Xml, Html, Text }

public sealed record ExportColumn(string Key, string Header);

/// <summary>The one export model for every module. Rows hold one cell per column; null means unknown.</summary>
public sealed record ExportTable(string Title, IReadOnlyList<ExportColumn> Columns, IReadOnlyList<IReadOnlyList<string?>> Rows);

public static class TimeText
{
    /// <summary>The timestamp convention for screens and exports: UTC, marked as such.</summary>
    public static string Format(DateTimeOffset? time) =>
        time is { } t ? t.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture) : "";
}

public static class Exporter
{
    public static ExportFormat FromExtension(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".json" => ExportFormat.Json,
        ".xml" => ExportFormat.Xml,
        ".html" or ".htm" => ExportFormat.Html,
        ".txt" => ExportFormat.Text,
        _ => ExportFormat.Csv,
    };

    public static string Write(ExportTable table, ExportFormat format) => format switch
    {
        ExportFormat.Csv => Csv(table),
        ExportFormat.Json => Json(table),
        ExportFormat.Xml => Xml(table),
        ExportFormat.Html => Html(table),
        _ => Text(table),
    };

    private static string Csv(ExportTable table)
    {
        var text = new StringBuilder();
        void Line(IEnumerable<string?> cells) => text.Append(string.Join(',', cells.Select(Cell))).Append("\r\n");
        Line(table.Columns.Select(c => c.Header));
        foreach (var row in table.Rows) Line(row);
        return text.ToString();

        // Device strings are untrusted: a leading =, +, -, @ would run as a spreadsheet formula.
        static string Cell(string? value)
        {
            var v = value ?? "";
            if (v.Length > 0 && v[0] is '=' or '+' or '-' or '@' or '\t' or '\r') v = "'" + v;
            return v.AsSpan().IndexOfAny(",\"\r\n") < 0 ? v : "\"" + v.Replace("\"", "\"\"") + "\"";
        }
    }

    private static string Json(ExportTable table)
    {
        var rows = table.Rows.Select(r => table.Columns.Select((c, i) => (c.Key, Value: r[i]))
            .ToDictionary(p => p.Key, p => p.Value));
        return JsonSerializer.Serialize(new { title = table.Title, rows }, new JsonSerializerOptions { WriteIndented = true });
    }

    private static string Xml(ExportTable table)
    {
        var text = new StringBuilder();
        using (var xml = XmlWriter.Create(text, new XmlWriterSettings { Indent = true, OmitXmlDeclaration = true }))
        {
            xml.WriteStartElement("export");
            xml.WriteAttributeString("title", Clean(table.Title));
            foreach (var row in table.Rows)
            {
                xml.WriteStartElement("row");
                for (var i = 0; i < table.Columns.Count; i++)
                    xml.WriteElementString(XmlConvert.EncodeLocalName(table.Columns[i].Key), Clean(row[i] ?? ""));
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }
        return text.ToString();

        // XML 1.0 cannot carry most control characters, not even escaped.
        static string Clean(string value) =>
            new(value.Where(c => XmlConvert.IsXmlChar(c) || char.IsSurrogate(c)).ToArray());
    }

    private static string Html(ExportTable table)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
        var text = new StringBuilder("<!DOCTYPE html>\n<html><head><meta charset=\"utf-8\"><title>")
            .Append(E(table.Title)).Append("</title><style>body{font-family:Segoe UI,sans-serif}table{border-collapse:collapse}")
            .Append("td,th{border:1px solid #ccc;padding:4px 8px;text-align:left;vertical-align:top}</style></head><body><h1>")
            .Append(E(table.Title)).Append("</h1><table>\n<tr>");
        foreach (var column in table.Columns) text.Append("<th>").Append(E(column.Header)).Append("</th>");
        text.Append("</tr>\n");
        foreach (var row in table.Rows)
        {
            text.Append("<tr>");
            foreach (var cell in row) text.Append("<td>").Append(E(cell)).Append("</td>");
            text.Append("</tr>\n");
        }
        return text.Append("</table></body></html>\n").ToString();
    }

    private static string Text(ExportTable table)
    {
        var width = table.Columns.Count == 0 ? 0 : table.Columns.Max(c => c.Header.Length);
        var text = new StringBuilder(table.Title).Append("\r\n");
        foreach (var row in table.Rows)
        {
            text.Append("\r\n");
            for (var i = 0; i < table.Columns.Count; i++)
                text.Append(table.Columns[i].Header.PadRight(width)).Append(" : ")
                    .Append((row[i] ?? "").ReplaceLineEndings(" ")).Append("\r\n");
        }
        return text.ToString();
    }
}
