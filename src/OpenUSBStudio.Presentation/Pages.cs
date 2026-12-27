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
    public static IReadOnlyList<PageViewModel> Create(string version) =>
    [
        new PlannedPageViewModel(PageId.Overview, "Overview", "\uE80F", 3,
            "Counts of controllers, hubs and devices, and recent events."),
        new PlannedPageViewModel(PageId.Topology, "USB topology", "\uE968", 4,
            "Host controllers, hubs, ports and connected devices."),
        new PlannedPageViewModel(PageId.Inventory, "Devices", "\uE8FD", 3,
            "Connected and previously seen USB devices, with export. Device management follows in phase 7."),
        new PlannedPageViewModel(PageId.Inspector, "Inspector", "\uE721", 4,
            "Properties, descriptors, driver and evidence for one device."),
        new PlannedPageViewModel(PageId.StorageHistory, "Storage history", "\uE81C", 6,
            "USB storage activity recorded in the Windows Event Log."),
        new PlannedPageViewModel(PageId.LiveMonitor, "Live monitor", "\uE7F4", 5,
            "Device arrival and removal as it happens."),
        new PlannedPageViewModel(PageId.Diagnostics, "Diagnostics", "\uE9D9", 7,
            "Warnings backed by recorded observations."),
        new PlannedPageViewModel(PageId.SpeedTest, "Speed test", "\uEC4A", 8,
            "Local read and write throughput of a storage device."),
        new AboutPageViewModel(version),
    ];
}
