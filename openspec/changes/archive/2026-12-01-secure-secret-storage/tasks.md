# Tasks

## 1. Secret store seam

- [x] 1.1 Add `ISecretStore` (Get/Set/Delete by key) to Core/Repositories.cs and the four credential key constants (`InvoicingApp/solidtime-db-password`, `…api-token`, `…oauth-access`, `…oauth-refresh`); verify build
- [x] 1.2 Implement `SecretAwareSettingsRepository(ISettingsRepository inner, ISecretStore store)` in Data: `Get()` overlays the four secrets from the store (migrating legacy plaintext: store missing + column non-empty → store write + narrow UPDATE clearing the column); `Save()` writes the four secrets to the store first, then blanks them in the `AppSettings` passed to the inner save; verify unit tests with fakes cover: save routes to store and leaves DB columns empty, load overlays store values, one-time migration clears the column, store write failure refuses the save with no DB write

## 2. Platform stores

- [x] 2.1 Implement `WindowsCredentialStore` in the app project via advapi32 P/Invoke (`CredReadW`/`CredWriteW`/`CredDeleteW`, generic credentials, `CRED_PERSIST_LOCAL_MACHINE`, UTF-16); verify app builds
- [x] 2.2 Implement `MacOSKeychainStore` via Security framework P/Invoke (`SecItemAdd`/`SecItemCopyMatching`/`SecItemUpdate`/`SecItemDelete`, generic-password items, service "InvoicingApp", account = secret key); verify it compiles (guard or partial class so the Windows build is unaffected)
- [x] 2.3 Implement `LinuxSecretServiceStore` via libsecret P/Invoke (`secret_password_store_sync`/`secret_password_lookup_sync`/`secret_password_remove_sync`, schema per key); verify it compiles (same guard/partial approach)
- [x] 2.4 Add the runtime factory (picks the store via `OperatingSystem.IsWindows()/IsMacOS()/IsLinux()`, unsupported platform → every save refused with a clear message), register it in AppServices wrapping the SQLite settings repository; drop the csproj `win-x64` RuntimeIdentifier pin; verify Windows build green and `dotnet publish -r osx-x64` / `-r linux-x64` cross-publish compile cleanly

## 3. UI touch

- [x] 3.1 Add a hint line in the Settings connections tab ("Credentials are stored in your operating system's credential store."); verify no view-model behavior changes (existing tests green)

## 4. Integration checks

- [x] 4.1 `dotnet test` fully green; `openspec validate secure-secret-storage` passes
- [x] 4.2 Manual live check on Windows: enter DB password and API token, save, confirm the `settings` row columns are empty and `InvoicingApp/…` entries appear in Windows Credential Manager; restart the app and confirm the values reload; re-test the solidtime connection. (macOS Keychain and Linux Secret Service get the same check when run on those platforms.)
- [x] 4.3 Publish both builds (`dotnet publish src/InvoicingApp -c Debug --self-contained true` and `-c Release`) and smoke-run `builds/Debug/InvoicingApp.exe`; osx/linux builds are compile-checked via 2.4's cross-publish
