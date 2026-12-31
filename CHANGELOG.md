# Changelog

## 1.0.0

- Update check against the GitHub releases, on the About page. Off at start unless enabled.
- Storage history: clear the application's copy, or also the Windows logs (administrator).
- Devices: remove disconnected and unknown devices (administrator).
- Interface moved from WPF to Avalonia 12.2.2. The .NET Desktop Runtime is no longer needed.
- Double-click or Enter on a device opens the Inspector.
- Double-click on a device in the USB topology opens the Inspector.
- Table headers follow horizontal scrolling. Clearer lines between columns, and the last column fills the width.
- The About page uses the full window width.
- Live monitor: "Clear data…" deletes the recorded device events. Log files stay.
- Overview: summary cards, full-width recent events, double-click to open the Inspector.
- Semi-transparent panels behind tables, the tree and property lists.
- App icon. About page with project link and built-in licenses.
- Standalone and runtime-dependent single-file builds.
- Application shell: navigation, themes, dependency injection, file logging.
- One page per module, each marked as not implemented.
- Domain model with per-value provenance, identity parsing and correlation rules.
- SQLite schema version 1 and repositories.
- Device inventory with `usb.ids` names and export to CSV, JSON, XML, HTML and text.
- USB topology and inspector with descriptors and volumes.
- Live monitor with history, rotating log and tray option.
- Storage history from the Partition and Storsvc diagnostic channels and from `.evtx` files.
- Diagnostics, confirmed device actions, overview, local speed test.
- Not every reading has been checked against the hardware checklist.
