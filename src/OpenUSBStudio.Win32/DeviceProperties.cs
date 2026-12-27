// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Win32.Native;

namespace OpenUSBStudio.Win32;

/// <summary>The DEVPKEYs this application reads (devpkey.h).</summary>
internal static class DeviceProperties
{
    private static readonly Guid Device = new("a45c254e-df1c-4efd-8020-67d146a850e0");
    private static readonly Guid Driver = new("a8b865dd-2e3d-4094-ad97-e593a70c75d6");
    private static readonly Guid Relations = new("4340a6c5-93fa-4706-972c-7b648008a5a7");
    private static readonly Guid Dates = new("83da6326-97a6-4088-9453-a1923f573b29");

    public static readonly DevPropKey DriverKey = new(Device, 11);
    public static readonly DevPropKey ProblemCode = new(Relations, 3);

    public static readonly (string Name, DevPropKey Key, string KeyName)[] All =
    [
        (PropertyNames.DeviceDescription, new(Device, 2), "DEVPKEY_Device_DeviceDesc"),
        (PropertyNames.HardwareId, new(Device, 3), "DEVPKEY_Device_HardwareIds"),
        (PropertyNames.CompatibleIds, new(Device, 4), "DEVPKEY_Device_CompatibleIds"),
        (PropertyNames.Service, new(Device, 6), "DEVPKEY_Device_Service"),
        (PropertyNames.DeviceClass, new(Device, 9), "DEVPKEY_Device_Class"),
        (PropertyNames.DriverKey, DriverKey, "DEVPKEY_Device_Driver"),
        (PropertyNames.Manufacturer, new(Device, 13), "DEVPKEY_Device_Manufacturer"),
        (PropertyNames.FriendlyName, new(Device, 14), "DEVPKEY_Device_FriendlyName"),
        (PropertyNames.Location, new(Device, 15), "DEVPKEY_Device_LocationInfo"),
        (PropertyNames.BusReportedName, new(new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2"), 4),
            "DEVPKEY_Device_BusReportedDeviceDesc"),
        (PropertyNames.ContainerId, new(new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), 2), "DEVPKEY_Device_ContainerId"),
        (PropertyNames.Parent, new(Relations, 8), "DEVPKEY_Device_Parent"),
        (PropertyNames.ProblemCode, ProblemCode, "DEVPKEY_Device_ProblemCode"),
        (PropertyNames.DriverDescription, new(Driver, 4), "DEVPKEY_Device_DriverDesc"),
        (PropertyNames.DriverVersion, new(Driver, 3), "DEVPKEY_Device_DriverVersion"),
        (PropertyNames.DriverProvider, new(Driver, 9), "DEVPKEY_Device_DriverProvider"),
        (PropertyNames.InfPath, new(Driver, 5), "DEVPKEY_Device_DriverInfPath"),
        (PropertyNames.InstallDate, new(Dates, 100), "DEVPKEY_Device_InstallDate"),
        (PropertyNames.FirstInstallDate, new(Dates, 101), "DEVPKEY_Device_FirstInstallDate"),
        (PropertyNames.LastArrivalDate, new(Dates, 102), "DEVPKEY_Device_LastArrivalDate"),
        (PropertyNames.LastRemovalDate, new(Dates, 103), "DEVPKEY_Device_LastRemovalDate"),
    ];
}
