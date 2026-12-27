# OpenUSBStudio roadmap

As of 27 December 2026.

Phases 3 to 8 were written in one pass, ahead of hardware checks. Work through
[the hardware checklist](docs/TESTING.md) before adding features.

## Status

| Phase | Content | State |
|---|---|---|
| 0 | Repository and research assessment | Done |
| 1 | Application shell | Done. Runs on Windows |
| 2 | Domain model and storage | Done. CI is green |
| 3 | Device inventory | Written, not checked on hardware |
| 4 | Topology and inspector | Written, not checked on hardware |
| 5 | Live monitor | Written, not checked on hardware |
| 6 | Storage history | Written, not checked on hardware |
| 7 | Diagnostics and management | Written, not checked on hardware |
| 8 | Speed test and export | Written, not checked on hardware |
| 9 | Hardening and release | Documentation started; testing and packaging open |

## Phase 3: device inventory

**Build**
- SetupAPI and Configuration Manager wrappers for connected devices (`DIGCF_PRESENT`).
- Read-only registry discovery for previously seen devices.
- `usb.ids` parser with a bundled copy and its licence notice.
- Machine ID, database start-up and saving observations.
- Device table with search, sorting, column choice, a connected/past filter, context menu and properties panel.
- CSV, JSON, XML, HTML and text export through one shared model. Escape HTML and XML, and neutralise CSV formulas.

**Done when** the list matches Device Manager on your PC, and past devices are never shown as connected.

**Check:** which arrival and removal dates Windows really stores, and whether discovery works without administrator rights.

## Phase 4: topology and inspector

**Build**
- Host controllers, root hubs, hubs, ports and devices as a tree.
- Hub IOCTLs for port status, speed and descriptors, including interfaces and endpoints.
- Device inspector showing where each value came from.

**Done when** the tree matches the physical connections, and unknown relationships stay unknown.

**Risks:** probably the hardest phase. The research does not cover hub IOCTLs, so it relies on Microsoft's documentation and USBView sample. Test structure sizes, and use the `EX_V2` query to detect SuperSpeed.

**Needs:** a hub, and USB 2 and USB 3 devices.

## Phase 5: live monitor

**Build**
- Notifications through `CM_Register_Notification`, then a fresh query of the affected device.
- Live list with filters, saved history, optional log file with a stated rotation rule.
- Tray icon and optional start of monitoring at launch.

**Done when** repeated plugging and unplugging is recorded correctly without freezing the window.

## Phase 6: storage history

**Build**
- `wevtapi` wrapper for the Partition and Storsvc diagnostic channels.
- Partition events 1001 and 1006, Storsvc event 1001, keeping the original XML.
- Linking events to devices, filtering and export.

**Done when** real events show correctly, and a missing or disabled channel is reported as unavailable.

**Open:** the fields of events 1001 and 1006, behaviour with missing fields, and the rights needed to read the logs.

**Needs:** event XML from your PC, with serial numbers removed. Keep channel access read-only.

## Phase 7: diagnostics and management

**Build**
- Warnings that state what was observed, its source and time, and what it does not prove.
- Enable, disable, eject and uninstall, each with confirmation and the real Windows error on failure.
- Administrator rights requested only for the action.

**Done when** every action works on a spare device and nothing changes without confirmation.

**Needs:** a spare device. Do not test disable or uninstall on your keyboard, mouse or system drive.

## Phase 8: speed test and export

**Build**
- Local read and write test with a chosen size, free-space check, cancel and cleanup.
- Unbuffered, sector-aligned I/O so that the cache does not inflate results.
- Export added to any module still missing it.

**Done when** results are repeatable and no temporary file remains, including after cancelling.

**Needs:** a USB drive with nothing important on it. Nothing is uploaded anywhere.

## Phase 9: hardening and release

- Hardware, performance and error-handling tests, on more than one PC if possible.
- Installer or portable package.
- README with screenshots, architecture and Windows API notes, build and test instructions, known limitations, changelog.

## Rules for every phase

- Licence: GPL-3.0-or-later.
- No invented hardware data, and no NirSoft code or assets.
- Views never call Windows APIs directly.
- Do not claim hardware validation without a hardware test.
- Report files changed, decisions, build and test results, limitations and the next step.
