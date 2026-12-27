// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop.Controls;

/// <summary>Search, column choice and sorting for a <see cref="TableViewModel"/>.</summary>
public partial class TableView : UserControl
{
    private TableViewModel? _table;
    private int? _sortColumn;
    private bool _descending;

    public TableView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Attach();
        Loaded += (_, _) => Attach();
        // Views are recreated on navigation; view models are not. Let go of them.
        Unloaded += (_, _) => Detach();
        Grid.Sorting += OnSorting;
    }

    private void Attach()
    {
        if (ReferenceEquals(_table, DataContext)) return;
        Detach();
        _table = DataContext as TableViewModel;
        if (_table is null) return;

        foreach (var column in _table.Columns)
        {
            Grid.Columns.Add(new DataGridTextColumn
            {
                Header = column.Header,
                Binding = new Binding($"Cells[{column.Index}]") { Mode = BindingMode.OneWay },
                SortMemberPath = $"Cells[{column.Index}]",
                MaxWidth = 420,
                Visibility = column.IsVisible ? Visibility.Visible : Visibility.Collapsed,
            });
            column.PropertyChanged += OnColumnChanged;
        }
        _table.PropertyChanged += OnTableChanged;
        ShowRows();
    }

    private void Detach()
    {
        if (_table is null) return;
        _table.PropertyChanged -= OnTableChanged;
        foreach (var column in _table.Columns) column.PropertyChanged -= OnColumnChanged;
        Grid.ItemsSource = null;
        Grid.Columns.Clear();
        _table = null;
    }

    private void OnColumnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is ColumnViewModel column)
            Grid.Columns[column.Index].Visibility = column.IsVisible ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnTableChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TableViewModel.Rows)) ShowRows();
    }

    private void ShowRows()
    {
        if (_table is null) return;
        var selected = _table.SelectedRow;
        var view = new ListCollectionView(_table.Rows.ToList());
        if (_sortColumn is { } column)
        {
            view.CustomSort = new NaturalComparer(column, _descending);
            Grid.Columns[column].SortDirection = _descending ? ListSortDirection.Descending : ListSortDirection.Ascending;
        }
        Grid.ItemsSource = view;
        Grid.SelectedItem = selected;
    }

    private void OnSorting(object sender, DataGridSortingEventArgs e)
    {
        e.Handled = true;
        var column = Grid.Columns.IndexOf(e.Column);
        _descending = _sortColumn == column && !_descending;
        _sortColumn = column;
        foreach (var other in Grid.Columns) other.SortDirection = null;
        ShowRows();
    }
}
