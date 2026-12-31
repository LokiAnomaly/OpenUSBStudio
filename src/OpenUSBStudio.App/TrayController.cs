// SPDX-License-Identifier: GPL-3.0-or-later
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;

namespace OpenUSBStudio.Desktop;

/// <summary>Hides the window in the notification area when minimized, if wanted.</summary>
public sealed class TrayController : IDisposable
{
    private readonly TrayIcon _icon;

    public TrayController(Application app, Window window, Func<bool> enabled, Action exit)
    {
        using var image = AssetLoader.Open(new Uri("avares://OpenUSBStudio/app.ico"));
        _icon = new TrayIcon { Icon = new WindowIcon(image), ToolTipText = "OpenUSB Studio", IsVisible = false };

        void Restore()
        {
            _icon.IsVisible = false;
            window.Show();
            window.WindowState = WindowState.Normal;
            window.Activate();
        }
        NativeMenuItem Item(string header, Action run)
        {
            var item = new NativeMenuItem(header);
            item.Click += (_, _) => run();
            return item;
        }
        _icon.Menu = new NativeMenu { Items = { Item("Open", Restore), Item("Exit", exit) } };
        _icon.Clicked += (_, _) => Restore();
        // A tray icon is only shown once it is registered with the application.
        TrayIcon.SetIcons(app, [_icon]);

        window.PropertyChanged += (_, e) =>
        {
            if (e.Property != Window.WindowStateProperty || window.WindowState != WindowState.Minimized || !enabled())
                return;
            _icon.IsVisible = true;
            window.Hide();
        };
    }

    public void Dispose() => _icon.Dispose();
}
