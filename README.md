# OpenUSB Studio

USB diagnostics and observability for Windows. It aims to show what Windows reports,
where each value came from, and what is unknown.

**Status: phase 2.** The application shell, domain model and storage layer exist. No module reads any USB
data yet. See [the database schema](docs/DATABASE.md).

## Build

On Windows with the .NET 10 SDK:

```bat
build.cmd
publish\OpenUSBStudio.exe
```

## Layout

| Project | Contents |
|---|---|
| `OpenUSBStudio.App` | WPF window, themes, controls, start-up |
| `OpenUSBStudio.Presentation` | View models and navigation, without WPF |
| `OpenUSBStudio.Core` | Domain model, identity and correlation rules |
| `OpenUSBStudio.Win32` | Windows API wrappers (phase 3 onwards) |
| `OpenUSBStudio.Services` | Application services (phase 3 onwards) |
| `OpenUSBStudio.Persistence` | SQLite schema and repositories |
| `OpenUSBStudio.UsbIds` | `usb.ids` parser (phase 3) |

Logs are written to `%LOCALAPPDATA%\OpenUSBStudio\logs`.

## License

Copyright © 2026 LokiAnomaly. GNU General Public License, version 3 or (at your option)
any later version. No warranty. See [LICENSE](LICENSE).
