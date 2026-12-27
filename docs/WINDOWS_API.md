# Windows API notes

| Purpose | Calls | File (`src/OpenUSBStudio.Win32`) |
|---|---|---|
| Devices, present and past | `SetupDiGetClassDevsW` with and without `DIGCF_PRESENT`, `CM_Get_DevNode_PropertyW` | `DeviceSource.cs` |
| Hubs and ports | USB hub IOCTLs as in Microsoft's USBView sample | `TopologySource.cs` |
| Notifications | `CM_Register_Notification` for the USB device and hub interface classes | `DeviceNotifications.cs` |
| Event logs | `EvtQuery`, `EvtNext`, `EvtRender`, `EvtGetChannelConfigProperty` | `EventLogReader.cs` |
| Management | `CM_Enable_DevNode`, `CM_Disable_DevNode`, `CM_Request_Device_EjectW`, `DiUninstallDevice` | `DeviceControl.cs` |
| Volumes | `IOCTL_STORAGE_GET_DEVICE_NUMBER`, `IOCTL_STORAGE_QUERY_PROPERTY` | `VolumeSource.cs` |

The constants and structure offsets are written from the Windows headers as remembered and documented; they are
tested only against synthetic data. Check them against the SDK headers and on hardware.

## Open research questions

1. Partition 1006 (version 7) was captured on one PC: it has `Capacity`, `Manufacturer`, `Model`, `Revision`,
   `BusType` and `ParentId`, and no `FileSystem`. No 1001 record was saved there, so its fields are still unknown.
2. Whether `FirstInstallDate`, `LastArrivalDate` and `LastRemovalDate` mean what their names suggest.
3. The `Enum\FTDIBUS` special case in USBDeview. Not implemented.
4. Whether the diagnostic channels can be read without administrator rights.
