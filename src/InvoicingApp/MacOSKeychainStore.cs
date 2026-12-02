using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using InvoicingApp.Core;

namespace InvoicingApp;

/// <summary>solidtime credential storage via the macOS Keychain (Security framework, generic-password
/// items under service "InvoicingApp", account = secret key). Only invoked on macOS; the Windows
/// build compiles it untouched because every entry point resolves at run time.</summary>
public sealed class MacOSKeychainStore : ISecretStore
{
    private const string Service = "InvoicingApp";
    private const int KcfStringEncodingUtf8 = 0x08000100;
    private const int ErrSecItemNotFound = -25300;
    private const int ErrSecDuplicateItem = -25299;

    // CFString values of the Security-framework constants (from SecItem.h).
    private const string KSecClass = "class";
    private const string KSecClassGenericPassword = "genp";
    private const string KSecAttrService = "svce";
    private const string KSecAttrAccount = "acct";
    private const string KSecValueData = "v_Data";
    private const string KSecReturnData = "r_Data";

    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
    private static extern IntPtr CFStringCreateWithCString(IntPtr alloc, string value, int encoding);

    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
    private static extern IntPtr CFDataCreate(IntPtr alloc, byte[] bytes, long length);

    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
    private static extern IntPtr CFDataGetBytePtr(IntPtr data);

    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
    private static extern long CFDataGetLength(IntPtr data);

    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
    private static extern IntPtr CFDictionaryCreate(IntPtr alloc, IntPtr[] keys, IntPtr[] values, long count,
        IntPtr keyCallbacks, IntPtr valueCallbacks);

    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
    private static extern void CFRelease(IntPtr cf);

    [DllImport("/System/Library/Frameworks/Security.framework/Security")]
    private static extern int SecItemAdd(IntPtr attributes, IntPtr result);

    [DllImport("/System/Library/Frameworks/Security.framework/Security")]
    private static extern int SecItemUpdate(IntPtr query, IntPtr updates);

    [DllImport("/System/Library/Frameworks/Security.framework/Security")]
    private static extern int SecItemCopyMatching(IntPtr query, out IntPtr result);

    [DllImport("/System/Library/Frameworks/Security.framework/Security")]
    private static extern int SecItemDelete(IntPtr query);

    // dlsym fetches exported data symbols (dictionary callbacks, kCFBooleanTrue) that DllImport cannot.
    [DllImport("/usr/lib/libSystem.dylib")]
    private static extern IntPtr dlsym(IntPtr handle, string symbol);

    private static IntPtr Symbol(string name) => dlsym(new IntPtr(-2), name); // RTLD_DEFAULT

    public string? Get(string key)
    {
        var query = Dictionary((KSecClass, Str(KSecClassGenericPassword)), (KSecAttrService, Str(Service)),
            (KSecAttrAccount, Str(key)), (KSecReturnData, Symbol("kCFBooleanTrue")));
        try
        {
            var status = SecItemCopyMatching(query, out var result);
            if (status == ErrSecItemNotFound) return null;
            if (status != 0) throw KeychainError(status, key);
            try
            {
                var bytes = new byte[CFDataGetLength(result)];
                Marshal.Copy(CFDataGetBytePtr(result), bytes, 0, bytes.Length);
                return Encoding.UTF8.GetString(bytes);
            }
            finally
            {
                CFRelease(result);
            }
        }
        finally
        {
            CFRelease(query);
        }
    }

    public void Set(string key, string value)
    {
        var status = SecItemAdd(Identity(key, KSecValueData, Data(value)), IntPtr.Zero);
        if (status == ErrSecDuplicateItem)
            status = SecItemUpdate(Identity(key), Dictionary((KSecValueData, Data(value))));
        if (status != 0) throw KeychainError(status, key);
    }

    public void Delete(string key)
    {
        var status = SecItemDelete(Identity(key));
        if (status != 0 && status != ErrSecItemNotFound) throw KeychainError(status, key);
    }

    private static InvalidOperationException KeychainError(int status, string key) =>
        new($"Could not access '{key}' in the macOS Keychain (Security status {status}).");

    /// <summary>The class/service/account identity dict, optionally with one extra entry.</summary>
    private static IntPtr Identity(string key, string extraName = "", IntPtr extraValue = default)
    {
        var entries = new (string Name, IntPtr Value)[]
        {
            (KSecClass, Str(KSecClassGenericPassword)),
            (KSecAttrService, Str(Service)),
            (KSecAttrAccount, Str(key)),
        };
        var items = extraName is null ? entries : entries.Append((extraName, extraValue)).ToArray();
        return Dictionary(items);
    }

    private static IntPtr Dictionary(params (string Name, IntPtr Value)[] items)
    {
        var keys = items.Select(i => Str(i.Name)).ToArray();
        var values = items.Select(i => i.Value).ToArray();
        var dict = CFDictionaryCreate(IntPtr.Zero, keys, values, items.Length,
            Symbol("kCFTypeDictionaryKeyCallBacks"), Symbol("kCFTypeDictionaryValueCallBacks"));
        foreach (var key in keys) CFRelease(key);
        foreach (var value in values) CFRelease(value); // kCFBooleanTrue is an immortal constant; releasing it is a no-op
        return dict;
    }

    private static IntPtr Str(string value) => CFStringCreateWithCString(IntPtr.Zero, value, KcfStringEncodingUtf8);

    private static IntPtr Data(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        return CFDataCreate(IntPtr.Zero, bytes, bytes.Length);
    }
}
