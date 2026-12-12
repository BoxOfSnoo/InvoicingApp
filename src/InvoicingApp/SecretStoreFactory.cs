using InvoicingApp.Core;

namespace InvoicingApp;

/// <summary>Picks the OS-native credential store at runtime. Unsupported platform → a store whose
/// every write refuses, so a secret is never silently dropped to plaintext.</summary>
internal static class SecretStoreFactory
{
    public static ISecretStore Create() =>
        OperatingSystem.IsWindows() ? new WindowsCredentialStore()
        : OperatingSystem.IsMacOS() ? new MacOSKeychainStore()
        : OperatingSystem.IsLinux() ? new LinuxSecretServiceStore()
        : new NullSecretStore();
}

/// <summary>Platform with no known credential store: reads find nothing, writes fail loudly.</summary>
internal sealed class NullSecretStore : ISecretStore
{
    public string? Get(string key) => null;

    public void Set(string key, string value) =>
        throw new InvalidOperationException(
            "This operating system has no supported credential store, so nothing could be saved: " +
            "not the credentials, and not even the non-secret settings. " +
            "Run the app on a platform with a credential store for the connection to work.");
}
