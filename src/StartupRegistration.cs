using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text;

namespace VSCTabs
{
    internal static class StartupArguments
    {
        internal const string TraySwitch = "--tray";

        internal static bool RequestsTrayMode(string[] args)
        {
            if (args == null) return false;
            foreach (string argument in args)
                if (String.Equals(argument, TraySwitch, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        internal static SingleInstanceCommand GetSingleInstanceCommand(string[] args)
        {
            return RequestsTrayMode(args)
                ? SingleInstanceCommand.None
                : SingleInstanceCommand.Show;
        }
    }

    internal interface IStartupRegistrationStore
    {
        bool TryRead(out string commandLine, out string error);
        bool TryWrite(string commandLine, out string error);
        bool TryDelete(out string error);
    }

    internal enum StartupRegistrationState
    {
        Missing,
        Current,
        Stale,
        Invalid,
        Unsafe,
        Unverified
    }

    internal sealed class StartupRegistrationReadResult
    {
        internal readonly string[] CommandLines;
        internal readonly bool ContainsInvalidValue;

        internal StartupRegistrationReadResult(string[] commandLines,
            bool containsInvalidValue)
        {
            CommandLines = commandLines ?? new string[0];
            ContainsInvalidValue = containsInvalidValue;
        }
    }

    internal interface IStartupRegistrationStateStore
    {
        bool TryReadState(out StartupRegistrationReadResult result, out string error);
    }

    internal interface IStartupRegistrationCompareStore
    {
        // A completed comparison returns true; written is false when the expected value changed.
        bool TryCompareAndWrite(string expectedCommandLine, string commandLine,
            out bool written, out string error);
    }

    internal sealed class CurrentUserStartupRegistrationStore :
        IStartupRegistrationStore, IStartupRegistrationStateStore, IStartupRegistrationCompareStore
    {
        private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "VSCTabs";
        private const string LegacyValueName = "Code Window Tabs";
        private static readonly object RegistrationWriteLock = new object();
        private readonly string keyPath;
        private readonly string valueName;
        private readonly string legacyValueName;

        internal CurrentUserStartupRegistrationStore()
            : this(KeyPath, ValueName, LegacyValueName) { }

        internal CurrentUserStartupRegistrationStore(string registryKeyPath,
            string registryValueName, string legacyRegistryValueName)
        {
            if (String.IsNullOrWhiteSpace(registryKeyPath))
                throw new ArgumentException("A startup registry key path is required.",
                    "registryKeyPath");
            if (String.IsNullOrWhiteSpace(registryValueName))
                throw new ArgumentException("A startup registry value name is required.",
                    "registryValueName");
            if (String.IsNullOrWhiteSpace(legacyRegistryValueName))
                throw new ArgumentException("A legacy startup registry value name is required.",
                    "legacyRegistryValueName");
            keyPath = registryKeyPath;
            valueName = registryValueName;
            legacyValueName = legacyRegistryValueName;
        }

        public bool TryRead(out string commandLine, out string error)
        {
            commandLine = null;
            StartupRegistrationReadResult result;
            if (!TryReadState(out result, out error)) return false;
            if (result.ContainsInvalidValue)
            {
                error = "The VSCTabs startup entry cannot be read because " +
                    "it is not a text registry value.";
                return false;
            }
            if (result.CommandLines.Length > 0)
                commandLine = result.CommandLines[0];
            return true;
        }

        public bool TryReadState(out StartupRegistrationReadResult result, out string error)
        {
            result = null;
            error = null;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath, false))
                {
                    if (key == null)
                    {
                        result = new StartupRegistrationReadResult(new string[0], false);
                        return true;
                    }
                    var commandLines = new List<string>();
                    bool containsInvalidValue = false;
                    ReadTextValue(key, valueName, commandLines, ref containsInvalidValue);
                    if (!String.Equals(valueName, legacyValueName, StringComparison.Ordinal))
                        ReadTextValue(key, legacyValueName, commandLines,
                            ref containsInvalidValue);
                    result = new StartupRegistrationReadResult(commandLines.ToArray(),
                        containsInvalidValue);
                    return true;
                }
            }
            catch (UnauthorizedAccessException)
            {
                error = "VSCTabs could not read the startup setting for the " +
                    "current Windows user because access was denied.";
            }
            catch (SecurityException)
            {
                error = "VSCTabs could not read the startup setting for the " +
                    "current Windows user because Windows rejected registry access.";
            }
            catch (IOException)
            {
                error = "VSCTabs could not read the startup setting for the " +
                    "current Windows user because of a registry I/O failure.";
            }
            return false;
        }

        private static void ReadTextValue(RegistryKey key, string name,
            List<string> commandLines, ref bool containsInvalidValue)
        {
            object value = key.GetValue(name, null,
                RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (value == null) return;
            string commandLine = value as string;
            if (commandLine == null)
                containsInvalidValue = true;
            else
                commandLines.Add(commandLine);
        }

        public bool TryWrite(string commandLine, out string error)
        {
            error = null;
            if (String.IsNullOrEmpty(commandLine))
                throw new ArgumentException("A startup command line is required.", "commandLine");
            lock (RegistrationWriteLock)
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath))
                    {
                        if (key == null)
                        {
                            error = "VSCTabs could not open the current Windows user's " +
                                "startup settings for writing.";
                            return false;
                        }
                        key.SetValue(valueName, commandLine, RegistryValueKind.String);
                        if (!String.Equals(valueName, legacyValueName,
                            StringComparison.Ordinal))
                            key.DeleteValue(legacyValueName, false);
                        return true;
                    }
                }
                catch (UnauthorizedAccessException)
                {
                    error = "VSCTabs could not enable startup for the current Windows " +
                        "user because access was denied. The setting was not marked enabled.";
                }
                catch (SecurityException)
                {
                    error = "VSCTabs could not enable startup for the current Windows " +
                        "user because Windows rejected registry access.";
                }
                catch (IOException)
                {
                    error = "VSCTabs could not enable startup for the current Windows " +
                        "user because of a registry I/O failure.";
                }
            }
            return false;
        }

        public bool TryCompareAndWrite(string expectedCommandLine, string commandLine,
            out bool written, out string error)
        {
            written = false;
            error = null;
            if (String.IsNullOrEmpty(expectedCommandLine))
                throw new ArgumentException("An expected startup command line is required.",
                    "expectedCommandLine");
            if (String.IsNullOrEmpty(commandLine))
                throw new ArgumentException("A startup command line is required.", "commandLine");
            lock (RegistrationWriteLock)
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath, true))
                    {
                        if (key == null) return true;
                        string matchName = null;
                        RegistryValueKind matchKind = RegistryValueKind.String;
                        bool invalid = false;
                        bool matches = false;
                        ReadSingleTextValue(key, valueName, expectedCommandLine,
                            ref matchName, ref matchKind, ref invalid, ref matches);
                        if (!String.Equals(valueName, legacyValueName, StringComparison.Ordinal))
                            ReadSingleTextValue(key, legacyValueName, expectedCommandLine,
                                ref matchName, ref matchKind, ref invalid, ref matches);
                        if (invalid || matchName == null || !matches) return true;
                        string otherName = String.Equals(matchName, valueName, StringComparison.Ordinal)
                            ? legacyValueName
                            : valueName;
                        if (!String.Equals(otherName, matchName, StringComparison.Ordinal) &&
                            key.GetValue(otherName, null, RegistryValueOptions.DoNotExpandEnvironmentNames)
                                != null)
                            return true;
                        object latest = key.GetValue(matchName, null,
                            RegistryValueOptions.DoNotExpandEnvironmentNames);
                        if (!(latest is string) ||
                            !String.Equals((string)latest, expectedCommandLine, StringComparison.Ordinal) ||
                            key.GetValueKind(matchName) != matchKind)
                            return true;
                        key.SetValue(matchName, commandLine, matchKind);
                        written = true;
                        return true;
                    }
                }
                catch (UnauthorizedAccessException)
                {
                    error = "VSCTabs could not update the startup verifier for the current " +
                        "Windows user because access was denied. The existing setting was left unchanged.";
                }
                catch (SecurityException)
                {
                    error = "VSCTabs could not update the startup verifier for the current " +
                        "Windows user because Windows rejected registry access.";
                }
                catch (IOException)
                {
                    error = "VSCTabs could not update the startup verifier for the current " +
                        "Windows user because of a registry I/O failure.";
                }
            }
            return false;
        }

        private static void ReadSingleTextValue(RegistryKey key, string name, string expected,
            ref string matchName, ref RegistryValueKind matchKind, ref bool invalid,
            ref bool matches)
        {
            if (invalid) return;
            object value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (value == null) return;
            if (matchName != null || !(value is string))
            {
                invalid = true;
                return;
            }
            RegistryValueKind kind = key.GetValueKind(name);
            if (kind != RegistryValueKind.String && kind != RegistryValueKind.ExpandString)
            {
                invalid = true;
                return;
            }
            matchName = name;
            matchKind = kind;
            matches = String.Equals((string)value, expected, StringComparison.Ordinal);
        }

        public bool TryDelete(out string error)
        {
            error = null;
            lock (RegistrationWriteLock)
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath, true))
                    {
                        if (key != null)
                        {
                            key.DeleteValue(valueName, false);
                            if (!String.Equals(valueName, legacyValueName,
                                StringComparison.Ordinal))
                                key.DeleteValue(legacyValueName, false);
                        }
                    }
                    return true;
                }
                catch (UnauthorizedAccessException)
                {
                    error = "VSCTabs could not disable startup for the current Windows " +
                        "user because access was denied. The existing setting may still be enabled.";
                }
                catch (SecurityException)
                {
                    error = "VSCTabs could not disable startup for the current Windows " +
                        "user because Windows rejected registry access.";
                }
                catch (IOException)
                {
                    error = "VSCTabs could not disable startup for the current Windows " +
                        "user because of a registry I/O failure.";
                }
            }
            return false;
        }
    }

    internal sealed class StartupRegistration
    {
        private readonly IStartupRegistrationStore store;
        private readonly string executablePath;
        private readonly Func<string, string> getExecutableTrustError;

        internal StartupRegistration(IStartupRegistrationStore registrationStore,
            string currentExecutablePath)
            : this(registrationStore, currentExecutablePath,
                ExecutableTrust.GetStartupExecutablePathError) { }

        internal StartupRegistration(IStartupRegistrationStore registrationStore,
            string currentExecutablePath,
            Func<string, string> executableTrustError)
        {
            if (registrationStore == null)
                throw new ArgumentNullException("registrationStore");
            if (String.IsNullOrWhiteSpace(currentExecutablePath))
                throw new ArgumentException("The current executable path is required.",
                    "currentExecutablePath");
            if (executableTrustError == null)
                throw new ArgumentNullException("executableTrustError");
            store = registrationStore;
            executablePath = currentExecutablePath;
            getExecutableTrustError = executableTrustError;
        }

        internal static string BuildCommandLine(string currentExecutablePath)
        {
            if (String.IsNullOrWhiteSpace(currentExecutablePath))
                throw new ArgumentException("The current executable path is required.",
                    "currentExecutablePath");
            return QuoteArgument(currentExecutablePath) + " " + StartupArguments.TraySwitch;
        }

        internal static string BuildVerifiedCommandLine(string currentExecutablePath, string hash)
        {
            if (String.IsNullOrWhiteSpace(currentExecutablePath))
                throw new ArgumentException("The current executable path is required.",
                    "currentExecutablePath");
            if (!VsCodeLauncher.IsValidSha256(hash))
                throw new ArgumentException("A SHA-256 executable identity is required.", "hash");
            string script = BuildVerifiedScript(currentExecutablePath, hash);
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            return GetVerifiedCommandPrefix() + encoded;
        }

        private static string GetVerifiedCommandPrefix()
        {
            string powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell",
                "v1.0", "powershell.exe");
            return QuoteArgument(powershell) + " -NoProfile -NonInteractive -WindowStyle Hidden " +
                "-EncodedCommand ";
        }

        private static string BuildVerifiedScript(string path, string hash)
        {
            return "$ErrorActionPreference='Stop';\n" +
                "$ProgressPreference='SilentlyContinue';\n" +
                "function Test-StartupFileLock($failure) {\n" +
                " $failureException=$failure.Exception;\n" +
                " while ($null -ne $failureException) {\n" +
                "  if ($failureException -is [IO.IOException]) {\n" +
                "   $code=[Runtime.InteropServices.Marshal]::GetHRForException($failureException) " +
                "-band 0xffff;\n" +
                "   if ($code -eq 32 -or $code -eq 33) { return $true };\n" +
                "  };\n" +
                "  $failureException=$failureException.InnerException;\n" +
                " };\n" +
                " return $false;\n" +
                "};\n" +
                "$changed=$false;\n" +
                "try {\n" +
                " $path='" + path.Replace("'", "''") + "';\n" +
                " $expected='" + hash.ToUpperInvariant() + "';\n" +
                " $file=[IO.FileInfo]::new($path);\n" +
                " if ($path.StartsWith('\\\\') -or " +
                "[IO.DriveInfo]::new([IO.Path]::GetPathRoot($path)).DriveType -ne " +
                "[IO.DriveType]::Fixed) { throw 'not a fixed local path' };\n" +
                " $directory=$file.Directory;\n" +
                " while ($null -ne $directory) { if (([IO.File]::GetAttributes($directory.FullName) " +
                "-band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw 'reparse path' }; " +
                "$directory=$directory.Parent };\n" +
                " if (($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) " +
                "{ throw 'reparse file' };\n" +
                " $stream=$null; $delay=" + ExecutableTrust.StartupFileLockRetryMilliseconds + ";\n" +
                " try {\n" +
                "  for ($attempt=0; ; $attempt++) {\n" +
                "   try {\n" +
                "    $stream=[IO.File]::Open($path,[IO.FileMode]::Open,[IO.FileAccess]::Read," +
                "[IO.FileShare]::Read);\n" +
                "    $sha=[Security.Cryptography.SHA256]::Create();\n" +
                "    try { $actual=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') } " +
                "finally { $sha.Dispose() };\n" +
                "    break;\n" +
                "   } catch {\n" +
                "    if ($null -ne $stream) { $stream.Dispose(); $stream=$null };\n" +
                "    if ($attempt -ge " + ExecutableTrust.StartupFileLockRetries +
                " -or !(Test-StartupFileLock $_)) { throw };\n" +
                "    [Threading.Thread]::Sleep($delay); $delay*=2;\n" +
                "   };\n" +
                "  };\n" +
                "  if ($actual -ne $expected) { $changed=$true; throw 'changed executable' };\n" +
                "  $process=Start-Process -FilePath $path -ArgumentList '--tray' -PassThru;\n" +
                "  if ($null -eq $process) { throw 'could not start' };\n" +
                " } finally { if ($null -ne $stream) { $stream.Dispose() } };\n" +
                "} catch {\n" +
                " [Console]::Error.WriteLine($_.Exception.Message);\n" +
                " Add-Type -AssemblyName System.Windows.Forms;\n" +
                " $message='VSCTabs did not start because its executable changed or could not be " +
                "verified. Open VSCTabs and choose Start with Windows again to approve this copy.';\n" +
                " if ($changed) { $message='VSCTabs did not start because its executable changed. " +
                "Open VSCTabs and choose Start with Windows again to approve this copy. " +
                "Only approve a copy you trust.' }\n" +
                " elseif (Test-StartupFileLock $_) { $message='VSCTabs did not start because its " +
                "executable is temporarily in use and could not be verified. Close applications " +
                "using it and retry, or open VSCTabs manually. Reapprove only if the executable " +
                "changed.' };\n" +
                " [void][Windows.Forms.MessageBox]::Show($message,'VSCTabs startup'," +
                "[Windows.Forms.MessageBoxButtons]::OK," +
                "[Windows.Forms.MessageBoxIcon]::Warning);\n" +
                " exit 1;\n" +
                "}";
        }

        private static string BuildLegacyVerifiedScript(string path, string hash)
        {
            return "$ErrorActionPreference='Stop';\n" +
                "try {\n" +
                " $path='" + path.Replace("'", "''") + "';\n" +
                " $expected='" + hash.ToUpperInvariant() + "';\n" +
                " $file=[IO.FileInfo]::new($path);\n" +
                " if ($path.StartsWith('\\\\') -or " +
                "[IO.DriveInfo]::new([IO.Path]::GetPathRoot($path)).DriveType -ne " +
                "[IO.DriveType]::Fixed) { throw 'not a fixed local path' };\n" +
                " $directory=$file.Directory;\n" +
                " while ($null -ne $directory) { if (([IO.File]::GetAttributes($directory.FullName) " +
                "-band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw 'reparse path' }; " +
                "$directory=$directory.Parent };\n" +
                " if (($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) " +
                "{ throw 'reparse file' };\n" +
                " $stream=[IO.File]::Open($path,[IO.FileMode]::Open,[IO.FileAccess]::Read," +
                "[IO.FileShare]::Read);\n" +
                " try { $sha=[Security.Cryptography.SHA256]::Create(); " +
                "try { $actual=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') } " +
                "finally { $sha.Dispose() }; if ($actual -ne $expected) { throw 'changed executable' }; " +
                "$process=Start-Process -FilePath $path -ArgumentList '--tray' -PassThru; " +
                "if ($null -eq $process) { throw 'could not start' } } finally { $stream.Dispose() };\n" +
                "} catch {\n" +
                " [Console]::Error.WriteLine($_.Exception.Message);\n" +
                " Add-Type -AssemblyName System.Windows.Forms;\n" +
                " [void][Windows.Forms.MessageBox]::Show('VSCTabs did not start because its executable " +
                "changed or could not be verified. Open VSCTabs and choose Start with Windows again " +
                "to approve this copy.','VSCTabs startup',[Windows.Forms.MessageBoxButtons]::OK," +
                "[Windows.Forms.MessageBoxIcon]::Warning);\n" +
                " exit 1;\n" +
                "}";
        }

        internal static string QuoteArgument(string value)
        {
            if (value == null) throw new ArgumentNullException("value");
            var quoted = new StringBuilder(value.Length + 2);
            quoted.Append('"');
            int slashes = 0;
            foreach (char character in value)
            {
                if (character == '\\')
                {
                    slashes++;
                    continue;
                }
                if (character == '"')
                {
                    quoted.Append('\\', slashes * 2 + 1);
                    quoted.Append('"');
                }
                else
                {
                    quoted.Append('\\', slashes);
                    quoted.Append(character);
                }
                slashes = 0;
            }
            quoted.Append('\\', slashes * 2);
            quoted.Append('"');
            return quoted.ToString();
        }

        internal bool TryGetEnabled(out bool? enabled, out string error)
        {
            enabled = null;
            StartupRegistrationState state;
            if (!TryGetState(out state, out error)) return false;
            enabled = state == StartupRegistrationState.Current;
            return true;
        }

        internal bool TryGetState(out StartupRegistrationState state, out string error)
        {
            state = StartupRegistrationState.Missing;
            error = null;
            StartupRegistrationReadResult result;
            if (!TryReadRegistration(out result, out error)) return false;

            if (result.ContainsInvalidValue)
                state = StartupRegistrationState.Invalid;
            else if (result.CommandLines.Length == 0)
                state = StartupRegistrationState.Missing;
            else if (result.CommandLines.Length == 1)
            {
                string command = result.CommandLines[0];
                string storedHash;
                if (String.Equals(command, BuildCommandLine(executablePath),
                    StringComparison.OrdinalIgnoreCase))
                    state = GetExecutableTrustError() == null
                        ? StartupRegistrationState.Current
                        : StartupRegistrationState.Unsafe;
                else if (TryGetVerifiedCommandHash(command, out storedHash))
                {
                    string actualHash;
                    if (!TryGetStartupIdentity(out actualHash, out error))
                    {
                        state = StartupRegistrationState.Unverified;
                        return false;
                    }
                    state = String.Equals(storedHash, actualHash, StringComparison.OrdinalIgnoreCase)
                        ? StartupRegistrationState.Current
                        : StartupRegistrationState.Stale;
                }
                else
                    state = StartupRegistrationState.Stale;
            }
            else
                state = StartupRegistrationState.Stale;
            return true;
        }

        private bool TryReadRegistration(out StartupRegistrationReadResult result, out string error)
        {
            var stateStore = store as IStartupRegistrationStateStore;
            if (stateStore != null)
                return stateStore.TryReadState(out result, out error);
            string commandLine;
            if (!store.TryRead(out commandLine, out error))
            {
                result = null;
                return false;
            }
            result = new StartupRegistrationReadResult(
                commandLine == null ? new string[0] : new[] { commandLine }, false);
            return true;
        }

        internal bool TryGetVerifiedCommandHash(string command, out string hash)
        {
            bool legacy;
            return TryGetVerifiedCommandHash(command, out hash, out legacy);
        }

        private bool TryGetVerifiedCommandHash(string command, out string hash, out bool legacy)
        {
            hash = null;
            legacy = false;
            if (String.IsNullOrEmpty(command)) return false;
            string prefix = GetVerifiedCommandPrefix();
            if (command.Length <= prefix.Length ||
                !String.Equals(command.Substring(0, prefix.Length), prefix,
                    StringComparison.OrdinalIgnoreCase))
                return false;

            string encoded = command.Substring(prefix.Length);
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(encoded);
            }
            catch (FormatException)
            {
                return false;
            }
            if (!String.Equals(Convert.ToBase64String(bytes), encoded, StringComparison.Ordinal))
                return false;
            string script = Encoding.Unicode.GetString(bytes);
            const string pathMarker = " $path='";
            const string hashMarker = "';\n $expected='";
            int pathStart = script.IndexOf(pathMarker, StringComparison.Ordinal);
            if (pathStart < 0) return false;
            pathStart += pathMarker.Length;
            int pathEnd = script.IndexOf(hashMarker, pathStart, StringComparison.Ordinal);
            if (pathEnd < 0) return false;
            string path = script.Substring(pathStart, pathEnd - pathStart).Replace("''", "'");
            if (!String.Equals(path, executablePath, StringComparison.OrdinalIgnoreCase))
                return false;
            int hashStart = pathEnd + hashMarker.Length;
            int hashEnd = script.IndexOf("';\n", hashStart, StringComparison.Ordinal);
            if (hashEnd < 0) return false;
            string storedHash = script.Substring(hashStart, hashEnd - hashStart);
            if (!VsCodeLauncher.IsValidSha256(storedHash)) return false;
            string normalizedScript = script.Substring(0, hashStart) +
                storedHash.ToUpperInvariant() + script.Substring(hashEnd);
            if (!String.Equals(normalizedScript, BuildVerifiedScript(path, storedHash),
                StringComparison.Ordinal))
            {
                if (!String.Equals(normalizedScript, BuildLegacyVerifiedScript(path, storedHash),
                    StringComparison.Ordinal))
                    return false;
                legacy = true;
            }
            hash = storedHash;
            return true;
        }

        internal bool TryUpgradeLegacyVerifiedCommand(bool manualOpen, out bool upgraded,
            out string error)
        {
            upgraded = false;
            error = null;
            if (!manualOpen) return true;
            StartupRegistrationReadResult result;
            if (!TryReadRegistration(out result, out error)) return false;
            if (result == null)
            {
                error = "VSCTabs could not read the startup setting to update its verifier.";
                return false;
            }
            if (result.ContainsInvalidValue || result.CommandLines.Length != 1) return true;
            string command = result.CommandLines[0];
            string storedHash;
            bool legacy;
            if (!TryGetVerifiedCommandHash(command, out storedHash, out legacy) || !legacy)
                return true;
            string actualHash;
            if (!TryGetStartupIdentity(out actualHash, out error)) return false;
            if (!String.Equals(storedHash, actualHash, StringComparison.OrdinalIgnoreCase))
                return true;

            var compareStore = store as IStartupRegistrationCompareStore;
            if (compareStore == null)
            {
                error = "VSCTabs could not safely update the startup verifier because the " +
                    "startup store does not support conditional writes.";
                return false;
            }
            string replacement = BuildVerifiedCommandLine(executablePath, storedHash);
            bool compared = compareStore.TryCompareAndWrite(command,
                replacement, out upgraded, out error);
            if (!compared)
            {
                if (String.IsNullOrEmpty(error))
                    error = "VSCTabs could not update the startup verifier. The existing " +
                        "setting was left unchanged.";
                return false;
            }
            if (!upgraded)
            {
                StartupRegistrationReadResult current;
                string readError;
                if (TryReadRegistration(out current, out readError) && current != null &&
                    !current.ContainsInvalidValue && current.CommandLines.Length == 1)
                {
                    string currentHash;
                    bool currentLegacy;
                    if (TryGetVerifiedCommandHash(current.CommandLines[0], out currentHash,
                        out currentLegacy) && !currentLegacy &&
                        String.Equals(currentHash, storedHash, StringComparison.OrdinalIgnoreCase))
                    {
                        error = null;
                        return true;
                    }
                }
                error = "The VSCTabs startup setting changed while its verifier was being " +
                    "updated. It was left unchanged; reopen VSCTabs to retry.";
                return false;
            }
            error = null;
            return true;
        }

        internal bool TryGetStartupIdentity(out string hash, out string error)
        {
            return ExecutableTrust.TryGetStartupIdentity(executablePath, out hash, out error);
        }

        internal bool TrySetEnabled(bool desired, out bool? enabled, out string error)
        {
            enabled = null;
            StartupRegistrationState state;
            if (!TrySetState(desired, out state, out error)) return false;
            enabled = state == StartupRegistrationState.Current;
            return true;
        }

        internal bool TrySetState(bool desired, out StartupRegistrationState state,
            out string error)
        {
            state = StartupRegistrationState.Missing;
            if (desired)
            {
                string trustError = GetExecutableTrustError();
                if (trustError != null)
                {
                    error = "Start with Windows is unavailable for this VSCTabs executable. " +
                        trustError + " Use a signed copy from a protected, local installation " +
                        "before enabling automatic startup.";
                    return false;
                }
            }
            bool success = desired
                ? store.TryWrite(BuildCommandLine(executablePath), out error)
                : store.TryDelete(out error);
            if (!success) return false;
            state = desired
                ? StartupRegistrationState.Current
                : StartupRegistrationState.Missing;
            error = null;
            return true;
        }

        internal bool TrySetVerifiedState(bool desired, out StartupRegistrationState state,
            out string error)
        {
            state = StartupRegistrationState.Missing;
            if (!desired) return TrySetState(false, out state, out error);
            string hash;
            if (!TryGetStartupIdentity(out hash, out error)) return false;
            return TrySetVerifiedState(true, hash, out state, out error);
        }

        internal bool TrySetVerifiedState(bool desired, string expectedHash,
            out StartupRegistrationState state, out string error)
        {
            state = StartupRegistrationState.Missing;
            if (!desired) return TrySetState(false, out state, out error);
            if (!VsCodeLauncher.IsValidSha256(expectedHash))
                throw new ArgumentException("A SHA-256 executable identity is required.",
                    "expectedHash");
            string hash;
            if (!TryGetStartupIdentity(out hash, out error))
            {
                state = StartupRegistrationState.Unverified;
                return false;
            }
            if (!String.Equals(expectedHash, hash, StringComparison.OrdinalIgnoreCase))
            {
                state = StartupRegistrationState.Stale;
                error = "The VSCTabs executable changed while startup approval was pending. " +
                    "Choose Start with Windows again to approve the new copy only if you trust it.";
                return false;
            }
            if (!store.TryWrite(BuildVerifiedCommandLine(executablePath, expectedHash), out error))
                return false;
            state = StartupRegistrationState.Current;
            error = null;
            return true;
        }

        internal bool TryRemove(out StartupRegistrationState state, out string error)
        {
            return TrySetState(false, out state, out error);
        }

        internal string GetExecutableTrustError()
        {
            return getExecutableTrustError(executablePath);
        }
    }
}
