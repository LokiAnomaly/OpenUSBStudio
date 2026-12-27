# OpenUSB Studio

USB diagnostics and observability for Windows. It aims to show what Windows reports,
where each value came from, and what is unknown.

**Status: all modules are written; none has been verified on real Windows hardware yet.** The code compiles and
its hardware-independent tests pass. Treat every reading as unconfirmed until you have worked through the
[hardware checklist](docs/TESTING.md).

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
publish\OpenUSBStudio.exe
```

The published program needs the .NET 10 Desktop Runtime.

Reading the storage diagnostic channels may need administrator rights. Enable, disable and uninstall ask for
elevation for that one action. Everything else is meant to work as a standard user.

Data is kept in `%LOCALAPPDATA%\OpenUSBStudio`. It contains device serial numbers; treat it as personal data.

## Documentation

[Architecture](docs/ARCHITECTURE.md) · [Windows APIs](docs/WINDOWS_API.md) · [Database](docs/DATABASE.md) ·
[Testing](docs/TESTING.md) · [Known limitations](docs/LIMITATIONS.md) · [Roadmap](ROADMAP.md)

## License

Copyright © 2026 LokiAnomaly. GNU General Public License, version 3 or (at your option)
any later version. No warranty. See [LICENSE](LICENSE).
