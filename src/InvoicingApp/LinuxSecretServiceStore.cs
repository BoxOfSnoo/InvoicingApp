using System;
using System.Runtime.InteropServices;
using InvoicingApp.Core;

namespace InvoicingApp;

/// <summary>solidtime credential storage via the Linux Secret Service (libsecret, backed by
/// GNOME Keyring or KWallet). Requires a running secret service; its absence makes Set throw,
/// which refuses the save by design. Only invoked on Linux.</summary>
public sealed class LinuxSecretServiceStore : ISecretStore
{
    private const string LibSecret = "libsecret-1.so.1";
    private const string LibGlib = "libglib-2.0.so.0";
    private const int SecretSchemaNone = 0;
    private const int SecretSchemaAttributeString = 0;
    private const int SecretSchemaAttributeCount = 32;

    private enum SecretSchemaAttributeType { None = 0, String = SecretSchemaAttributeString }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecretSchemaAttribute
    {
        public IntPtr Name;
        public SecretSchemaAttributeType Type;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecretSchema
    {
        public IntPtr Name;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = SecretSchemaAttributeCount)]
        public SecretSchemaAttribute[] Attributes;
    }

    [DllImport(LibSecret)]
    private static extern bool secret_password_store_sync(ref SecretSchema schema, IntPtr attributes,
        IntPtr collection, string label, string password, IntPtr cancellable, out IntPtr error);

    [DllImport(LibSecret)]
    private static extern IntPtr secret_password_lookup_sync(ref SecretSchema schema, IntPtr attributes,
        IntPtr cancellable, out IntPtr error);

    [DllImport(LibSecret)]
    private static extern bool secret_password_remove_sync(ref SecretSchema schema, IntPtr attributes,
        IntPtr cancellable, out IntPtr error);

    [DllImport(LibSecret)]
    private static extern void secret_password_free(IntPtr password);

    [DllImport(LibGlib)]
    private static extern IntPtr g_hash_table_new(IntPtr hashFunc, IntPtr equalFunc);

    [DllImport(LibGlib)]
    private static extern void g_hash_table_insert(IntPtr table, IntPtr key, IntPtr value);

    [DllImport(LibGlib)]
    private static extern void g_hash_table_destroy(IntPtr table);

    [DllImport(LibGlib)]
    private static extern void g_error_free(IntPtr error);

    // String hash/equal are required: libsecret looks attributes up in OUR table with its own keys.
    private static readonly IntPtr GStrHash = Export("g_str_hash");
    private static readonly IntPtr GStrEqual = Export("g_str_equal");

    private static IntPtr Export(string name)
    {
        var library = NativeLibrary.Load(LibGlib);
        return NativeLibrary.GetExport(library, name);
    }

    // One schema for all secrets; the per-secret key rides in the "key" attribute.
    private static SecretSchema Schema = CreateSchema();

    private static SecretSchema CreateSchema()
    {
        var attributes = new SecretSchemaAttribute[SecretSchemaAttributeCount];
        attributes[0] = new SecretSchemaAttribute { Name = Marshal.StringToHGlobalAnsi("key"), Type = SecretSchemaAttributeType.String };
        return new SecretSchema
        {
            Name = Marshal.StringToHGlobalAnsi("InvoicingApp"),
            Flags = SecretSchemaNone,
            Attributes = attributes,
        };
    }

    public string? Get(string key)
    {
        using var attributes = new SecretAttributes(key);
        var password = secret_password_lookup_sync(ref Schema, attributes, IntPtr.Zero, out var error);
        ThrowIfError(error, key);
        try
        {
            return password == IntPtr.Zero ? null : Marshal.PtrToStringAnsi(password);
        }
        finally
        {
            secret_password_free(password);
        }
    }

    public void Set(string key, string value)
    {
        using var attributes = new SecretAttributes(key);
        if (!secret_password_store_sync(ref Schema, attributes, IntPtr.Zero, $"InvoicingApp {key}", value,
                IntPtr.Zero, out var error))
            ThrowIfError(error, key, "Is a keyring service (GNOME Keyring or KWallet) running?");
    }

    public void Delete(string key)
    {
        using var attributes = new SecretAttributes(key);
        // Removing an absent secret is not an error, matching the other stores.
        secret_password_remove_sync(ref Schema, attributes, IntPtr.Zero, out var error);
        ThrowIfError(error, key);
    }

    private static void ThrowIfError(IntPtr error, string key, string? hint = null)
    {
        if (error == IntPtr.Zero) return;
        // GError layout: domain (int), code (int), then the message pointer.
        var message = Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(error, 2 * sizeof(int)));
        g_error_free(error);
        throw new InvalidOperationException(
            $"Could not access '{key}' in the Secret Service ({message}).{(hint is null ? "" : " " + hint)}");
    }

    private sealed class SecretAttributes : IDisposable
    {
        private IntPtr _table;
        private readonly IntPtr _key;
        private readonly IntPtr _value;

        public SecretAttributes(string key)
        {
            _table = g_hash_table_new(GStrHash, GStrEqual);
            _key = Marshal.StringToHGlobalAnsi(key);
            _value = Marshal.StringToHGlobalAnsi(key);
            g_hash_table_insert(_table, _key, _value);
        }

        public static implicit operator IntPtr(SecretAttributes attributes) => attributes._table;

        public void Dispose()
        {
            if (_table == IntPtr.Zero) return;
            g_hash_table_destroy(_table); // plain g_hash_table_new frees neither keys nor values
            _table = IntPtr.Zero;
            Marshal.FreeHGlobal(_key);
            Marshal.FreeHGlobal(_value);
        }
    }
}
