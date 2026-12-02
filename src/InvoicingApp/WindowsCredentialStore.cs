using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using InvoicingApp.Core;

namespace InvoicingApp;

/// <summary>solidtime credential storage via Windows Credential Manager (advapi32, generic credentials).</summary>
public sealed class WindowsCredentialStore : ISecretStore
{
    private const int CredTypeGeneric = 1;
    private const int CredPersistLocalMachine = 2;
    private const int ErrorNotFound = 1168;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDENTIAL
    {
        public int Flags;
        public int Type;
        public IntPtr TargetName;
        public IntPtr Comment;
        public FILETIME LastWritten;
        public int CredentialBlobSize;
        public IntPtr CredentialBlob;
        public int Persist;
        public int AttributeCount;
        public IntPtr Attributes;
        public IntPtr TargetAlias;
        public IntPtr UserName;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredReadW(string target, int type, int reservedFlag, out IntPtr credentialPtr);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWriteW(ref CREDENTIAL credential, int flags);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDeleteW(string target, int type, int reservedFlag);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);

    public string? Get(string key)
    {
        if (!CredReadW(key, CredTypeGeneric, 0, out var ptr))
            return null; // absent (or unreadable) — both mean "no secret available"
        try
        {
            var credential = Marshal.PtrToStructure<CREDENTIAL>(ptr);
            return credential.CredentialBlobSize > 0
                ? Marshal.PtrToStringUni(credential.CredentialBlob, credential.CredentialBlobSize / 2)
                : null;
        }
        finally
        {
            CredFree(ptr);
        }
    }

    public void Set(string key, string value)
    {
        var blob = Marshal.StringToHGlobalUni(value);
        var target = Marshal.StringToHGlobalUni(key);
        try
        {
            var credential = new CREDENTIAL
            {
                Type = CredTypeGeneric,
                TargetName = target,
                CredentialBlobSize = checked(value.Length * 2),
                CredentialBlob = blob,
                Persist = CredPersistLocalMachine,
                UserName = target, // shown in Credential Manager; the key doubles as the label
            };
            if (!CredWriteW(ref credential, 0))
                throw new InvalidOperationException(
                    $"Could not save '{key}' to Windows Credential Manager ({new Win32Exception().Message}).");
        }
        finally
        {
            Marshal.FreeHGlobal(target);
            Marshal.FreeHGlobal(blob);
        }
    }

    public void Delete(string key)
    {
        if (!CredDeleteW(key, CredTypeGeneric, 0) && Marshal.GetLastWin32Error() != ErrorNotFound)
            throw new InvalidOperationException(
                $"Could not delete '{key}' from Windows Credential Manager ({new Win32Exception().Message}).");
    }
}
