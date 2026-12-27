// SPDX-License-Identifier: GPL-3.0-or-later
namespace OpenUSBStudio.Persistence;

/// <summary>Never edit a released entry. Add a new one.</summary>
internal static class Migrations
{
    public static readonly IReadOnlyList<string> All =
    [
        """
        CREATE TABLE devices (
            machine_id TEXT NOT NULL COLLATE NOCASE,
            instance_id TEXT NOT NULL COLLATE NOCASE,
            first_seen_utc TEXT NOT NULL,
            last_seen_utc TEXT NOT NULL,
            PRIMARY KEY (machine_id, instance_id));
        CREATE TABLE observations (
            id INTEGER PRIMARY KEY,
            machine_id TEXT NOT NULL COLLATE NOCASE,
            instance_id TEXT NOT NULL COLLATE NOCASE,
            source TEXT NOT NULL,
            collected_utc TEXT NOT NULL,
            event_utc TEXT,
            FOREIGN KEY (machine_id, instance_id) REFERENCES devices ON DELETE CASCADE);
        CREATE INDEX ix_observations_device ON observations (machine_id, instance_id, collected_utc);
        CREATE TABLE observation_properties (
            observation_id INTEGER NOT NULL REFERENCES observations ON DELETE CASCADE,
            position INTEGER NOT NULL,
            name TEXT NOT NULL,
            value TEXT,
            source TEXT NOT NULL,
            origin TEXT NOT NULL,
            confidence TEXT NOT NULL,
            status TEXT NOT NULL,
            error_code INTEGER,
            PRIMARY KEY (observation_id, position));
        CREATE TABLE device_events (
            id INTEGER PRIMARY KEY,
            machine_id TEXT NOT NULL COLLATE NOCASE,
            instance_id TEXT NOT NULL COLLATE NOCASE,
            type TEXT NOT NULL,
            occurred_utc TEXT NOT NULL,
            source TEXT NOT NULL,
            detail TEXT);
        CREATE INDEX ix_device_events_time ON device_events (occurred_utc);
        CREATE TABLE storage_events (
            id INTEGER PRIMARY KEY,
            machine_id TEXT NOT NULL COLLATE NOCASE,
            channel TEXT NOT NULL,
            event_id INTEGER NOT NULL,
            record_id INTEGER NOT NULL,
            event_utc TEXT NOT NULL,
            collected_utc TEXT NOT NULL,
            raw_xml TEXT NOT NULL,
            disk_number INTEGER,
            vendor TEXT,
            product TEXT,
            revision TEXT,
            serial_number TEXT,
            parent_id TEXT,
            capacity_bytes INTEGER,
            bus_type INTEGER,
            file_system TEXT,
            UNIQUE (machine_id, channel, record_id, event_utc));
        CREATE TABLE findings (
            id INTEGER PRIMARY KEY,
            code TEXT NOT NULL,
            machine_id TEXT COLLATE NOCASE,
            instance_id TEXT COLLATE NOCASE,
            observed TEXT NOT NULL,
            source TEXT NOT NULL,
            observed_utc TEXT NOT NULL,
            confidence TEXT NOT NULL,
            establishes TEXT NOT NULL,
            does_not_establish TEXT NOT NULL);
        CREATE TABLE correlations (
            first_machine_id TEXT NOT NULL,
            first_instance_id TEXT NOT NULL,
            second_machine_id TEXT NOT NULL,
            second_instance_id TEXT NOT NULL,
            kind TEXT NOT NULL,
            confidence TEXT NOT NULL);
        CREATE TABLE settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);
        """,
    ];
}
