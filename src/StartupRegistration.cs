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
        Unsafe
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

    internal sealed class CurrentUserStartupRegistrationStore :
        IStartupRegistrationStore, IStartupRegistrationStateStore
    {
        private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "VSCTabs";
        private const string LegacyValueName = "Code Window Tabs";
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
            return false;
        }

        public bool TryDelete(out string error)
        {
            error = null;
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
            string powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell",
                "v1.0", "powershell.exe");
            string script = BuildVerifiedScript(currentExecutablePath, hash);
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            return QuoteArgument(powershell) + " -NoProfile -NonInteractive -WindowStyle Hidden " +
                "-EncodedCommand " + encoded;
        }

        private static string BuildVerifiedScript(string path, string hash)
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
            var stateStore = store as IStartupRegistrationStateStore;
            StartupRegistrationReadResult result;
            if (stateStore != null)
            {
                if (!stateStore.TryReadState(out result, out error)) return false;
            }
            else
            {
                string commandLine;
                if (!store.TryRead(out commandLine, out error)) return false;
                result = new StartupRegistrationReadResult(
                    commandLine == null ? new string[0] : new[] { commandLine }, false);
            }

            if (result.ContainsInvalidValue)
                state = StartupRegistrationState.Invalid;
            else if (result.CommandLines.Length == 0)
                state = StartupRegistrationState.Missing;
            else if (result.CommandLines.Length == 1 &&
                String.Equals(result.CommandLines[0], BuildCommandLine(executablePath),
                    StringComparison.OrdinalIgnoreCase))
                state = GetExecutableTrustError() == null
                    ? StartupRegistrationState.Current
                    : StartupRegistrationState.Unsafe;
            else if (result.CommandLines.Length == 1 && IsCurrentVerifiedCommand(result.CommandLines[0]))
                state = StartupRegistrationState.Current;
            else
                state = StartupRegistrationState.Stale;
            error = null;
            return true;
        }

        private bool IsCurrentVerifiedCommand(string command)
        {
            string hash, error;
            return TryGetStartupIdentity(out hash, out error) &&
                String.Equals(command, BuildVerifiedCommandLine(executablePath, hash),
                    StringComparison.OrdinalIgnoreCase);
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
            if (!store.TryWrite(BuildVerifiedCommandLine(executablePath, hash), out error))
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
