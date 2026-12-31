// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Windows.Input;
using OpenUSBStudio.Core.Export;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Services;

namespace OpenUSBStudio.Presentation;

public sealed record VolumeChoice(VolumeInfo Volume)
{
    public string Label => string.Create(CultureInfo.InvariantCulture,
        $"{Volume.Root} {Volume.Label} ({Volume.FileSystem}, {Volume.FreeBytes / 1e9:0.#} GB free)");
}

public sealed class SpeedTestViewModel : TablePageViewModel
{
    private readonly IVolumeSource _volumes;
    private readonly SpeedTestService _test;
    private readonly List<TableRow> _rows = [];
    private CancellationTokenSource? _running;

    public SpeedTestViewModel(IVolumeSource volumes, SpeedTestService test, IUserInterface ui)
        : base(PageId.SpeedTest, "Speed test", "\uEC4A", ui, new TableViewModel(
            ("time", "Time", true), ("volume", "Volume", true), ("size", "Test size (MiB)", true),
            ("write", "Write (MB/s)", true), ("read", "Read (MB/s)", true)))
    {
        (_volumes, _test) = (volumes, test);
        StartCommand = Run(StartAsync);
        CancelCommand = new Command(() => _running?.Cancel());
    }

    public ICommand StartCommand { get; }
    public ICommand CancelCommand { get; }
    public IReadOnlyList<VolumeChoice> Volumes { get; private set; } = [];
    public VolumeChoice? SelectedVolume { get; set; }
    public IReadOnlyList<int> Sizes { get; } = [64, 256, 1024];
    public int SizeMegabytes { get; set; } = 256;
    public double Progress { get; private set; }
    public string Status { get; private set; } = "";

    public override async Task LoadAsync()
    {
        var found = await Task.Run(_volumes.Volumes);
        var previous = SelectedVolume?.Volume.VolumeId;
        Volumes = found.Where(v => v.IsUsb).Select(v => new VolumeChoice(v)).ToList();
        Status = Volumes.Count == 0 ? "No mounted USB volume was found." : "";
        Raise(nameof(Volumes));
        SelectedVolume = Volumes.FirstOrDefault(v => v.Volume.VolumeId == previous) ?? Volumes.FirstOrDefault();
        Raise(nameof(SelectedVolume));
        Raise(nameof(Status));
    }

    private async Task StartAsync()
    {
        if (SelectedVolume is not { } choice) return;
        var size = SizeMegabytes;
        if (!await Ui.ConfirmAsync("Speed test",
                $"The test writes a temporary file of {size} MiB to {choice.Volume.Root}, reads it back and deletes it.",
                "Write to this drive", "Start")) return;
        using var cancel = _running = new CancellationTokenSource();
        try
        {
            Set("Testing…", 0);
            var progress = new Progress<double>(p => { if (_running == cancel) Set("Testing…", p); });
            var result = await _test.RunAsync(choice.Volume.Root, (long)size << 20, progress, cancel.Token);
            static string N(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);
            _rows.Insert(0, new TableRow(
            [
                TimeText.Format(result.FinishedUtc), choice.Label, size.ToString(CultureInfo.InvariantCulture),
                N(result.WriteMegabytesPerSecond), N(result.ReadMegabytesPerSecond),
            ]));
            Table.SetRows(_rows.ToList());
            _running = null;
            Set("Finished. The temporary file was removed.", 1);
        }
        catch (OperationCanceledException)
        {
            _running = null;
            Set("Cancelled. The temporary file was removed.", 0);
        }
        finally { _running = null; }
    }

    private void Set(string status, double progress)
    {
        (Status, Progress) = (status, progress);
        Raise(nameof(Status));
        Raise(nameof(Progress));
    }
}

public sealed class AboutViewModel : PageViewModel
{
    public AboutViewModel(string version, string dataFolder, Core.Abstractions.IHistoryMaintenance history,
        DeviceInventoryService inventory, UpdateViewModel updates, IUserInterface ui)
        : base(PageId.About, "About", "\uE946")
    {
        Version = version;
        DataFolder = dataFolder;
        Updates = updates;
        ClearHistoryCommand = new AsyncCommand(async () =>
        {
            if (!await ui.ConfirmAsync("Clear history",
                    "Deletes what this application collected: devices, events, storage records and findings. "
                    + "Windows records, settings and log files stay.", "Delete the collected history", "Clear")) return;
            await history.ClearHistoryAsync();
            inventory.ForgetStored();
            ui.Notify(Severity.Success, "History cleared", "The application's database is empty.");
        }, e => ui.Notify(Severity.Critical, "History", e.Message));
        ImportUsbIdsCommand = new AsyncCommand(async () =>
        {
            if (await ui.PickOpenFileAsync("usb.ids|*.ids;*.txt|All files|*.*") is not { } path) return;
            var database = await Task.Run(() =>
            {
                using var reader = new StreamReader(path);
                return UsbIds.UsbIdDatabase.Parse(reader);
            });
            if (database.VendorCount == 0) throw new InvalidDataException("No vendors found; this is not a usb.ids file.");
            File.Copy(path, Path.Combine(dataFolder, "usb.ids"), overwrite: true);
            inventory.UsbIds = database;
            Raise(nameof(UsbIdsVersion));
            ui.Notify(Severity.Success, "usb.ids updated", $"{database.VendorCount} vendors.");
        }, e => ui.Notify(Severity.Critical, "usb.ids", e.Message));
        _inventory = inventory;
    }

    private readonly DeviceInventoryService _inventory;
    public const string ProjectUrl = "https://github.com/LokiAnomaly/OpenUSBStudio";
    public string Version { get; }
    public string DataFolder { get; }
    public UpdateViewModel Updates { get; }
    public string UsbIdsVersion => $"usb.ids {_inventory.UsbIds.Version}";
    public ICommand ClearHistoryCommand { get; }
    public ICommand ImportUsbIdsCommand { get; }
}
