// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Identity;

namespace OpenUSBStudio.Core.Models;

// These names are stored in the database. Add members, but do not rename them.
public enum DeviceEventType { Arrived, Removed, Disabled, Enabled, Uninstalled }

public sealed record DeviceEvent(
    DeviceIdentity Identity,
    DeviceEventType Type,
    DateTimeOffset OccurredUtc,
    SourceKind Source,
    string? Detail = null);

/// <summary>One event log record. The XML is kept so that it can be read again as parsing improves.</summary>
public sealed record StorageEvent(
    string MachineId,
    string Channel,
    int EventId,
    long RecordId,
    DateTimeOffset EventUtc,
    DateTimeOffset CollectedUtc,
    string RawXml,
    int? DiskNumber = null,
    string? Vendor = null,
    string? Product = null,
    string? Revision = null,
    string? SerialNumber = null,
    string? ParentId = null,
    long? CapacityBytes = null,
    int? BusType = null,
    string? FileSystem = null);

public sealed record DiagnosticFinding(
    string Code,
    DeviceIdentity? Device,
    string Observed,
    string Source,
    DateTimeOffset ObservedUtc,
    Confidence Confidence,
    string Establishes,
    string DoesNotEstablish);
