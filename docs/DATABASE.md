# Database

SQLite, schema version 1. The version is kept in `PRAGMA user_version`; migrations are in
`src/OpenUSBStudio.Persistence/Migrations.cs`. Times are UTC ISO 8601 text. The application
does not open a database yet.

| Table | Holds |
|---|---|
| `devices` | One row per machine and instance ID, with the first and last time this application observed it |
| `observations` | What one source reported at one moment |
| `observation_properties` | Each value with its API or registry location, origin, confidence, read status and error code |
| `device_events` | Arrival, removal and management events |
| `storage_events` | Event log records with their original XML |
| `findings` | Diagnostic findings, including what they do not establish |
| `correlations` | Links between instances. They can be rebuilt and never merge devices |
| `settings` | User settings. Kept when history is cleared |

Connection state is stored only as something observed at a time. After a restart it is unknown
until Windows is asked again. Drive letters and disk numbers are never used as keys.

The database will contain device serial numbers. Treat it as personal data.
