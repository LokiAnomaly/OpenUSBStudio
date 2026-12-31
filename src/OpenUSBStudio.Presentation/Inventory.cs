// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Windows.Input;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Export;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Services;

namespace OpenUSBStudio.Presentation;

public sealed record PropertyRow(string Name, string Value, string Source, string Quality);

/// <summary>The device chosen on one page and shown on another.</summary>
public sealed class DeviceSelection
{
    public DeviceIdentity? Selected { get; set; }
}

public static class DeviceText
{
    public static string Connection(DeviceRecord record) => record.Device.IsConnected switch
    {
        true => "Connected",
        false => "Not connected",
        null => "Unknown",
    };

    public static string Hex(ushort? value) => value?.ToString("X4", CultureInfo.InvariantCulture) ?? "";

    public static string Time(string? roundTrip) =>
        DateTimeOffset.TryParse(roundTrip, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t)
            ? TimeText.Format(t) : "";

    public static string Class(byte? code) => code is { } c ? $"{c:X2}h {ClassCodes.Name(c)}" : "";

    public static IReadOnlyList<PropertyRow> Properties(DeviceRecord record)
    {
        var rows = new List<PropertyRow> { new("Instance ID", record.Device.Identity.InstanceId, "Windows PnP", "Direct") };
        rows.AddRange(record.Projection.Provenance.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p =>
        {
            var e = p.Value.Evidence;
            var quality = $"{e.Origin}, {e.Confidence} confidence, read {TimeText.Format(p.Value.Observation.CollectedUtc)}";
            return new PropertyRow(p.Key, e.Value ?? "", e.Source, quality);
        }));
        // Failed reads are listed, so that a gap is not mistaken for "none".
        rows.AddRange(record.Latest.Properties.Where(e => e.Status is ReadStatus.Failed or ReadStatus.AccessDenied)
            .Select(e => new PropertyRow(e.Name, "", e.Source, $"{e.Status}, code {e.ErrorCode}")));
        // An empty serial needs its reason, so that it is not read as a failure.
        if (InstanceId.TryParse(record.Device.Identity.InstanceId)?.IsSuffixGenerated == true)
            rows.Add(new("SerialNumber", "", "Instance ID", "None: Windows generated the ID suffix"));
        return rows;
    }
}

public sealed class InventoryViewModel : TablePageViewModel
{
    private readonly DeviceInventoryService _inventory;
    private readonly DeviceSelection _selection;
    private readonly DeviceManagementService _management;
    private readonly DeviceCleanupService _cleanup;
    private int _connectionFilter;

    public InventoryViewModel(DeviceInventoryService inventory, DeviceSelection selection, INavigator navigator,
        DeviceManagementService management, DeviceCleanupService cleanup, IUserInterface ui)
        : base(PageId.Inventory, "Devices", "\uE8FD", ui, CreateTable())
    {
        _inventory = inventory;
        _selection = selection;
        _management = management;
        _cleanup = cleanup;
        RemoveDisconnectedCommand = Run(RemoveDisconnectedAsync);
        ActionCommand = new Command(parameter =>
        {
            if (Enum.TryParse<DeviceAction>(parameter as string, out var action)) _ = ActAsync(action);
        });
        InspectCommand = new Command(() =>
        {
            if (Selected is not { } record) return;
            selection.Selected = record.Device.Identity;
            navigator.NavigateTo(PageId.Inspector);
        });
        CopyInstanceIdCommand = new Command(() =>
        {
            if (Selected is { } record) Ui.Copy(record.Device.Identity.InstanceId);
        });
        Table.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(TableViewModel.SelectedRow)) return;
            if (Selected is { } record) _selection.Selected = record.Device.Identity;
            Raise(nameof(Selected));
            Raise(nameof(SelectedProperties));
        };
    }

    public ICommand InspectCommand { get; }
    public ICommand RemoveDisconnectedCommand { get; }
    public ICommand ActionCommand { get; }
    public ICommand CopyInstanceIdCommand { get; }
    public IReadOnlyList<string> ConnectionFilters { get; } = ["All devices", "Connected", "Not connected or unknown"];

    public int ConnectionFilter
    {
        get => _connectionFilter;
        set
        {
            if (value < 0) return; // a list can clear its selection
            _connectionFilter = value;
            Raise();
            Table.Filter = row => value == 0
                || (((DeviceRecord)row.Tag!).Device.IsConnected == true) == (value == 1);
        }
    }

    public DeviceRecord? Selected => Table.SelectedRow?.Tag as DeviceRecord;
    public IReadOnlyList<PropertyRow> SelectedProperties => Selected is { } r ? DeviceText.Properties(r) : [];

    public async Task ActAsync(DeviceAction action)
    {
        if (Selected is not { } record) return;
        try
        {
            if (DeviceManagementService.Refusal(action, record.Device) is { } reason)
            {
                Ui.Notify(Severity.Caution, "Not available", reason);
                return;
            }
            var prompt = DeviceManagementService.Prompt(action, record.Name, record.Device);
            if (!await Ui.ConfirmAsync(prompt.Title, prompt.Message, prompt.Acknowledgement, prompt.Button)) return;
            var result = await _management.RunAsync(action, record.Device.Identity);
            await LoadAsync();
            Ui.Notify(result.Success ? Severity.Success : Severity.Critical, prompt.Title, result.Message);
        }
        catch (Exception e) { Ui.Notify(Severity.Critical, Title, e.Message); }
    }

    private async Task RemoveDisconnectedAsync()
    {
        await LoadAsync();
        var candidates = DeviceCleanupService.Candidates(_inventory.Current);
        if (candidates.Count == 0)
        {
            Ui.Notify(Severity.Success, "Nothing to remove", "Every listed device is connected.");
            return;
        }
        if (!await Ui.ConfirmAsync("Remove disconnected devices",
                $"Removes {candidates.Count} devices that are not connected or unknown, from Windows and from this "
                + "application's history. Windows asks for administrator rights. A device is installed again when "
                + "you next plug it in, but its settings, such as its COM port number, can be lost. That includes "
                + "keyboards, drives and phones you use only sometimes. Event logs and some registry entries remain.",
                "I understand and want to remove them", "Remove")) return;
        var result = await _cleanup.RunAsync(candidates);
        if (result.Cancelled)
        {
            Ui.Notify(Severity.Caution, "Nothing removed", "Administrator rights were not granted.");
            return;
        }
        await LoadAsync();
        var message = $"{result.Removed} removed"
            + (result.Failed > 0 ? $", {result.Failed} could not be removed" : "") + "."
            + (result.NeedsRestart ? " Restart the computer to finish." : "")
            + (result.Message is { } m ? " " + m : "");
        Ui.Notify(result.Failed > 0 ? Severity.Caution : Severity.Success, "Disconnected devices", message);
    }

    public override async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            var records = await _inventory.RefreshAsync();
            Table.SetRows(records.Select(Row).ToList(), r => ((DeviceRecord)r.Tag!).Device.Identity);
        }
        finally { IsBusy = false; }
    }

    private static TableViewModel CreateTable() => new(
        ("name", "Device", true), ("status", "Status", true), ("vendor", "Vendor", true), ("product", "Product", false),
        ("vid", "VID", true), ("pid", "PID", true), ("revision", "Revision", false), ("serial", "Serial number", true),
        ("instanceId", "Instance ID", false), ("class", "USB class", true), ("lastArrival", "Last arrival", true),
        ("lastRemoval", "Last removal", false), ("firstInstall", "First installed", false),
        ("firstObserved", "First observed here", false), ("lastObserved", "Last observed here", false),
        ("service", "Driver service", true), ("inf", "INF file", false), ("container", "Container ID", false),
        ("parent", "Parent", false));

    private static TableRow Row(DeviceRecord r)
    {
        var d = r.Device;
        return new TableRow(
        [
            r.Name, DeviceText.Connection(r), d.VendorName ?? "", d.ProductName ?? "",
            DeviceText.Hex(d.Vid), DeviceText.Hex(d.Pid), d.Revision ?? "", d.SerialNumber ?? "",
            d.Identity.InstanceId, DeviceText.Class(d.Class),
            DeviceText.Time(r.Value(PropertyNames.LastArrivalDate)),
            DeviceText.Time(r.Value(PropertyNames.LastRemovalDate)),
            DeviceText.Time(r.Value(PropertyNames.FirstInstallDate)),
            TimeText.Format(r.FirstObservedUtc), TimeText.Format(r.LastObservedUtc),
            r.Value(PropertyNames.Service) ?? "", d.InfPath ?? "", d.ContainerId?.ToString("B") ?? "",
            r.Value(PropertyNames.Parent) ?? "",
        ], r);
    }
}
