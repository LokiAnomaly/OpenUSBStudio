// SPDX-License-Identifier: GPL-3.0-or-later
using System.Collections;
using Avalonia;
using Avalonia.Controls;

namespace OpenUSBStudio.Desktop.Controls;

public partial class PropertyList : UserControl
{
    public static readonly StyledProperty<IEnumerable?> ItemsSourceProperty =
        AvaloniaProperty.Register<PropertyList, IEnumerable?>(nameof(ItemsSource));

    public PropertyList() => InitializeComponent();

    public IEnumerable? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ItemsSourceProperty) Items.ItemsSource = ItemsSource;
    }
}
