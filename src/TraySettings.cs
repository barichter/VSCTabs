using Microsoft.Win32;
using System;
using System.IO;
using System.Security;

namespace VSCTabs
{
    internal interface ITraySettingsStore
    {
        bool TryRead(out bool enabled, out string error);
        bool TryWrite(bool enabled, out string error);
    }

    internal sealed class CurrentUserTraySettingsStore : ITraySettingsStore
    {
        private const string KeyPath = @"Software\VSCTabs";
        private const string ValueName = "ShowTrayIcon";

        public bool TryRead(out bool enabled, out string error)
        {
            enabled = false;
            error = null;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(KeyPath, false))
                {
                    if (key == null) return true;
                    object value = key.GetValue(ValueName, null,
                        RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (value == null) return true;
                    if (!(value is int))
                    {
                        error = "The VSCTabs tray preference cannot be read because it is " +
                            "not a numeric registry value.";
                        return false;
                    }
                    int state = (int)value;
                    if (state == 0 || state == 1)
                    {
                        enabled = state == 1;
                        return true;
                    }
                    error = "The VSCTabs tray preference contains an unsupported value.";
                    return false;
                }
            }
            catch (UnauthorizedAccessException)
            {
                error = "VSCTabs could not read the tray setting because access was denied.";
            }
            catch (SecurityException)
            {
                error = "VSCTabs could not read the tray setting because Windows rejected " +
                    "registry access.";
            }
            catch (IOException)
            {
                error = "VSCTabs could not read the tray setting because of a registry I/O " +
                    "failure.";
            }
            return false;
        }

        public bool TryWrite(bool enabled, out string error)
        {
            error = null;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    if (key == null)
                    {
                        error = "VSCTabs could not open the current user's settings for writing.";
                        return false;
                    }
                    key.SetValue(ValueName, enabled ? 1 : 0, RegistryValueKind.DWord);
                    return true;
                }
            }
            catch (UnauthorizedAccessException)
            {
                error = "VSCTabs could not save the tray setting because access was denied.";
            }
            catch (SecurityException)
            {
                error = "VSCTabs could not save the tray setting because Windows rejected " +
                    "registry access.";
            }
            catch (IOException)
            {
                error = "VSCTabs could not save the tray setting because of a registry I/O " +
                    "failure.";
            }
            return false;
        }
    }
}
