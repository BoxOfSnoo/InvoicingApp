# Tasks

## 1. Implementation

- [x] 1.1 Change `SuggestedFileName` in `OnBackupDatabase` (src/InvoicingApp/Views/SettingsView.axaml.cs) to `invoices-backup-<yyyy-MM-dd>.db` using the current date; verify the project compiles (`dotnet build src/InvoicingApp`).
- [x] 1.2 Run the app, open Settings → Backup Database, and verify the save dialog suggests `invoices-backup-` + today's ISO date + `.db`.
