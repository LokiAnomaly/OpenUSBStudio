// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Export;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Usb;
using OpenUSBStudio.Services;

namespace OpenUSBStudio.Presentation;

public sealed class DiagnosticsViewModel : TablePageViewModel
{
    private readonly DiagnosticsService _diagnostics;

    public DiagnosticsViewModel(DiagnosticsService diagnostics, IUserInterface ui)
        : base(PageId.Diagnostics, "Diagnostics", "\uE9D9", ui, new TableViewModel(
            ("code", "Finding", true), ("observed", "Observed", true), ("device", "Device", true),
            ("source", "Source", true), ("time", "Time", true), ("confidence", "Evidence", true),
            ("does", "Establishes", true), ("doesNot", "Does not establish", true)))
    {
        _diagnostics = diagnostics;
    }

    public string Status { get; private set; } = "";

    public override async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            var found = await _diagnostics.RunAsync();
            Table.SetRows(found.Select(f => new TableRow(
            [
                f.Code, f.Observed, f.Device?.InstanceId ?? "", f.Source, TimeText.Format(f.ObservedUtc),
                f.Confidence.ToString(), f.Establishes, f.DoesNotEstablish,
            ], f)).ToList());
            Status = found.Count == 0
                ? "No rule matched. That does not mean every device works."
                : $"{found.Count} findings from the checks that ran.";
            Raise(nameof(Status));
        }
        finally { IsBusy = false; }
    }
}

public sealed class OverviewViewModel : TablePageViewModel
{
    private readonly DeviceInventoryService _inventory;
    private readonly TopologyService _topology;
    private readonly IEventRepository _events;
    private readonly IFindingRepository _findings;
    private readonly MonitorService _monitor;
    private readonly DeviceSelection _selection;
    private readonly INavigator _navigator;

    public OverviewViewModel(DeviceInventoryService inventory, TopologyService topology, IEventRepository events,
        IFindingRepository findings, MonitorService monitor, DeviceSelection selection, INavigator navigator,
        IUserInterface ui)
        : base(PageId.Overview, "Overview", "\uE80F", ui, new TableViewModel(
            ("time", "Time", true), ("event", "Event", true), ("device", "Device", true)))
    {
        (_inventory, _topology, _events, _findings, _monitor) = (inventory, topology, events, findings, monitor);
        (_selection, _navigator) = (selection, navigator);
    }

    /// <summary>Device counts, shown as large numbers.</summary>
    public IReadOnlyList<PropertyRow> Counts { get; private set; } = [];
    public IReadOnlyList<PropertyRow> States { get; private set; } = [];
    public bool HasNoEvents { get; private set; }

    /// <summary>Opens the device of the selected event in the Inspector.</summary>
    public void InspectSelected()
    {
        if (Table.SelectedRow?.Tag is not DeviceIdentity identity) return;
        _selection.Selected = identity;
        _navigator.NavigateTo(PageId.Inspector);
    }

    public override async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            var records = await _inventory.RefreshAsync();
            var nodes = (await _topology.RefreshAsync()).SelectMany(TopologyBuilder.Flatten).ToList();
            var connected = records.Where(r => r.Device.IsConnected == true).ToList();
            var hubs = nodes.Where(n => n.Kind == NodeKind.Hub).ToList();
            var root = hubs.Count(h => h.InstanceId?.Contains("ROOT_HUB", StringComparison.OrdinalIgnoreCase) == true);
            var speeds = nodes.Where(n => n.Port?.Speed != null).GroupBy(n => n.Port!.Speed!.Value).OrderBy(g => g.Key)
                .Select(g => $"{g.Count()} × {Descriptors.SpeedName(g.Key)}");
            var findings = await _findings.GetAllAsync();

            static PropertyRow Fact(string name, object value, string source) => new(name, $"{value}", source, "");
            Counts =
            [
                Fact("Connected USB devices", connected.Count(r => IsUsb(r)), "SetupAPI (USB device nodes)"),
                Fact("Storage devices", connected.Count(r => r.Device.Identity.InstanceId
                    .StartsWith("USBSTOR\\", StringComparison.OrdinalIgnoreCase)), "SetupAPI (USBSTOR), connected"),
                Fact("Host controllers", nodes.Count(n => n.Kind == NodeKind.Controller), "Device interfaces"),
                Fact("Root hubs", root, "Hub interfaces"),
                Fact("External hubs", hubs.Count - root, "Hub interfaces"),
                Fact("Not connected or unknown", records.Count - connected.Count, "SetupAPI and application history"),
            ];
            States =
            [
                Fact("Negotiated speeds", string.Join(", ", speeds) is { Length: > 0 } s ? s : "Unknown", "Hub queries"),
                Fact("Live monitor", _monitor.IsRunning ? "Running" : "Stopped", "This application"),
                Fact("Stored diagnostic findings", findings.Count, "Past runs of Diagnostics"),
            ];
            Raise(nameof(Counts));
            Raise(nameof(States));

            var names = records.ToDictionary(r => r.Device.Identity, r => r.Name);
            var recent = await _events.GetDeviceEventsAsync(20);
            HasNoEvents = recent.Count == 0;
            Raise(nameof(HasNoEvents));
            Table.SetRows(recent.Select(e => new TableRow(
            [
                TimeText.Format(e.OccurredUtc), e.Type.ToString(),
                names.GetValueOrDefault(e.Identity) ?? e.Detail ?? e.Identity.InstanceId,
            ], e.Identity)).ToList());
        }
        finally { IsBusy = false; }

        static bool IsUsb(DeviceRecord r) =>
            InstanceId.TryParse(r.Device.Identity.InstanceId)?.Enumerator.Equals("USB", StringComparison.OrdinalIgnoreCase) == true;
    }
}
