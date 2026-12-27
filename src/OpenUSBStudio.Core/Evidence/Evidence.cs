// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Identity;

namespace OpenUSBStudio.Core.Evidence;

// These names are stored in the database. Add members, but do not rename them.
public enum SourceKind { SetupApi, ConfigurationManager, UsbHubIoctl, Registry, EventLog, DeviceNotification }

public enum ValueOrigin { Direct, Derived }

public enum ReadStatus { Ok, NotPresent, AccessDenied, Failed }

public enum Confidence { Low, Medium, High }

/// <summary>One value, or the reason there is none. <paramref name="Source"/> names the API or registry location.</summary>
public sealed record PropertyEvidence(
    string Name,
    string? Value,
    string Source,
    ValueOrigin Origin = ValueOrigin.Direct,
    Confidence Confidence = Confidence.High,
    ReadStatus Status = ReadStatus.Ok,
    int? ErrorCode = null);

/// <summary>What one source said about one device at one moment.</summary>
public sealed record DeviceObservation(
    DeviceIdentity Identity,
    SourceKind Source,
    DateTimeOffset CollectedUtc,
    IReadOnlyList<PropertyEvidence> Properties,
    DateTimeOffset? EventUtc = null);

public static class PropertyNames
{
    public const string HardwareId = nameof(HardwareId);
    public const string VendorName = nameof(VendorName);
    public const string ProductName = nameof(ProductName);
    public const string FriendlyName = nameof(FriendlyName);
    public const string Class = nameof(Class);
    public const string SubClass = nameof(SubClass);
    public const string Protocol = nameof(Protocol);
    public const string ContainerId = nameof(ContainerId);
    public const string DriverKey = nameof(DriverKey);
    public const string InfPath = nameof(InfPath);
    public const string IsPresent = nameof(IsPresent);
    public const string IsDisabled = nameof(IsDisabled);
    public const string ProblemCode = nameof(ProblemCode);
    public const string Parent = nameof(Parent);
    public const string Service = nameof(Service);
    public const string DeviceDescription = nameof(DeviceDescription);
    public const string BusReportedName = nameof(BusReportedName);
    public const string Manufacturer = nameof(Manufacturer);
    public const string DeviceClass = nameof(DeviceClass);
    public const string CompatibleIds = nameof(CompatibleIds);
    public const string Location = nameof(Location);
    public const string DriverDescription = nameof(DriverDescription);
    public const string DriverVersion = nameof(DriverVersion);
    public const string DriverProvider = nameof(DriverProvider);
    public const string InstallDate = nameof(InstallDate);
    public const string FirstInstallDate = nameof(FirstInstallDate);
    public const string LastArrivalDate = nameof(LastArrivalDate);
    public const string LastRemovalDate = nameof(LastRemovalDate);
}
