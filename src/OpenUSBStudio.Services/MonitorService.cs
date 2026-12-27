// SPDX-License-Identifier: GPL-3.0-or-later
using System.Threading.Channels;
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Export;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Models;
using OpenUSBStudio.Core.Platform;

namespace OpenUSBStudio.Services;

/// <summary>An append-only CSV log. At <paramref name="maxBytes"/> it moves to .1, keeping <paramref name="keep"/> old files.</summary>
public sealed class RollingLog(string path, long maxBytes = 1 << 20, int keep = 5)
{
    public string Path => path;

    public void Append(params string?[] cells)
    {
        var columns = cells.Select((_, i) => new ExportColumn($"c{i}", "")).ToList();
        var csv = Exporter.Write(new ExportTable("", columns, [cells]), ExportFormat.Csv);
        var line = csv[(csv.IndexOf('\n') + 1)..]; // without the header line

        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!);
        var file = new FileInfo(path);
        if (file.Exists && file.Length + line.Length > maxBytes)
        {
            for (var i = keep - 1; i >= 1; i--)
                if (File.Exists($"{path}.{i}")) File.Move($"{path}.{i}", $"{path}.{i + 1}", overwrite: true);
            File.Move(path, $"{path}.1", overwrite: true);
        }
        File.AppendAllText(path, line);
    }
}

public sealed record MonitorEvent(DeviceEvent Event, string Name);

public sealed class MonitorService : IDisposable
{
    private readonly IDeviceNotifications _notifications;
    private readonly IDeviceSource _source;
    private readonly IEventRepository _events;
    private readonly RollingLog _log;
    private readonly TimeSpan _settle;
    private readonly Channel<DeviceChange> _queue = Channel.CreateUnbounded<DeviceChange>();
    private readonly Dictionary<(string, bool), DateTimeOffset> _recent = [];
    private readonly Task _worker;

    public MonitorService(IDeviceNotifications notifications, IDeviceSource source, IEventRepository events,
        RollingLog log, TimeSpan? settle = null)
    {
        (_notifications, _source, _events, _log) = (notifications, source, events, log);
        _settle = settle ?? TimeSpan.FromMilliseconds(500);
        notifications.Changed += change => _queue.Writer.TryWrite(change);
        _worker = Task.Run(ProcessAsync);
    }

    public bool IsRunning { get; private set; }
    public bool LogToFile { get; set; }
    public string LogPath => _log.Path;
    public event Action<MonitorEvent>? Recorded;
    public event Action<Exception>? Failed;

    public void Start()
    {
        if (IsRunning) return;
        _notifications.Start();
        IsRunning = true;
    }

    public void Stop()
    {
        if (!IsRunning) return;
        _notifications.Stop();
        IsRunning = false;
    }

    private async Task ProcessAsync()
    {
        await foreach (var change in _queue.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try { await RecordAsync(change).ConfigureAwait(false); }
            catch (Exception e) { Failed?.Invoke(e); }
        }
    }

    private async Task RecordAsync(DeviceChange change)
    {
        // A hub announces both its hub and its device interface. Report it once.
        var key = (change.InstanceId.ToUpperInvariant(), change.Arrived);
        var duplicate = _recent.TryGetValue(key, out var last) && change.TimeUtc - last < TimeSpan.FromMilliseconds(250);
        _recent[key] = change.TimeUtc;
        if (duplicate) return;
        _recent.Remove((key.Item1, !change.Arrived));

        // The notification only says which device. Everything else is asked for again.
        var wait = change.TimeUtc + _settle - DateTimeOffset.UtcNow;
        if (wait > TimeSpan.Zero) await Task.Delay(wait).ConfigureAwait(false);
        var observation = _source.Read(change.InstanceId);
        string? Value(string name) => observation?.Properties
            .FirstOrDefault(p => p.Name == name && p.Status == ReadStatus.Ok)?.Value;
        var name = Value(PropertyNames.FriendlyName) ?? Value(PropertyNames.BusReportedName)
            ?? Value(PropertyNames.DeviceDescription) ?? change.InstanceId;

        var item = new DeviceEvent(new DeviceIdentity(_source.MachineId, change.InstanceId),
            change.Arrived ? DeviceEventType.Arrived : DeviceEventType.Removed, change.TimeUtc,
            SourceKind.DeviceNotification, name);
        await _events.AddDeviceEventAsync(item).ConfigureAwait(false);
        if (LogToFile)
            _log.Append(item.OccurredUtc.ToString("O"), item.Type.ToString(), name, change.InstanceId);
        Recorded?.Invoke(new(item, name));
    }

    public void Dispose()
    {
        Stop();
        _queue.Writer.TryComplete();
        _worker.Wait(TimeSpan.FromSeconds(2));
        _notifications.Dispose();
    }
}
