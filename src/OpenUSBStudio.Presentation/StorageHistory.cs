// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Windows.Input;
using OpenUSBStudio.Core.Export;
using OpenUSBStudio.Core.Models;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Core.Storage;
using OpenUSBStudio.Services;

namespace OpenUSBStudio.Presentation;

public sealed class StorageHistoryViewModel : TablePageViewModel
{
    private readonly StorageHistoryService _history;
    private readonly DeviceInventoryService _inventory;
    private readonly IStorageLogCleaner _logs;
    private bool _usbOnly = true;

    public StorageHistoryViewModel(StorageHistoryService history, DeviceInventoryService inventory,
        IStorageLogCleaner logs, IUserInterface ui)
        : base(PageId.StorageHistory, "Storage history", "\uE81C", ui, new TableViewModel(
            ("time", "Time", true), ("vendor", "Vendor", true), ("product", "Product", true),
            ("serial", "Serial number", true), ("capacity", "Capacity (bytes)", true), ("size", "Capacity", true),
            ("fileSystem", "File system", true), ("disk", "Disk number then", false), ("bus", "Bus type", false),
            ("revision", "Revision", false), ("parent", "Parent ID", false), ("device", "Matched device", true),
            ("basis", "Matched by", false), ("channel", "Channel", true), ("event", "Event ID", true),
            ("record", "Record ID", false), ("machine", "Source computer", false)))
    {
        (_history, _inventory, _logs) = (history, inventory, logs);
        OpenFileCommand = Run(async () =>
        {
            if (await Ui.PickOpenFileAsync("Event log files|*.evtx") is not { } path) return;
            Report([await _history.ReadFileAsync(path)]);
            await ShowStoredAsync();
        });
        ClearCommand = Run(ClearAsync);
        ClearLogsCommand = Run(ClearLogsAsync);
        CopyXmlCommand = new Command(() =>
        {
            if (Table.SelectedRow?.Tag is StorageEvent e) Ui.Copy(e.RawXml);
        });
        Table.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TableViewModel.SelectedRow)) Raise(nameof(SelectedXml));
        };
        Table.Filter = Visible;
    }

    public ICommand OpenFileCommand { get; }
    public ICommand CopyXmlCommand { get; }
    public ICommand ClearCommand { get; }
    public ICommand ClearLogsCommand { get; }
    public string SelectedXml => (Table.SelectedRow?.Tag as StorageEvent)?.RawXml ?? "";
    public string Status { get; private set; } = "";

    public bool UsbOnly
    {
        get => _usbOnly;
        set { _usbOnly = value; Raise(); Table.Filter = Visible; }
    }

    private bool Visible(TableRow row) => !_usbOnly || StorageEventParser.IsUsb((StorageEvent)row.Tag!);

    public override async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            if (_inventory.Current.Count == 0) await _inventory.RefreshAsync();
            Report(await _history.ReadLocalAsync());
            await ShowStoredAsync();
        }
        finally { IsBusy = false; }
    }

    private async Task ClearAsync()
    {
        if (!await Ui.ConfirmAsync("Clear storage history",
                "Deletes the storage records this application collected. Windows keeps its own event logs; "
                + "their older records will not be imported again. Use \"Clear Windows logs\" to delete those too.",
                "Delete the storage history", "Clear")) return;
        await _history.ClearAsync();
        await ShowClearedAsync("Storage history cleared.");
    }

    private async Task ClearLogsAsync()
    {
        if (!await Ui.ConfirmAsync("Clear Windows storage logs",
                "Permanently empties these Windows event logs, for all users and all disks, then clears the "
                + $"history here:\n\n{string.Join("\n", StorageChannels.All.Select(c => c.Channel))}\n\n"
                + "Windows will ask for administrator rights and records that a log was cleared. Other traces of "
                + "USB devices, such as registry entries, remain.",
                "I understand this cannot be undone", "Clear logs")) return;
        var result = await _logs.ClearAsync();
        if (!result.Success)
        {
            Ui.Notify(Severity.Caution, "Windows logs not cleared", result.Message);
            return;
        }
        await _history.ClearAsync();
        await ShowClearedAsync("Windows storage logs and storage history cleared.");
    }

    private async Task ShowClearedAsync(string message)
    {
        await ShowStoredAsync();
        Status = message;
        Raise(nameof(Status));
        Ui.Notify(Severity.Success, "Cleared", message);
    }

    private void Report(IReadOnlyList<ReadReport> reports)
    {
        Status = string.Join(Environment.NewLine, reports.Select(Describe));
        Raise(nameof(Status));
    }

    public static string Describe(ReadReport r)
    {
        var state = r.State switch
        {
            ChannelState.Available => $"{r.Read} records read, {r.Added} new",
            ChannelState.Disabled => $"logging is disabled; {r.Read} old records read, {r.Added} new",
            ChannelState.NotFound => "unavailable: the channel does not exist",
            ChannelState.AccessDenied => "unavailable: access denied. Run as administrator to read it",
            _ => $"unavailable: {r.Message}",
        };
        var bad = r.Unreadable > 0 ? $", {r.Unreadable} not understood" : "";
        if (r.Skipped > 0) bad += $", {r.Skipped} from before the last clear skipped";
        var empty = r.Read == 0 ? ". This does not show that no device was ever connected." : "";
        return $"{r.Source}: {state}{bad}{empty}";
    }

    private async Task ShowStoredAsync()
    {
        var devices = _inventory.Current.Select(r => r.Device).ToList();
        var names = _inventory.Current.ToDictionary(r => r.Device.Identity, r => r.Name);
        var rows = (await _history.StoredAsync()).Select(e =>
        {
            var match = StorageCorrelator.Match(e, devices);
            static string N<T>(T? value) where T : struct, IFormattable =>
                value?.ToString(null, CultureInfo.InvariantCulture) ?? "";
            return new TableRow(
            [
                TimeText.Format(e.EventUtc), e.Vendor ?? "", e.Product ?? "", e.SerialNumber ?? "",
                N(e.CapacityBytes), Size(e.CapacityBytes), e.FileSystem ?? "", N(e.DiskNumber), N(e.BusType),
                e.Revision ?? "", e.ParentId ?? "", match is { } m ? names.GetValueOrDefault(m.Device) ?? "" : "",
                match?.Basis ?? "Not matched", e.Channel, N<int>(e.EventId), N<long>(e.RecordId), e.MachineId,
            ], e);
        }).ToList();
        Table.SetRows(rows, r => r.Tag);
    }

    private static string Size(long? bytes) =>
        bytes is { } b and > 0 ? (b / 1e9).ToString("0.##", CultureInfo.InvariantCulture) + " GB" : "";
}
