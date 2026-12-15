using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Terminals.Security
{
    /// <summary>
    /// Generic credentials in Windows Credential Manager of current user.
    /// Values are protected by Windows (DPAPI of the user profile).
    /// </summary>
    internal static class WindowsCredentialStore
    {
        private const int CRED_TYPE_GENERIC = 1;
        private const int CRED_PERSIST_LOCAL_MACHINE = 2;
        private const int ERROR_NOT_FOUND = 1168;

        /// <summary>
        /// Maximum size of the generic credential secret in bytes.
        /// </summary>
        private const int CRED_MAX_CREDENTIAL_BLOB_SIZE = 5 * 512;

        /// <summary>
        /// Returns stored secret or null, if there is no credential with the target name.
        /// </summary>
        internal static string Read(string targetName)
        {
            IntPtr credentialPointer;
            if (!NativeMethods.CredRead(targetName, CRED_TYPE_GENERIC, 0, out credentialPointer))
            {
                int error = Marshal.GetLastWin32Error();
                if (error == ERROR_NOT_FOUND)
                    return null;

                throw new Win32Exception(error);
            }

            try
            {
                var credential = (NativeMethods.CREDENTIAL)Marshal.PtrToStructure(credentialPointer, typeof(NativeMethods.CREDENTIAL));
                if (credential.CredentialBlob == IntPtr.Zero || credential.CredentialBlobSize == 0)
                    return string.Empty;

                var secret = new byte[credential.CredentialBlobSize];
                Marshal.Copy(credential.CredentialBlob, secret, 0, secret.Length);
                try
                {
                    return Encoding.Unicode.GetString(secret);
                }
                finally
                {
                    Array.Clear(secret, 0, secret.Length);
                }
            }
            finally
            {
                NativeMethods.CredFree(credentialPointer);
            }
        }

        internal static void Write(string targetName, string userName, string secret)
        {
            byte[] secretBytes = Encoding.Unicode.GetBytes(secret ?? string.Empty);
            if (secretBytes.Length > CRED_MAX_CREDENTIAL_BLOB_SIZE)
                throw new ArgumentException("The secret is too long to be stored in Windows Credential Manager.", nameof(secret));

            IntPtr blob = Marshal.AllocHGlobal(Math.Max(secretBytes.Length, 1));
            try
            {
                Marshal.Copy(secretBytes, 0, blob, secretBytes.Length);
                var credential = new NativeMethods.CREDENTIAL
                {
                    Type = CRED_TYPE_GENERIC,
                    TargetName = targetName,
                    UserName = userName,
                    CredentialBlob = blob,
                    CredentialBlobSize = secretBytes.Length,
                    Persist = CRED_PERSIST_LOCAL_MACHINE
                };

                if (!NativeMethods.CredWrite(ref credential, 0))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally
            {
                // clear the unmanaged copy of the secret
                Marshal.Copy(new byte[secretBytes.Length], 0, blob, secretBytes.Length);
                Marshal.FreeHGlobal(blob);
                Array.Clear(secretBytes, 0, secretBytes.Length);
            }
        }

        /// <summary>
        /// Removes the credential, returns false, if it didn't exist.
        /// </summary>
        internal static bool Delete(string targetName)
        {
            if (NativeMethods.CredDelete(targetName, CRED_TYPE_GENERIC, 0))
                return true;

            int error = Marshal.GetLastWin32Error();
            if (error == ERROR_NOT_FOUND)
                return false;

            throw new Win32Exception(error);
        }

        private static class NativeMethods
        {
            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            internal struct CREDENTIAL
            {
                public int Flags;
                public int Type;
                public string TargetName;
                public string Comment;
                public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
                public int CredentialBlobSize;
                public IntPtr CredentialBlob;
                public int Persist;
                public int AttributeCount;
                public IntPtr Attributes;
                public string TargetAlias;
                public string UserName;
            }

            [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
            internal static extern bool CredRead(string target, int type, int reservedFlag, out IntPtr credential);

            [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
            internal static extern bool CredWrite(ref CREDENTIAL credential, int flags);

            [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
            internal static extern bool CredDelete(string target, int type, int flags);

            [DllImport("advapi32.dll")]
            internal static extern void CredFree(IntPtr buffer);
        }
    }
}
