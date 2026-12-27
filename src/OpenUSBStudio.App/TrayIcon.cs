// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows;
using Forms = System.Windows.Forms;

namespace OpenUSBStudio.Desktop;

/// <summary>Hides the window in the notification area when minimized, if wanted.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;

    public TrayIcon(Window window, Func<bool> enabled)
    {
        _icon = new Forms.NotifyIcon { Icon = System.Drawing.SystemIcons.Application, Text = "OpenUSB Studio" };
        void Restore()
        {
            _icon.Visible = false;
            window.Show();
            window.WindowState = WindowState.Normal;
            window.Activate();
        }
        _icon.DoubleClick += (_, _) => Restore();
        _icon.ContextMenuStrip = new Forms.ContextMenuStrip();
        _icon.ContextMenuStrip.Items.Add("Open", null, (_, _) => Restore());
        _icon.ContextMenuStrip.Items.Add("Exit", null, (_, _) => window.Close());
        window.StateChanged += (_, _) =>
        {
            if (window.WindowState != WindowState.Minimized || !enabled()) return;
            _icon.Visible = true;
            window.Hide();
        };
    }

    public void Dispose() => _icon.Dispose();
}
