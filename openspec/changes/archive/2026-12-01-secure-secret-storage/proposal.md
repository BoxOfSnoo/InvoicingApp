# Proposal

## Why

The solidtime PostgreSQL password, API personal token, and OAuth access/refresh tokens are stored plaintext in the app's SQLite settings row. The OS credential store protects them at rest and was the flagged upgrade path in the API connector's design.

## What Changes

- A `ISecretStore` seam (get/set/delete by key) — the single platform-neutral access point — with per-platform OS-store implementations selected at runtime: Windows Credential Manager, macOS Keychain, and Linux Secret Service (all P/Invoke, no new dependency).
- A secret-aware settings repository decorator: `Get()` overlays credentials from the OS store; `Save()` writes credentials to the store and leaves the database columns empty. Callers (settings view model, solidtime picker, OAuth refresh callback) keep their signatures.
- All solidtime credentials move: DB password, personal API token, OAuth access/refresh tokens. Non-secret settings (endpoint, client ID, organization id, expiry) stay in the database.
- One-time migration: on read, a credential found plaintext in the database and missing from the store is moved to the store and its column cleared.
- Existing settings fields remain the entry point; the connections tab notes that credentials are stored in the operating system's credential store. Store failures abort the save with an error instead of half-persisting.

## Capabilities

### New Capabilities

(none)

### Modified Capabilities

- `data-storage`: the SQLite settings row no longer contains solidtime credentials; the "SQLite storage without external services" requirement gains that exception.
- `solidtime-integration`: new requirement — solidtime credentials (connection password, API token, OAuth tokens) live in the OS credential store, with legacy plaintext migrated and cleared.

## Impact

- `src/InvoicingApp.Core/Repositories.cs`: `ISecretStore` interface.
- `src/InvoicingApp.Data`: `SecretAwareSettingsRepository` decorator + tests with fakes.
- `src/InvoicingApp`: three platform stores (`WindowsCredentialStore` advapi32, `MacOSKeychainStore` Security framework, `LinuxSecretServiceStore` libsecret) + a runtime factory picking one by OS, wrapped around the SQLite settings repository; connections-tab hint text.
- Publishing: drop the csproj `win-x64` RuntimeIdentifier pin; each OS builds with its own `-r win-x64|osx-x64|linux-x64` publish.
- No schema change: existing credential columns remain (empty) so rollback keeps working.
