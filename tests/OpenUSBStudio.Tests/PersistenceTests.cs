// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Models;
using OpenUSBStudio.Persistence;
using Xunit;

namespace OpenUSBStudio.Tests;

public sealed class PersistenceTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ousb").FullName;
    private static readonly DeviceIdentity Id = new("pc", @"USB\VID_1234&PID_ABCD\SERIAL01");
    private static readonly DateTimeOffset Noon = new(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(1));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private Database Create()
    {
        var database = new Database(SqliteConnectionFactory.ForFile(Path.Combine(_folder, "test.db"), pooling: false));
        database.MigrateAsync().GetAwaiter().GetResult();
        return database;
    }

    private static DeviceObservation Observation(DeviceIdentity id, DateTimeOffset at) => new(id, SourceKind.Registry, at,
        [new PropertyEvidence("FriendlyName", "Stick '; DROP TABLE devices; --", "Enum"),
         new PropertyEvidence("InfPath", null, "CM", ValueOrigin.Derived, Confidence.Low, ReadStatus.AccessDenied, 5)]);

    [Fact]
    public async Task Touching_moves_only_the_last_observed_time_forward()
    {
        var repository = new ObservationRepository(Create());
        await repository.AddAsync(Observation(Id, Noon));
        await repository.TouchAsync(Id, Noon.AddHours(1));
        await repository.TouchAsync(Id, Noon.AddHours(-1));

        var history = Assert.Single(await repository.GetDevicesAsync());
        Assert.Equal(Noon, history.FirstSeenUtc);
        Assert.Equal(Noon.AddHours(1), history.LastSeenUtc);
    }

    [Fact]
    public async Task Migrating_twice_is_safe_and_a_newer_schema_is_refused()
    {
        var database = Create();
        await database.MigrateAsync();

        var connect = SqliteConnectionFactory.ForFile(Path.Combine(_folder, "test.db"), pooling: false);
        using (var connection = connect())
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA user_version = {Database.SchemaVersion + 1}";
            command.ExecuteNonQuery();
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.MigrateAsync());
    }

    [Fact]
    public async Task Observations_round_trip_with_their_provenance()
    {
        var repository = new ObservationRepository(Create());
        await repository.AddAsync(Observation(Id, Noon));
        var read = (await repository.GetAsync(new DeviceIdentity("PC", Id.InstanceId.ToLowerInvariant()))).Single();

        Assert.Equal(Noon, read.CollectedUtc);
        Assert.Equal(TimeSpan.Zero, read.CollectedUtc.Offset);
        Assert.Equal(Observation(Id, Noon).Properties, read.Properties);
        Assert.Null(read.EventUtc);
    }

    [Fact]
    public async Task First_and_last_seen_span_all_observations()
    {
        var repository = new ObservationRepository(Create());
        await repository.AddAsync(Observation(Id, Noon));
        await repository.AddAsync(Observation(Id, Noon.AddDays(-1)));

        var device = (await repository.GetDevicesAsync()).Single();
        Assert.Equal(Noon.AddDays(-1), device.FirstSeenUtc);
        Assert.Equal(Noon, device.LastSeenUtc);
    }

    [Fact]
    public async Task The_same_event_record_is_stored_once()
    {
        var events = new EventRepository(Create());
        var item = new StorageEvent("pc", "Test/Channel", 1006, 42, Noon, Noon, "<Event/>", CapacityBytes: 16_000_000_000);
        Assert.True(await events.AddStorageEventAsync(item));
        Assert.False(await events.AddStorageEventAsync(item));
        // A cleared log reuses record numbers, so the time tells them apart.
        Assert.True(await events.AddStorageEventAsync(item with { EventUtc = Noon.AddHours(1) }));

        var read = await events.GetStorageEventsAsync(10);
        Assert.Equal(2, read.Count);
        Assert.Equal(item, read[1]);
    }

    [Fact]
    public async Task Events_findings_and_correlations_round_trip()
    {
        var database = Create();
        var events = new EventRepository(database);
        var findings = new FindingRepository(database);
        var correlations = new CorrelationRepository(database);
        var arrived = new DeviceEvent(Id, DeviceEventType.Arrived, Noon, SourceKind.DeviceNotification);
        var finding = new DiagnosticFinding("TEST", null, "seen", "test", Noon, Confidence.Low, "a", "b");
        var link = new Correlation(Id, new DeviceIdentity("pc", "B"), CorrelationKind.SameContainer, Confidence.High);

        await events.AddDeviceEventAsync(arrived);
        await findings.AddAsync(finding);
        await correlations.ReplaceAllAsync([link]);
        await correlations.ReplaceAllAsync([link]);

        Assert.Equal(arrived, (await events.GetDeviceEventsAsync(10)).Single());
        Assert.Equal(finding, (await findings.GetAllAsync()).Single());
        Assert.Equal(link, (await correlations.GetAllAsync()).Single());
    }

    [Fact]
    public async Task Clearing_device_events_keeps_other_history()
    {
        var database = Create();
        var observations = new ObservationRepository(database);
        var events = new EventRepository(database);
        await observations.AddAsync(Observation(Id, Noon));
        await events.AddDeviceEventAsync(new DeviceEvent(Id, DeviceEventType.Arrived, Noon,
            SourceKind.DeviceNotification, "Disk"));

        await events.ClearDeviceEventsAsync();

        Assert.Empty(await events.GetDeviceEventsAsync(10));
        Assert.Single(await observations.GetDevicesAsync());
    }

    [Fact]
    public async Task Deleting_a_device_removes_its_observations()
    {
        var database = Create();
        var observations = new ObservationRepository(database);
        await observations.AddAsync(Observation(Id, Noon));

        await observations.DeleteAsync([Id]);

        Assert.Empty(await observations.GetDevicesAsync());
        Assert.Empty(await observations.GetAsync(Id));
    }

    [Fact]
    public async Task Clearing_history_keeps_settings()
    {
        var database = Create();
        var observations = new ObservationRepository(database);
        var settings = new SettingsRepository(database);
        await observations.AddAsync(Observation(Id, Noon));
        await settings.SetAsync("key", "one");
        await settings.SetAsync("key", "two");

        await database.ClearHistoryAsync();

        Assert.Empty(await observations.GetDevicesAsync());
        Assert.Empty(await observations.GetAsync(Id));
        Assert.Equal("two", await settings.GetAsync("key"));
        Assert.Null(await settings.GetAsync("absent"));
    }
}
