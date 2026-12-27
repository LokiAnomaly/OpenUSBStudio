# OpenUSBStudio: Phase 0 assessment and Phase 1 plan

27 December 2026. Repository: `LokiAnomaly/openlcr-studio` at `79bae84`. Nothing in it was changed and no application code was written.

## 1. Before Phase 1

**Licence: decided.** LokiAnomaly, the author of OpenLCR Studio, chose GPL-3 for OpenUSBStudio. The project uses GPL-3.0-or-later, the same terms as OpenLCR Studio.

**Research archive.** The NirSoft zip holds the three original executables, their extracted icons, dialogs and string tables. Keep both zips out of the repository.

## 2. Repository assessment

| Area | Found |
|---|---|
| Framework | WPF, `net11.0-windows`, nullable and implicit usings on, one project, no NuGet packages |
| Startup | `StartupUri="MainWindow.xaml"`, empty `App` class |
| Theme | Built-in Fluent theme, `ThemeMode="System"` (light, dark, accent colour) |
| Navigation | `ListBox` toggling the `Visibility` of pages declared in `MainWindow.xaml` |
| MVVM, DI, logging | None. Logic is in code-behind, output goes to a text box |
| Tests | None. `check_compat.py` checks the upstream firmware tooling |
| Build | `build.cmd`, plus a GitHub Actions workflow on `windows-latest` |

The specification expects MVVM, navigation and dependency injection to reuse. They do not exist. **What is reusable is the visual design**, and the rest is new work.

| Reuse | How |
|---|---|
| Fonts and `Title`, `BodyStrong`, `Body`, `Caption`, `Icon`, `Card` styles | Move from `App.xaml` to `Themes/Typography.xaml` and `Themes/Cards.xaml` |
| `NavItem`, `SelectorBarItem`, `SelectorBar` styles | Move to `Themes/Navigation.xaml` |
| InfoBar and confirmation dialog (inline in `MainWindow.xaml`) | Extract into two controls |
| Window layout (200 px navigation pane), `app.manifest` | Copy. Make the pane resizable and rename the manifest identity |
| CI workflow | Adapt. Add a test step |
| `PcMode/`, `CommandLine.cs`, `SourceDownloader.cs`, Build/Flash/Device pages | Do not carry over. They are specific to the tester |

The pages sit in a `ScrollViewer` capped at 720 px. That suits forms, not wide tables or a tree, so module views need a full-width host with their own scrolling.

## 3. Research corrections

The three executables match the reported SHA-256 hashes. I spot-checked claims against them, not every claim.

| Research says | What I found | Effect |
|---|---|---|
| `{83da6326-…}` is `DEVPKEY_DeviceInterface_FriendlyName` | USBDeview reads it with IDs `0064` to `0067`. These are the install, first install, last arrival and last removal dates | Read them through `CM_Get_DevNode_Property`. Unresolved question 7 is largely answered |
| USBLogView's notification carries an instance ID or handle | On `WM_DEVICECHANGE` (at `0x8A9F`) it starts a 500 ms timer without reading the payload | Answers question 2 for this step. The timer's rescan was not traced |
| Notifications are registered with `RegisterWindowMessage` | That call does not register device notifications. I found no `RegisterDeviceNotification` or `CM_Register_Notification` name | Use `CM_Register_Notification` |
| `SetupDiCallClassInstallParams`, `SP_CLASSINSTALL_DISABLE` | The binaries name `SetupDiSetClassInstallParamsA` and `SetupDiCallClassInstaller` | Use `DIF_PROPERTYCHANGE` with `DICS_ENABLE` / `DICS_DISABLE` |
| Instance ID contains `&REV_`, and its suffix is the serial number | `USB\VID_…&PID_…` instance IDs carry no revision. Windows generates the suffix when there is no serial | Take revision from hardware IDs. Treat a generated suffix (`&` as second character) as no serial |
| `PortName` gives hub and port | `PortName` is the COM port name | Get hub and port from the hub IOCTLs |
| INF path comes from the `Service` value | `Service` names the driver service | Use `DEVPKEY_Device_DriverInfPath` |
| Presence under `DeviceClasses` means connected | Those keys outlive disconnection | Use SetupAPI with `DIGCF_PRESENT` |
| Six event-log sources | These are places to read from, not event definitions. The JSON lists five | Two channels and three channel/ID pairs: Partition 1001 and 1006, Storsvc 1001 |

The report's USBDeview section sizes are also wrong (`.text` is 129,595 bytes, not 64,236). Treat other addresses and sizes as leads.

**Gaps.** The research has nothing on hub IOCTLs, descriptors, interfaces or endpoints, so topology and most of the inspector rest on Microsoft's documentation and USBView sample.

## 4. Specification compared with the repository

| Specification module | Exists today |
|---|---|
| Overview, Topology, Inventory, Inspector, Storage history, Live monitor, Diagnostics, Management, Speed test | Nothing |
| Export | One CSV export in `DevicePage`. A new shared model is needed |
| Persistence, usb.ids | Nothing |
| UI foundation | Styles and theme, as above |

## 5. Phase 1 plan

Create a new repository, keeping OpenLCR Studio untouched as the reference.

**Projects**, as in your specification: `App`, `Core`, `Win32`, `Services`, `Persistence`, `UsbIds`, `Tests`. `Core`, `UsbIds` and `Persistence` target `net10.0`; `App` and `Win32` target `net10.0-windows`. Put Windows integration tests in a second test project so the first one runs anywhere.

**.NET version.** I recommend .NET 10 over the current 11. 10 is long-term support, and both reach end of support on 14 November 2028. It is also available to me here, while 11 is not in the package feed I can use.

Steps, each ending in a build:

1. Solution, shared build properties, licence, notices, CI running build and tests.
2. Theme dictionaries moved over with attribution.
3. Shell: generic host for DI and logging (`Microsoft.Extensions.Hosting`), a navigation service, view models with `CommunityToolkit.Mvvm`.
4. InfoBar and confirmation dialog controls.
5. One view per module with an honest "not implemented yet" state and no sample data.
6. Tests for navigation and for resolving every registered view model.

Done when CI builds and tests pass, and you have confirmed on Windows 11 that navigation, light/dark themes and scaling work.

## 6. Risks and items to validate

| Item | How to validate |
|---|---|
| I cannot build or run WPF here (Linux, NuGet unreachable) | CI on `windows-latest`, plus your machine for UI and hardware |
| Hub IOCTL structure packing on x64 and ARM64 | Size and offset tests; compare with USBView on real hubs |
| SuperSpeed detection | Query `…CONNECTION_INFORMATION_EX_V2`; the `EX` speed field alone is not enough |
| Partition 1001 vs 1006 fields; missing fields | Capture real event XML as fixtures |
| Rights needed to read the diagnostic channels | Try as a standard user and as administrator |
| Arrival and removal dates (`0066`, `0067`) semantics | Plug and unplug a known device, compare values |
| Management needs elevation | Run the app unelevated; elevate a small helper for the action only |
| Tray icon: WPF has none | `Shell_NotifyIcon` wrapper |
| Speed test reads may come from cache | Unbuffered, sector-aligned I/O |
| Device strings are untrusted input | Escape HTML and XML exports; neutralise CSV formulas |
| `usb.ids` licence | Offered under GPL or 3-clause BSD; include the chosen notice |
| `DataGrid` appearance under the Fluent theme | Prototype early in Phase 1 |

For the evidence questions, a small **read-only capture script** run on your PC would collect event XML and device properties. Its output contains serial numbers, so anonymise it before committing fixtures. I suggest writing it alongside Phase 2.
