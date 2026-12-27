// SPDX-License-Identifier: GPL-3.0-or-later
namespace OpenUSBStudio.Presentation;

public enum PageId
{
    Overview, Topology, Inventory, Inspector, StorageHistory, LiveMonitor, Diagnostics, SpeedTest, About,
}

public abstract class PageViewModel(PageId id, string title, string glyph) : ViewModelBase
{
    public PageId Id { get; } = id;
    public string Title { get; } = title;

    /// <summary>Character in the Segoe Fluent Icons font.</summary>
    public string Glyph { get; } = glyph;

    private bool _busy;
    public bool IsBusy { get => _busy; protected set { _busy = value; Raise(); } }

    /// <summary>Called when the page is shown. Failures are thrown to the caller.</summary>
    public virtual Task LoadAsync() => Task.CompletedTask;
}

/// <summary>A module that does not work yet. It says so and shows no data.</summary>
public sealed class PlannedPageViewModel(PageId id, string title, string glyph, int phase, string purpose)
    : PageViewModel(id, title, glyph)
{
    public int Phase { get; } = phase;
    public string Purpose { get; } = purpose;
    public string Status => $"Not implemented yet. Planned for phase {Phase}.";
}

public sealed class AboutPageViewModel(string version) : PageViewModel(PageId.About, "About", "\uE946")
{
    public string Version { get; } = version;
}

public static class ModuleCatalog
{
    /// <summary>Every page in navigation order. A module without an implementation gets a placeholder.</summary>
    public static IReadOnlyList<PageViewModel> Create(string version, params PageViewModel[] implemented)
    {
        PageViewModel Page(PageId id, string title, string glyph, int phase, string purpose) =>
            implemented.FirstOrDefault(p => p.Id == id) ?? new PlannedPageViewModel(id, title, glyph, phase, purpose);

        return
        [
            Page(PageId.Overview, "Overview", "\uE80F", 7, "Counts of controllers, hubs and devices, and recent events."),
            Page(PageId.Topology, "USB topology", "\uE968", 4, "Host controllers, hubs, ports and connected devices."),
            Page(PageId.Inventory, "Devices", "\uE8FD", 3, "Connected and previously seen USB devices."),
            Page(PageId.Inspector, "Inspector", "\uE721", 4, "Properties and evidence for one device."),
            Page(PageId.StorageHistory, "Storage history", "\uE81C", 6, "USB storage activity from the Event Log."),
            Page(PageId.LiveMonitor, "Live monitor", "\uE7F4", 5, "Device arrival and removal as it happens."),
            Page(PageId.Diagnostics, "Diagnostics", "\uE9D9", 7, "Warnings backed by recorded observations."),
            Page(PageId.SpeedTest, "Speed test", "\uEC4A", 8, "Local read and write throughput."),
            implemented.FirstOrDefault(p => p.Id == PageId.About) ?? new AboutPageViewModel(version),
        ];
    }
}
