// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Models;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Core.Storage;

namespace OpenUSBStudio.Services;

public sealed record ReadReport(string Source, ChannelState State, int Read, int Added, int Unreadable,
    string? Message = null);

public sealed class StorageHistoryService(IEventLogReader reader, IEventRepository events, IDeviceSource devices)
{
    private const int Limit = 10000;

    public Task<IReadOnlyList<StorageEvent>> StoredAsync(CancellationToken ct = default) =>
        events.GetStorageEventsAsync(Limit, ct);

    public async Task<IReadOnlyList<ReadReport>> ReadLocalAsync(CancellationToken ct = default)
    {
        var reports = new List<ReadReport>();
        foreach (var (channel, ids) in StorageChannels.All)
        {
            var status = reader.Check(channel);
            // A disabled channel can still hold old records, so it is read too.
            if (status.State is ChannelState.NotFound or ChannelState.AccessDenied)
                reports.Add(new(channel, status.State, 0, 0, 0, status.Message));
            else
                reports.Add(await ReadAsync(channel, channel, false, ids, status.State, ct).ConfigureAwait(false));
        }
        return reports;
    }

    /// <summary>A saved .evtx file. Its events are filed under the computer named in them, not this one.</summary>
    public Task<ReadReport> ReadFileAsync(string path, CancellationToken ct = default) =>
        ReadAsync(path, path, true, [1001, 1006], ChannelState.Available, ct);

    private Task<ReadReport> ReadAsync(string label, string source, bool isFile, int[] ids, ChannelState state,
        CancellationToken ct) => Task.Run(async () =>
    {
        int read = 0, added = 0, unreadable = 0;
        try
        {
            foreach (var xml in reader.Query(source, isFile, StorageChannels.Query(ids), Limit, ct))
            {
                read++;
                var machine = isFile ? $"file:{StorageEventParser.Computer(xml) ?? "unknown"}" : devices.MachineId;
                if (StorageEventParser.Parse(xml, machine, DateTimeOffset.UtcNow) is not { } item) unreadable++;
                else if (await events.AddStorageEventAsync(item, ct).ConfigureAwait(false)) added++;
            }
            return new ReadReport(label, state, read, added, unreadable);
        }
        catch (UnauthorizedAccessException e)
        {
            return new ReadReport(label, ChannelState.AccessDenied, read, added, unreadable, e.Message);
        }
        catch (Win32Exception e)
        {
            return new ReadReport(label, ChannelState.Failed, read, added, unreadable, e.Message);
        }
    }, ct);
}
