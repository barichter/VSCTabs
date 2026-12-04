using Microsoft.Win32;
using System;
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
    }

    internal interface IStartupRegistrationStore
    {
        bool TryRead(out string commandLine, out string error);
        bool TryWrite(string commandLine, out string error);
        bool TryDelete(out string error);
    }

    internal sealed class CurrentUserStartupRegistrationStore : IStartupRegistrationStore
    {
        private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "VSCTabs";
        private const string LegacyValueName = "Code Window Tabs";

        public bool TryRead(out string commandLine, out string error)
        {
            commandLine = null;
            error = null;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(KeyPath, false))
                {
                    if (key == null) return true;
                    object value = key.GetValue(ValueName, null,
                        RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (value == null)
                        value = key.GetValue(LegacyValueName, null,
                            RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (value == null) return true;
                    commandLine = value as string;
                    if (commandLine == null)
                    {
                        error = "The VSCTabs startup entry cannot be read because " +
                            "it is not a text registry value.";
                        return false;
                    }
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

        public bool TryWrite(string commandLine, out string error)
        {
            error = null;
            if (String.IsNullOrEmpty(commandLine))
                throw new ArgumentException("A startup command line is required.", "commandLine");
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    if (key == null)
                    {
                        error = "VSCTabs could not open the current Windows user's " +
                            "startup settings for writing.";
                        return false;
                    }
                    key.SetValue(ValueName, commandLine, RegistryValueKind.String);
                    key.DeleteValue(LegacyValueName, false);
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
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(KeyPath, true))
                {
                    if (key != null)
                    {
                        key.DeleteValue(ValueName, false);
                        key.DeleteValue(LegacyValueName, false);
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

        internal StartupRegistration(IStartupRegistrationStore registrationStore,
            string currentExecutablePath)
        {
            if (registrationStore == null)
                throw new ArgumentNullException("registrationStore");
            if (String.IsNullOrWhiteSpace(currentExecutablePath))
                throw new ArgumentException("The current executable path is required.",
                    "currentExecutablePath");
            store = registrationStore;
            executablePath = currentExecutablePath;
        }

        internal static string BuildCommandLine(string currentExecutablePath)
        {
            if (String.IsNullOrWhiteSpace(currentExecutablePath))
                throw new ArgumentException("The current executable path is required.",
                    "currentExecutablePath");
            return QuoteArgument(currentExecutablePath) + " " + StartupArguments.TraySwitch;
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
            string commandLine;
            if (!store.TryRead(out commandLine, out error)) return false;
            enabled = commandLine != null;
            error = null;
            return true;
        }

        internal bool TrySetEnabled(bool desired, out bool? enabled, out string error)
        {
            enabled = null;
            bool success = desired
                ? store.TryWrite(BuildCommandLine(executablePath), out error)
                : store.TryDelete(out error);
            if (!success) return false;
            enabled = desired;
            error = null;
            return true;
        }
    }
}
