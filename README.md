# <img src="src/OpenUSBStudio.App/icon.png" alt="" width="32"> OpenUSB Studio

USB diagnostics and observability for Windows. It aims to show what Windows reports,
where each value came from, and what is unknown.

**Status: first release.** The app runs on Windows, but its readings have not all been checked against the
[hardware checklist](docs/TESTING.md). Treat them with that in mind.

## Screenshots

<img src="screenshots/overview.webp" alt="Overview page">

| | |
|:---:|:---:|
| <img src="screenshots/usbtopology.webp" alt="USB topology page"><br>**USB topology** | <img src="screenshots/devices.webp" alt="Devices page"><br>**Devices** |
| <img src="screenshots/inspector.webp" alt="Inspector page"><br>**Inspector** | <img src="screenshots/storagehistory.webp" alt="Storage history page"><br>**Storage history** |
| <img src="screenshots/livemonitor.webp" alt="Live monitor page"><br>**Live monitor** | <img src="screenshots/diagnostics.webp" alt="Diagnostics page"><br>**Diagnostics** |
| <img src="screenshots/speedtest.webp" alt="Speed test page"><br>**Speed test** | <img src="screenshots/about.webp" alt="About page"><br>**About** |

## Modules

| Page | What it does | Source |
|---|---|---|
| Overview | Controller, hub, device and speed counts; recent events | All below |
| USB topology | Controllers, hubs, ports, devices | Hub IOCTLs |
| Devices | Connected and past devices; export; eject, enable, disable, uninstall | SetupAPI, Configuration Manager |
| Inspector | Properties with their source, descriptors, endpoints, volumes | As above |
| Storage history | USB storage events, from the live channels or an `.evtx` file | `wevtapi` |
| Live monitor | Arrival and removal, saved history, optional CSV log, tray | `CM_Register_Notification` |
| Diagnostics | Rule-based findings stating what they do and do not establish | Recorded observations |
| Speed test | Unbuffered sequential write and read on a USB volume | Temporary file |

## Build

On Windows with the .NET 10 SDK:

```bat
build.cmd
```

| Output | Needs on the user's computer |
|---|---|
| `publish\standalone\OpenUSBStudio.exe` | Nothing |
| `publish\small\OpenUSBStudio.exe` | .NET 10 Runtime |

Each is a single file: libraries, `usb.ids`, the icon and the license texts are inside it. `build.cmd standalone` or
`build.cmd small` builds only one. On first start, .NET unpacks the native libraries to a folder under `%TEMP%`.

The interface is built with [Avalonia](https://avaloniaui.net/).

Reading the storage diagnostic channels may need administrator rights. Enable, disable and uninstall ask for
elevation for that one action. Everything else is meant to work as a standard user.

The only network request is the update check on the About page, to `api.github.com`. It runs when asked, or at start
if you enable that. Removing disconnected devices and clearing the Windows storage logs ask for elevation.

Data is kept in `%LOCALAPPDATA%\OpenUSBStudio`. It contains device serial numbers; treat it as personal data.

## Documentation

[Architecture](docs/ARCHITECTURE.md) · [Windows APIs](docs/WINDOWS_API.md) · [Database](docs/DATABASE.md) ·
[Testing](docs/TESTING.md) · [Known limitations](docs/LIMITATIONS.md) · [Roadmap](ROADMAP.md)

## License

Copyright © 2026 Loki Δ∇∆ (LokiAnomaly). GNU General Public License, version 3 or (at your option)
any later version. No warranty. See [LICENSE](LICENSE). Licenses of the bundled components are in
[THIRD-PARTY-LICENSES.txt](THIRD-PARTY-LICENSES.txt); the About page shows them too.

Project page: <https://github.com/LokiAnomaly/OpenUSBStudio>
