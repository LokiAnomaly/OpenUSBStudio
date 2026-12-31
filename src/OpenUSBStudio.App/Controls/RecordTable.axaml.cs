// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop.Controls;

/// <summary>Search, column choice and sorting for a <see cref="TableViewModel"/>.</summary>
public partial class RecordTable : UserControl
{
    private TableViewModel? _table;
    private int? _sortColumn;
    private bool _descending;
    private bool _syncing;

    public RecordTable()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Attach();
        Rows.SelectionChanged += (_, _) =>
        {
            if (!_syncing && _table != null) _table.SelectedRow = Rows.SelectedItem as TableRow;
        };
        Rows.AddHandler(TappedEvent, OnTapped);
        Rows.DoubleTapped += OnDoubleTapped;
        // The row handles some keys itself, so ask for handled events too.
        Rows.AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>A row was double-clicked, or Enter was pressed on it.</summary>
    public event Action? RowActivated;

    /// <summary>Shown on right-click over the rows.</summary>
    public ContextMenu? RowMenu { set => Rows.ContextMenu = value; }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Attach();
    }

    // Views are recreated on navigation; view models are not. Let go of them.
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Detach();
        base.OnDetachedFromVisualTree(e);
    }

    private void Attach()
    {
        if (ReferenceEquals(_table, DataContext)) return;
        Detach();
        _table = DataContext as TableViewModel;
        if (_table is null) return;

        foreach (var column in _table.Columns)
        {
            Rows.Columns.Add(new TableViewColumn
            {
                Header = column.Header,
                Binding = new Binding($"Cells[{column.Index}]"),
                Width = new GridLength(ColumnWidth(column.Key)),
                MinWidth = 60,
                IsVisible = column.IsVisible,
            });
            column.PropertyChanged += OnColumnChanged;
        }
        _table.PropertyChanged += OnTableChanged;
        ShowRows();
    }

    private static double ColumnWidth(string key) => key switch
    {
        "instanceId" or "parent" or "does" or "doesNot" or "observed" => 320,
        "name" or "device" => 260,
        "time" or "lastArrival" or "lastRemoval" or "firstInstall" or "firstObserved" or "lastObserved" => 180,
        "vid" or "pid" or "event" or "disk" or "bus" => 90,
        _ => 150,
    };

    private void Detach()
    {
        if (_table is null) return;
        _table.PropertyChanged -= OnTableChanged;
        foreach (var column in _table.Columns) column.PropertyChanged -= OnColumnChanged;
        _table = null; // first, so that clearing the list does not clear the saved selection
        Rows.ItemsSource = null;
        Rows.Columns.Clear();
    }

    private void OnColumnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is ColumnViewModel column) Rows.Columns[column.Index].IsVisible = column.IsVisible;
    }

    private void OnTableChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TableViewModel.Rows)) ShowRows();
        else if (e.PropertyName == nameof(TableViewModel.SelectedRow)) Select();
    }

    private void ShowRows()
    {
        if (_table is null) return;
        IEnumerable<TableRow> rows = _table.Rows;
        if (_sortColumn is { } column)
        {
            var natural = Comparer<string>.Create(NaturalComparer.Text);
            rows = _descending
                ? rows.OrderByDescending(r => r.Cells[column], natural)
                : rows.OrderBy(r => r.Cells[column], natural);
        }
        _syncing = true;
        Rows.ItemsSource = rows.ToList();
        _syncing = false;
        Select();
    }

    private void Select()
    {
        if (_table is null) return;
        _syncing = true;
        Rows.SelectedItem = _table.SelectedRow;
        _syncing = false;
    }

    /// <summary>A click on a header sorts by it; a second click reverses the order.</summary>
    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if (_table is null || e.Source is not Visual source) return;
        if (source.FindAncestorOfType<Thumb>(true) != null) return; // the resize handle
        if (source.FindAncestorOfType<TableViewColumnHeader>(true)?.Column is not { } tapped) return;

        var column = Rows.Columns.IndexOf(tapped);
        _descending = _sortColumn == column && !_descending;
        _sortColumn = column;
        foreach (var other in _table.Columns)
            Rows.Columns[other.Index].Header = other.Index != column ? other.Header
                : other.Header + (_descending ? " ▼" : " ▲");
        ShowRows();
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        // Only rows: a double-click on a header or a scroll bar does nothing.
        if (_table is null || (e.Source as Visual)?.FindAncestorOfType<TableViewRow>(true) is not { } row) return;
        _table.SelectedRow = row.DataContext as TableRow;
        RowActivated?.Invoke();
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _table?.SelectedRow is null) return;
        e.Handled = true;
        RowActivated?.Invoke();
    }
}
