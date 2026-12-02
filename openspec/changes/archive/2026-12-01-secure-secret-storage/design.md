# Design

## Context

`ISettingsRepository` (Core/Repositories.cs) is the single settings seam: `SettingsViewModel` loads/saves through it, `InvoiceListView` reads settings before a solidtime pull, and the API connector's refresh callback (`PersistRefreshedTokens` in AppServices) re-saves tokens through it. Secrets currently live in the `settings` row: `solidtime_password`, `solidtime_api_token`, `solidtime_oauth_access_token`, `solidtime_oauth_refresh_token`. Today's exe publishes as `win-x64` single-file (csproj pins `<RuntimeIdentifier>win-x64</RuntimeIdentifier>`).

## Goals / Non-Goals

**Goals:**
- Solidtime credentials in the OS-native credential store on every supported platform — Windows Credential Manager, macOS Keychain, Linux Secret Service; database columns empty.
- Zero changes to settings/picker/connector callers.
- Existing plaintext moves to the store once, automatically.

**Non-Goals:**
- Custom crypto or file-based fallbacks when a platform store is unavailable (failure is the designed behavior, not a downgrade).
- Encrypting the SQLite file itself, or moving taxes/business data anywhere.
- New credential-entry UI: existing settings fields remain the entry point.

## Decisions

- **Decorator over `ISettingsRepository`, not new call sites.** `SecretAwareSettingsRepository(ISettingsRepository inner, ISecretStore store)` in Data: `Get()` returns the inner settings with the four secret fields overlaid from the store; `Save()` writes the four secrets to the store, blanks them in the `AppSettings` it passes down, and saves the rest unchanged. `SettingsViewModel`, the picker path, and the OAuth refresh callback keep working untouched — they already speak `AppSettings`.
- **`ISecretStore` in Core next to `ISettingsRepository`.** Three members: `string? Get(string key)`, `void Set(string key, string value)`, `void Delete(string key)`. Keys: `InvoicingApp/solidtime-db-password`, `InvoicingApp/solidtime-api-token`, `InvoicingApp/solidtime-oauth-access`, `InvoicingApp/solidtime-oauth-refresh`. Four single-value generic credentials — no blobs, no JSON, each independently replaceable by the refresh flow.
- **Per-platform stores behind one seam, picked once at startup.** `ISecretStore` stays the single platform-neutral access point; the app project gains three implementations and a factory that chooses one via `OperatingSystem.IsWindows()/IsMacOS()/IsLinux()`. An unsupported platform refuses every save with a clear message — the same store-failure rule, never a silent plaintext fallback.
  - `WindowsCredentialStore`: advapi32 `CredReadW`/`CredWriteW`/`CredDeleteW`, generic credentials, `CRED_PERSIST_LOCAL_MACHINE`, UTF-16 blob (~80 lines).
  - `MacOSKeychainStore`: Security framework `SecItemAdd`/`SecItemCopyMatching`/`SecItemUpdate`/`SecItemDelete`, generic-password items with service "InvoicingApp" and account = the secret key.
  - `LinuxSecretServiceStore`: libsecret `secret_password_store_sync`/`secret_password_lookup_sync`/`secret_password_remove_sync` with a schema per key; requires a Secret Service provider (GNOME Keyring, KWallet) — absence throws, which the save-failure rule surfaces.
  - All P/Invoke, no NuGet. Unit tests use a fake store; the P/Invoke layers are covered by compile checks plus each platform's manual check.
- **Publishing goes per-OS.** The csproj drops the hard `win-x64` pin; each platform publishes with its own `-r win-x64|osx-x64|linux-x64`. Existing Windows build commands keep working unchanged (the RID defaults to win-x64 for the current box).
- **Migration inside `Get()`.** If a DB column is non-empty while the store lacks the key: write the store, then persist the cleared column via the inner repository (a narrow UPDATE of just that column, not a full `Save`, so a read never rewrites unrelated fields). Runs once; afterwards the columns stay empty.
- **Store failure = refused save.** `Set` throwing propagates out of `Save` before the inner `Save` runs, so nothing is half-persisted; the settings view model catches and shows the message. A failing `Get` (store unreadable, e.g. Linux without a keyring) surfaces as a settings-load error telling the user which platform store was expected.
- **Columns stay, empty.** No migration file: rollback to an older exe still reads empty columns and the user re-enters the password once — cheaper than a reversible migration dance for four strings.

## Risks / Trade-offs

- [OS stores are per-user] → the database file copied to another machine/user loses credentials by design; the user re-enters them once. This is the point of the change.
- [DB backups no longer contain credentials] → same as above; connection still configured, only the secret must be re-entered.
- [`Get()` performs a write during migration] → one-time, idempotent, and the only place with both the legacy and target values in hand; the narrow column UPDATE keeps it side-effect-free for other fields.
- [Store failure blocks saving all settings] → intentional: half-persisted settings (endpoint saved, token lost) are worse than a clear retry.
- [macOS/Linux stores cannot be executed on this Windows dev box] → compile-checked via cross-publish (`-r osx-x64`, `-r linux-x64`) plus a manual check on each OS; implementations stay small and symmetric so the risk is the P/Invoke surface, not the logic.
- [Linux without a Secret Service provider (headless/wrong DE)] → save refused with the store-failure message, by design; the user installs a keyring or re-enters credentials per session.
- [Cross-platform publish widens test surface] → `dotnet test` still runs on Windows only; non-Windows behavior rides on the fake-store tests plus each platform's manual check.

## Migration Plan

Normal app update. First run migrates any existing plaintext automatically. Rollback = previous exe; empty columns degrade to re-entering credentials once.
