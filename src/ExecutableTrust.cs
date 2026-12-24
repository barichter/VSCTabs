using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace VSCTabs
{
    internal static class ExecutableTrust
    {
        private static readonly SecurityIdentifier LocalSystem =
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        private static readonly SecurityIdentifier Administrators =
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        private static readonly SecurityIdentifier TrustedInstaller =
            new SecurityIdentifier(
                "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464");

        private const int TrustedSignature = 0;
        private const uint NoTrustUi = 2;
        private const uint WholeChainRevocationCheck = 1;
        private const uint FileTrustSubject = 1;
        private const uint CacheOnlyUrlRetrieval = 0x00001000;
        internal const int StartupFileLockRetries = 4;
        internal const int StartupFileLockRetryMilliseconds = 250;
        private static readonly Guid VerifyV2Action =
            new Guid("00aac56b-cd44-11d0-8cc2-00c04fc295ee");

        internal static string GetCustomExecutablePathError(string path)
        {
            return GetProtectedPathError(path, "custom VS Code executable");
        }

        internal static string GetStartupExecutablePathError(string path)
        {
            string error = GetProtectedPathError(path, "VSCTabs executable");
            if (error != null) return error;
            if (!HasTrustedSignature(path))
                return "The VSCTabs executable is not signed by a locally trusted publisher.";
            return null;
        }

        internal static bool TryGetStartupIdentity(string path, out string hash, out string error)
        {
            hash = null;
            error = GetProtectedPathError(path, "VSCTabs executable", false);
            if (error != null) return false;
            try
            {
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        hash = ComputeSha256(path);
                        return true;
                    }
                    catch (IOException exception)
                    {
                        if (attempt >= StartupFileLockRetries || !IsStartupFileLock(exception))
                            throw;
                        Thread.Sleep(StartupFileLockRetryMilliseconds * (1 << attempt));
                    }
                }
            }
            catch (IOException exception)
            {
                error = IsStartupFileLock(exception)
                    ? "VSCTabs could not read the executable to verify its startup identity " +
                        "because another program is using it. Close applications using it and retry."
                    : "VSCTabs could not read the executable to verify its startup identity.";
            }
            catch (UnauthorizedAccessException)
            {
                error = "VSCTabs could not read the executable to verify its startup identity.";
            }
            catch (SecurityException)
            {
                error = "VSCTabs could not read the executable to verify its startup identity.";
            }
            catch (CryptographicException)
            {
                error = "VSCTabs could not read the executable to verify its startup identity.";
            }
            return false;
        }

        internal static bool IsStartupFileLock(IOException exception)
        {
            if (exception == null) return false;
            int code = Marshal.GetHRForException(exception) & 0xFFFF;
            return code == 32 || code == 33;
        }

        internal static string ComputeSha256(string path)
        {
            // Deny writes and replacement while hashing so approval cannot bind mixed or replaced bytes.
            using (var sha256 = SHA256.Create())
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] hash = sha256.ComputeHash(stream);
                var text = new StringBuilder(hash.Length * 2);
                foreach (byte value in hash) text.Append(value.ToString("X2"));
                return text.ToString();
            }
        }

        private static string GetProtectedPathError(string path, string description)
        {
            return GetProtectedPathError(path, description, true);
        }

        private static string GetProtectedPathError(string path, string description,
            bool requireProtected)
        {
            string normalized;
            try
            {
                if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path))
                    return "The " + description + " path is not absolute.";
                normalized = Path.GetFullPath(path);
            }
            catch (ArgumentException)
            {
                return "The " + description + " path is invalid.";
            }
            catch (NotSupportedException)
            {
                return "The " + description + " path is not supported.";
            }
            catch (SecurityException)
            {
                return "The " + description + " path could not be validated.";
            }
            catch (IOException)
            {
                return "The " + description + " path could not be resolved.";
            }

            if (IsUncPath(normalized))
                return "The " + description + " cannot be on a UNC or network path.";

            string root = Path.GetPathRoot(normalized);
            if (String.IsNullOrEmpty(root))
                return "The " + description + " has no local drive root.";
            try
            {
                var drive = new DriveInfo(root);
                if (drive.DriveType != DriveType.Fixed)
                    return "The " + description + " must be on a fixed local drive.";
            }
            catch (ArgumentException)
            {
                return "The " + description + " drive could not be validated.";
            }
            catch (IOException)
            {
                return "The " + description + " drive could not be read.";
            }
            catch (SecurityException)
            {
                return "The " + description + " drive could not be accessed.";
            }
            try
            {
                string deviceTarget;
                if (!TryGetDriveMapping(root, out deviceTarget))
                    return "The " + description + " drive mapping could not be validated.";
                if (IsDriveAliasTarget(deviceTarget))
                    return "The " + description + " cannot use a DOS-device/subst drive alias.";
            }
            catch (DllNotFoundException)
            {
                return "The " + description + " drive mapping could not be validated.";
            }
            catch (EntryPointNotFoundException)
            {
                return "The " + description + " drive mapping could not be validated.";
            }

            try
            {
                FileAttributes attributes = File.GetAttributes(normalized);
                if ((attributes & FileAttributes.Directory) != 0)
                    return "The " + description + " path does not name a file.";
                if (IsReparsePoint(attributes))
                    return "The " + description + " path is a reparse point.";

                var file = new FileInfo(normalized);
                var directories = new List<DirectoryInfo>();
                DirectoryInfo directory = file.Directory;
                while (directory != null)
                {
                    directories.Add(directory);
                    directory = directory.Parent;
                }
                directories.Reverse();
                foreach (DirectoryInfo component in directories)
                {
                    if (IsReparsePoint(component.Attributes))
                        return "The " + description + " path traverses a reparse point.";
                    if (requireProtected)
                    {
                        string aclError = GetDirectoryAclError(component);
                        if (aclError != null) return "The " + description + " location is mutable: " +
                            aclError;
                    }
                }
                if (requireProtected)
                {
                    string fileAclError = GetFileAclError(file);
                    if (fileAclError != null)
                        return "The " + description + " is mutable: " + fileAclError;
                }
            }
            catch (UnauthorizedAccessException)
            {
                return "The " + description + " path could not be accessed.";
            }
            catch (SecurityException)
            {
                return "The " + description + " security information could not be read.";
            }
            catch (IOException)
            {
                return "The " + description + " path could not be read.";
            }
            catch (ArgumentException)
            {
                return "The " + description + " path is invalid.";
            }
            catch (NotSupportedException)
            {
                return "The " + description + " path is not supported.";
            }
            catch (IdentityNotMappedException)
            {
                return "The " + description + " permissions could not be resolved.";
            }
            return null;
        }

        private static string GetDirectoryAclError(DirectoryInfo directory)
        {
            DirectorySecurity security = directory.GetAccessControl(
                AccessControlSections.Access | AccessControlSections.Owner);
            string ownerError = GetUntrustedOwnerError(security);
            if (ownerError != null) return ownerError;
            foreach (FileSystemAccessRule rule in security.GetAccessRules(
                true, true, typeof(SecurityIdentifier)))
            {
                if (AllowsUntrustedMutation(rule, true))
                    return "an unprivileged account can replace a path component.";
            }
            return null;
        }

        private static string GetFileAclError(FileInfo file)
        {
            FileSecurity security = file.GetAccessControl(
                AccessControlSections.Access | AccessControlSections.Owner);
            string ownerError = GetUntrustedOwnerError(security);
            if (ownerError != null) return ownerError;
            foreach (FileSystemAccessRule rule in security.GetAccessRules(
                true, true, typeof(SecurityIdentifier)))
            {
                if (AllowsUntrustedMutation(rule, false))
                    return "an unprivileged account can modify or replace the file.";
            }
            return null;
        }

        private static string GetUntrustedOwnerError(FileSystemSecurity security)
        {
            var owner = security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
            if (owner == null || !IsTrustedPrincipal(owner))
                return "the path is owned by an unprivileged account.";
            return null;
        }

        internal static bool AllowsUntrustedMutation(FileSystemAccessRule rule,
            bool directory)
        {
            if (rule == null || rule.AccessControlType != AccessControlType.Allow)
                return false;
            if ((rule.PropagationFlags & PropagationFlags.InheritOnly) != 0)
                return false;
            var identity = rule.IdentityReference as SecurityIdentifier;
            if (identity != null && IsTrustedPrincipal(identity)) return false;
            FileSystemRights rights = rule.FileSystemRights;
            const FileSystemRights commonMutation =
                FileSystemRights.Delete |
                FileSystemRights.ChangePermissions |
                FileSystemRights.TakeOwnership |
                FileSystemRights.DeleteSubdirectoriesAndFiles |
                FileSystemRights.WriteAttributes |
                FileSystemRights.WriteExtendedAttributes;
            if ((rights & commonMutation) != 0) return true;
            const FileSystemRights dataMutation =
                FileSystemRights.WriteData | FileSystemRights.AppendData;
            return (rights & dataMutation) != 0;
        }

        internal static bool IsUncPath(string path)
        {
            return !String.IsNullOrEmpty(path) &&
                (path.StartsWith(@"\\", StringComparison.Ordinal) ||
                path.StartsWith("//", StringComparison.Ordinal));
        }

        internal static bool IsReparsePoint(FileAttributes attributes)
        {
            return (attributes & FileAttributes.ReparsePoint) != 0;
        }

        internal static bool IsDriveAliasTarget(string deviceTarget)
        {
            return !String.IsNullOrEmpty(deviceTarget) &&
                deviceTarget.StartsWith(@"\??\", StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryGetDriveMapping(string root, out string deviceTarget)
        {
            deviceTarget = null;
            if (String.IsNullOrEmpty(root) || root.Length < 2) return false;
            string driveName = root.Substring(0, 2);
            var buffer = new StringBuilder(512);
            uint length = QueryDosDevice(driveName, buffer, (uint)buffer.Capacity);
            if (length == 0) return false;
            deviceTarget = buffer.ToString();
            return true;
        }

        private static bool IsTrustedPrincipal(SecurityIdentifier identity)
        {
            return identity != null &&
                (identity.Equals(LocalSystem) || identity.Equals(Administrators) ||
                identity.Equals(TrustedInstaller));
        }

        private static bool HasTrustedSignature(string path)
        {
            IntPtr pathPointer = IntPtr.Zero;
            IntPtr fileInfoPointer = IntPtr.Zero;
            try
            {
                pathPointer = Marshal.StringToCoTaskMemUni(path);
                var fileInfo = new WinTrustFileInfo
                {
                    StructureSize = (uint)Marshal.SizeOf(typeof(WinTrustFileInfo)),
                    FilePath = pathPointer
                };
                fileInfoPointer = Marshal.AllocHGlobal(
                    Marshal.SizeOf(typeof(WinTrustFileInfo)));
                Marshal.StructureToPtr(fileInfo, fileInfoPointer, false);
                var data = new WinTrustData
                {
                    StructureSize = (uint)Marshal.SizeOf(typeof(WinTrustData)),
                    UiChoice = NoTrustUi,
                    RevocationChecks = WholeChainRevocationCheck,
                    UnionChoice = FileTrustSubject,
                    File = fileInfoPointer,
                    ProviderFlags = CacheOnlyUrlRetrieval
                };
                Guid action = VerifyV2Action;
                return WinVerifyTrust(IntPtr.Zero, ref action, ref data) ==
                    TrustedSignature;
            }
            catch (DllNotFoundException)
            {
                return false;
            }
            catch (EntryPointNotFoundException)
            {
                return false;
            }
            catch (BadImageFormatException)
            {
                return false;
            }
            finally
            {
                if (fileInfoPointer != IntPtr.Zero) Marshal.FreeHGlobal(fileInfoPointer);
                if (pathPointer != IntPtr.Zero) Marshal.FreeCoTaskMem(pathPointer);
            }
        }

        [DllImport("wintrust.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int WinVerifyTrust(IntPtr window, ref Guid action,
            ref WinTrustData data);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint QueryDosDevice(string deviceName,
            StringBuilder targetPath, uint characterCount);

        [StructLayout(LayoutKind.Sequential)]
        private struct WinTrustFileInfo
        {
            internal uint StructureSize;
            internal IntPtr FilePath;
            internal IntPtr FileHandle;
            internal IntPtr KnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WinTrustData
        {
            internal uint StructureSize;
            internal IntPtr PolicyCallbackData;
            internal IntPtr SipClientData;
            internal uint UiChoice;
            internal uint RevocationChecks;
            internal uint UnionChoice;
            internal IntPtr File;
            internal uint StateAction;
            internal IntPtr StateData;
            internal IntPtr UrlReference;
            internal uint ProviderFlags;
            internal uint UiContext;
            internal IntPtr SignatureSettings;
        }
    }
}
