// SPDX-License-Identifier: GPL-3.0-or-later
using System.Collections;
using System.Text;
using OpenUSBStudio.Core.Export;

namespace OpenUSBStudio.Presentation;

public sealed class ColumnViewModel(int index, string key, string header, bool visible) : ViewModelBase
{
    private bool _visible = visible;
    public int Index { get; } = index;
    public string Key { get; } = key;
    public string Header { get; } = header;
    public bool IsVisible { get => _visible; set { _visible = value; Raise(); } }
}

public sealed class TableRow(string[] cells, object? tag = null)
{
    public string[] Cells { get; } = cells;
    public object? Tag { get; } = tag;
}

public sealed class TableViewModel : ViewModelBase
{
    private IReadOnlyList<TableRow> _all = [];
    private Func<TableRow, bool> _filter = _ => true;
    private string _search = "";
    private TableRow? _selected;

    /// <param name="columns">Key, header and whether shown at first.</param>
    public TableViewModel(params (string Key, string Header, bool Visible)[] columns) =>
        Columns = columns.Select((c, i) => new ColumnViewModel(i, c.Key, c.Header, c.Visible)).ToList();

    public IReadOnlyList<ColumnViewModel> Columns { get; }
    public IReadOnlyList<TableRow> Rows { get; private set; } = [];
    public string Count => Rows.Count == _all.Count ? $"{_all.Count} rows" : $"{Rows.Count} of {_all.Count} rows";

    public string SearchText
    {
        get => _search;
        set { _search = value ?? ""; Raise(); Apply(); }
    }

    public Func<TableRow, bool> Filter { set { _filter = value; Apply(); } }

    public TableRow? SelectedRow
    {
        get => _selected;
        set { _selected = value; Raise(); }
    }

    /// <summary>Replaces the rows. <paramref name="key"/> keeps the selection on the same item.</summary>
    public void SetRows(IReadOnlyList<TableRow> rows, Func<TableRow, object?>? key = null)
    {
        var selected = key != null && _selected != null ? key(_selected) : null;
        _all = rows;
        Apply();
        SelectedRow = selected is null ? null : Rows.FirstOrDefault(r => Equals(key!(r), selected));
    }

    public ExportTable ToExport(string title)
    {
        var shown = Columns.Where(c => c.IsVisible).ToList();
        return new ExportTable(title, shown.Select(c => new ExportColumn(c.Key, c.Header)).ToList(),
            Rows.Select(r => (IReadOnlyList<string?>)shown.Select(c => (string?)r.Cells[c.Index]).ToList()).ToList());
    }

    private void Apply()
    {
        var search = _search.Trim();
        Rows = _all.Where(r => _filter(r)
            && (search.Length == 0 || r.Cells.Any(c => c.Contains(search, StringComparison.OrdinalIgnoreCase)))).ToList();
        Raise(nameof(Rows));
        Raise(nameof(Count));
    }
}

/// <summary>Sorts digit runs by value, so that 9 comes before 10.</summary>
public sealed class NaturalComparer(int column, bool descending) : IComparer
{
    public int Compare(object? x, object? y)
    {
        var result = Text(((TableRow)x!).Cells[column], ((TableRow)y!).Cells[column]);
        return descending ? -result : result;
    }

    public static int Text(string a, string b)
    {
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (char.IsAsciiDigit(a[i]) && char.IsAsciiDigit(b[j]))
            {
                var x = Digits(a, ref i).TrimStart('0');
                var y = Digits(b, ref j).TrimStart('0');
                var order = x.Length != y.Length ? x.Length - y.Length : string.CompareOrdinal(x, y);
                if (order != 0) return order;
            }
            else
            {
                var order = char.ToUpperInvariant(a[i++]) - char.ToUpperInvariant(b[j++]);
                if (order != 0) return order;
            }
        }
        return (a.Length - i) - (b.Length - j);

        static string Digits(string s, ref int at)
        {
            var run = new StringBuilder();
            while (at < s.Length && char.IsAsciiDigit(s[at])) run.Append(s[at++]);
            return run.ToString();
        }
    }
}
