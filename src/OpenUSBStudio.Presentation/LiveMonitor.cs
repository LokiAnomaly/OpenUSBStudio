// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows.Input;
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Export;
using OpenUSBStudio.Core.Models;
using OpenUSBStudio.Services;

namespace OpenUSBStudio.Presentation;

public sealed class LiveMonitorViewModel : TablePageViewModel
{
    private const int Shown = 2000;
    private readonly MonitorService _monitor;
    private readonly IEventRepository _events;
    private readonly ISettingsRepository _settings;
    private List<TableRow> _rows = [];
    private int _filter;
    private bool _startOnLaunch, _tray;

    public LiveMonitorViewModel(MonitorService monitor, IEventRepository events, ISettingsRepository settings,
        IUserInterface ui)
        : base(PageId.LiveMonitor, "Live monitor", "\uE7F4", ui, new TableViewModel(
            ("time", "Time", true), ("event", "Event", true), ("device", "Device", true),
            ("instanceId", "Instance ID", true)))
    {
        (_monitor, _events, _settings) = (monitor, events, settings);
        StartStopCommand = new Command(() =>
        {
            try
            {
                if (_monitor.IsRunning) _monitor.Stop();
                else _monitor.Start();
            }
            catch (Exception e) { Ui.Notify(Severity.Critical, Title, e.Message); }
            Raise(nameof(StartStopText));
            Raise(nameof(Status));
        });
        ClearCommand = Run(ClearAsync);
        monitor.Recorded += item => ui.Post(() =>
        {
            _rows.Insert(0, Row(item.Event));
            if (_rows.Count > Shown) _rows.RemoveAt(_rows.Count - 1);
            Table.SetRows(_rows.ToList(), r => r);
        });
        monitor.Failed += e => ui.Post(() => ui.Notify(Severity.Caution, Title, e.Message));
    }

    public ICommand StartStopCommand { get; }
    public ICommand ClearCommand { get; }
    public string StartStopText => _monitor.IsRunning ? "Stop monitoring" : "Start monitoring";
    public string Status => _monitor.IsRunning ? "Monitoring" : "Stopped. Changes are not being recorded.";
    public string LogPath => _monitor.LogPath;
    public IReadOnlyList<string> EventFilters { get; } = ["All events", "Arrivals", "Removals"];

    public int EventFilter
    {
        get => _filter;
        set
        {
            if (value < 0) return; // a list can clear its selection
            _filter = value;
            Raise();
            var wanted = value == 1 ? nameof(DeviceEventType.Arrived) : nameof(DeviceEventType.Removed);
            Table.Filter = row => value == 0 || row.Cells[1] == wanted;
        }
    }

    public bool LogToFile
    {
        get => _monitor.LogToFile;
        set { _monitor.LogToFile = value; Raise(); Save("monitor.logfile", value); }
    }

    public bool StartOnLaunch
    {
        get => _startOnLaunch;
        set { _startOnLaunch = value; Raise(); Save("monitor.autostart", value); }
    }

    public bool MinimizeToTray
    {
        get => _tray;
        set { _tray = value; Raise(); Save("monitor.tray", value); }
    }

    /// <summary>Applies the saved settings. Called once when the application starts.</summary>
    public async Task RestoreAsync()
    {
        async Task<bool> On(string key) => await _settings.GetAsync(key) == bool.TrueString;
        _monitor.LogToFile = await On("monitor.logfile");
        _startOnLaunch = await On("monitor.autostart");
        _tray = await On("monitor.tray");
        if (_startOnLaunch) StartStopCommand.Execute(null);
    }

    public override async Task LoadAsync()
    {
        _rows = (await _events.GetDeviceEventsAsync(Shown)).Select(Row).ToList();
        Table.SetRows(_rows.ToList());
    }

    private async Task ClearAsync()
    {
        if (!await Ui.ConfirmAsync("Clear live monitor data",
                "Deletes all recorded device events, including those listed on the Overview page. "
                + "Log files, settings and other history stay.", "Delete the recorded events", "Clear")) return;
        await _events.ClearDeviceEventsAsync();
        _rows.Clear();
        Table.SetRows([]);
        Ui.Notify(Severity.Success, "Live monitor data cleared", "New changes are recorded while monitoring runs.");
    }

    private static TableRow Row(DeviceEvent e) => new(
        [TimeText.Format(e.OccurredUtc), e.Type.ToString(), e.Detail ?? "", e.Identity.InstanceId], e);

    private async void Save(string key, bool value)
    {
        try { await _settings.SetAsync(key, value.ToString()); }
        catch (Exception e) { Ui.Notify(Severity.Caution, Title, "Setting not saved: " + e.Message); }
    }
}
