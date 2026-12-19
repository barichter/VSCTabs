using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Cryptography;
using System.Text;

namespace VSCTabs
{
    internal enum VsCodeEditionKind
    {
        Stable,
        Insiders,
        Custom
    }

    internal sealed class VsCodeEdition
    {
        internal readonly VsCodeEditionKind Kind;
        internal readonly string DisplayName;
        internal readonly string ExecutablePath;

        internal VsCodeEdition(VsCodeEditionKind kind, string displayName, string executablePath)
        {
            Kind = kind;
            DisplayName = displayName;
            ExecutablePath = executablePath;
        }
    }

    internal sealed class VsCodeExecutableSetting
    {
        internal readonly string Path;
        internal readonly string Sha256;

        internal VsCodeExecutableSetting(string path, string sha256)
        {
            Path = path;
            Sha256 = sha256;
        }
    }

    internal interface IVsCodeExecutableStore
    {
        string[] Load();
        void Save(string[] paths);
    }

    internal interface IVsCodeExecutableIdentityStore
    {
        VsCodeExecutableSetting[] LoadWithIdentities();
        void SaveWithIdentities(VsCodeExecutableSetting[] settings);
    }

    internal sealed class CurrentUserVsCodeExecutableStore :
        IVsCodeExecutableStore, IVsCodeExecutableIdentityStore
    {
        private const string KeyPath = @"Software\VSCTabs";
        private const string LegacyKeyPath = @"Software\CodeWindowTabs";
        private const string ValueName = "CustomVsCodeExecutables";
        private const string IdentityValueName = "CustomVsCodeExecutableIdentities";
        private readonly string keyPath;
        private readonly string legacyKeyPath;

        internal CurrentUserVsCodeExecutableStore()
            : this(KeyPath, LegacyKeyPath) { }

        internal CurrentUserVsCodeExecutableStore(string registryKeyPath,
            string legacyRegistryKeyPath)
        {
            if (String.IsNullOrWhiteSpace(registryKeyPath))
                throw new ArgumentException("A registry key path is required.",
                    "registryKeyPath");
            if (String.IsNullOrWhiteSpace(legacyRegistryKeyPath))
                throw new ArgumentException("A legacy registry key path is required.",
                    "legacyRegistryKeyPath");
            keyPath = registryKeyPath;
            legacyKeyPath = legacyRegistryKeyPath;
        }

        public string[] Load()
        {
            return LoadWithIdentities().Select(setting => setting.Path).ToArray();
        }

        public VsCodeExecutableSetting[] LoadWithIdentities()
        {
            string selectedKeyPath = keyPath;
            object pathValue = ReadValue(selectedKeyPath, ValueName);
            if (pathValue == null)
            {
                selectedKeyPath = legacyKeyPath;
                pathValue = ReadValue(selectedKeyPath, ValueName);
            }
            string[] paths = ToStrings(pathValue);
            if (paths.Length == 0) return new VsCodeExecutableSetting[0];

            var identities = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string encoded in ToStrings(ReadValue(selectedKeyPath,
                IdentityValueName)))
            {
                int separator = String.IsNullOrEmpty(encoded) ? -1 : encoded.LastIndexOf('\t');
                if (separator <= 0 || separator == encoded.Length - 1) continue;
                string path = encoded.Substring(0, separator);
                string identity = encoded.Substring(separator + 1);
                if (VsCodeLauncher.IsValidSha256(identity)) identities[path] = identity;
            }

            return paths.Select(delegate(string path)
            {
                string identity;
                identities.TryGetValue(path, out identity);
                return new VsCodeExecutableSetting(path, identity);
            }).ToArray();
        }

        private static object ReadValue(string keyPath, string valueName)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath, false))
            {
                return key == null ? null : key.GetValue(valueName);
            }
        }

        private static string[] ToStrings(object value)
        {
            var values = value as string[];
            if (values != null) return values;
            var single = value as string;
            return single == null ? new string[0] : new[] { single };
        }

        public void Save(string[] paths)
        {
            if (paths == null) throw new ArgumentNullException("paths");
            SaveWithIdentities(paths.Select(path =>
                new VsCodeExecutableSetting(path, null)).ToArray());
        }

        public void SaveWithIdentities(VsCodeExecutableSetting[] settings)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            if (settings.Length == 0)
            {
                DeleteValue(keyPath, ValueName);
                DeleteValue(keyPath, IdentityValueName);
                DeleteValue(legacyKeyPath, ValueName);
                DeleteValue(legacyKeyPath, IdentityValueName);
                return;
            }

            string[] paths = settings.Select(setting => setting.Path).ToArray();
            string[] identities = settings
                .Where(setting => VsCodeLauncher.IsValidSha256(setting.Sha256))
                .Select(setting => setting.Path + "\t" + setting.Sha256)
                .ToArray();
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath))
            {
                key.SetValue(ValueName, paths, RegistryValueKind.MultiString);
                if (identities.Length == 0)
                    key.DeleteValue(IdentityValueName, false);
                else
                    key.SetValue(IdentityValueName, identities, RegistryValueKind.MultiString);
            }
            DeleteValue(legacyKeyPath, ValueName);
            DeleteValue(legacyKeyPath, IdentityValueName);
        }

        private static void DeleteValue(string keyPath, string valueName)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath, true))
                if (key != null) key.DeleteValue(valueName, false);
        }
    }

    internal sealed class VsCodeLauncher
    {
        private readonly IVsCodeExecutableStore store;
        private readonly Func<string, bool> fileExists;
        private readonly Func<string, bool> directoryExists;
        private readonly Func<ProcessStartInfo, bool> startProcess;
        private readonly Func<string, string> readExecutableIdentity;
        private readonly Func<string, string> getExecutablePathError;
        private readonly string[] installRoots;
        private readonly List<VsCodeExecutableSetting> customExecutables =
            new List<VsCodeExecutableSetting>();
        private string configurationWarning;
        private string lastReportedWarning;
        internal Action<string> Warning { get; set; }

        internal VsCodeLauncher(IVsCodeExecutableStore store,
            Func<string, bool> fileExists,
            Func<string, bool> directoryExists,
            Func<ProcessStartInfo, bool> startProcess,
            string localApplicationData,
            string programFiles,
            string programFilesX86)
            : this(store, fileExists, directoryExists, startProcess,
                localApplicationData, programFiles, programFilesX86,
                ComputeExecutableIdentity) { }

        internal VsCodeLauncher(IVsCodeExecutableStore store,
            Func<string, bool> fileExists,
            Func<string, bool> directoryExists,
            Func<ProcessStartInfo, bool> startProcess,
            string localApplicationData,
            string programFiles,
            string programFilesX86,
            Func<string, string> executableIdentityReader)
            : this(store, fileExists, directoryExists, startProcess,
                localApplicationData, programFiles, programFilesX86,
                executableIdentityReader, ExecutableTrust.GetCustomExecutablePathError) { }

        internal VsCodeLauncher(IVsCodeExecutableStore store,
            Func<string, bool> fileExists,
            Func<string, bool> directoryExists,
            Func<ProcessStartInfo, bool> startProcess,
            string localApplicationData,
            string programFiles,
            string programFilesX86,
            Func<string, string> executableIdentityReader,
            Func<string, string> executablePathTrustError)
        {
            if (store == null) throw new ArgumentNullException("store");
            if (fileExists == null) throw new ArgumentNullException("fileExists");
            if (directoryExists == null) throw new ArgumentNullException("directoryExists");
            if (startProcess == null) throw new ArgumentNullException("startProcess");
            if (executableIdentityReader == null)
                throw new ArgumentNullException("executableIdentityReader");
            if (executablePathTrustError == null)
                throw new ArgumentNullException("executablePathTrustError");
            this.store = store;
            this.fileExists = fileExists;
            this.directoryExists = directoryExists;
            this.startProcess = startProcess;
            readExecutableIdentity = executableIdentityReader;
            getExecutablePathError = executablePathTrustError;
            installRoots = BuildInstallRoots(localApplicationData, programFiles, programFilesX86);
            LoadCustomExecutables();
        }

        internal static VsCodeLauncher CreateDefault()
        {
            return new VsCodeLauncher(
                new CurrentUserVsCodeExecutableStore(),
                File.Exists,
                Directory.Exists,
                StartProcess,
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetEnvironmentVariable("ProgramFiles"),
                Environment.GetEnvironmentVariable("ProgramFiles(x86)"));
        }

        internal List<VsCodeEdition> Discover()
        {
            var result = new List<VsCodeEdition>();
            var knownPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AddInstallations(result, knownPaths, VsCodeEditionKind.Stable,
                "Visual Studio Code", Path.Combine("Microsoft VS Code", "Code.exe"));
            AddInstallations(result, knownPaths, VsCodeEditionKind.Insiders,
                "Visual Studio Code Insiders",
                Path.Combine("Microsoft VS Code Insiders", "Code - Insiders.exe"));

            var retained = new List<VsCodeExecutableSetting>();
            bool changed = false;
            foreach (VsCodeExecutableSetting setting in customExecutables)
            {
                string normalized;
                if (!TryNormalizeExecutable(setting.Path, out normalized) ||
                    knownPaths.Contains(normalized))
                {
                    changed = true;
                    continue;
                }
                knownPaths.Add(normalized);
                var retainedSetting = String.Equals(setting.Path, normalized,
                    StringComparison.OrdinalIgnoreCase)
                    ? setting
                    : new VsCodeExecutableSetting(normalized, setting.Sha256);
                if (!String.Equals(setting.Path, normalized, StringComparison.Ordinal))
                    changed = true;
                retained.Add(retainedSetting);
                string name = Path.GetFileNameWithoutExtension(normalized);
                result.Add(new VsCodeEdition(VsCodeEditionKind.Custom,
                    String.IsNullOrEmpty(name) ? "Custom VS Code" : "Custom VS Code - " + name,
                    normalized));
            }
            if (changed)
            {
                VsCodeExecutableSetting[] previous = customExecutables.ToArray();
                customExecutables.Clear();
                customExecutables.AddRange(retained);
                try
                {
                    SaveCustomExecutables();
                }
                catch (IOException)
                {
                    RestoreCustomExecutables(previous);
                    configurationWarning =
                        "VSCTabs could not remove unavailable custom VS Code paths from your settings.";
                }
                catch (UnauthorizedAccessException)
                {
                    RestoreCustomExecutables(previous);
                    configurationWarning =
                        "VSCTabs could not remove unavailable custom VS Code paths from your settings.";
                }
                catch (SecurityException)
                {
                    RestoreCustomExecutables(previous);
                    configurationWarning =
                        "VSCTabs could not remove unavailable custom VS Code paths from your settings.";
                }
                catch (ArgumentException)
                {
                    RestoreCustomExecutables(previous);
                    configurationWarning =
                        "VSCTabs could not remove unavailable custom VS Code paths from your settings.";
                }
            }
            if (retained.Any(setting => !IsValidSha256(setting.Sha256)))
                configurationWarning =
                    "A custom VS Code executable setting needs to be selected again " +
                    "before it can be launched.";
            ReportConfigurationWarning();
            return result;
        }

        internal IList<string> CustomExecutablePaths()
        {
            return customExecutables.Select(setting => setting.Path).ToArray();
        }

        internal bool TryAddCustom(string path, out VsCodeEdition edition, out string error)
        {
            edition = null;
            error = null;
            string normalized;
            if (String.IsNullOrWhiteSpace(path))
            {
                error = "Choose a VS Code executable.";
                return false;
            }
            string extension;
            try
            {
                extension = Path.GetExtension(path);
            }
            catch (ArgumentException)
            {
                extension = null;
            }
            catch (NotSupportedException)
            {
                extension = null;
            }
            catch (SecurityException)
            {
                extension = null;
            }
            if (!String.Equals(extension, ".exe", StringComparison.OrdinalIgnoreCase))
            {
                error = "Choose a Windows executable ending in .exe.";
                return false;
            }
            if (!TryNormalizeExecutable(path, out normalized))
            {
                error = "The selected executable does not exist or cannot be accessed. Choose another .exe file.";
                return false;
            }
            string pathError = getExecutablePathError(normalized);
            if (pathError != null)
            {
                error = "The selected custom VS Code executable is not in a trusted, " +
                    "protected local location. " + pathError;
                return false;
            }
            List<VsCodeEdition> editions = Discover();
            if (editions.Any(item => item.Kind != VsCodeEditionKind.Custom &&
                String.Equals(item.ExecutablePath, normalized,
                    StringComparison.OrdinalIgnoreCase)))
            {
                error = "That VS Code executable is already available in the launch menu.";
                return false;
            }

            string identity;
            if (!TryReadExecutableIdentity(normalized, out identity, out error)) return false;

            VsCodeExecutableSetting[] previous = customExecutables.ToArray();
            int existingIndex = customExecutables.FindIndex(setting =>
                String.Equals(setting.Path, normalized, StringComparison.OrdinalIgnoreCase));
            var selected = new VsCodeExecutableSetting(normalized, identity);
            if (existingIndex < 0)
                customExecutables.Add(selected);
            else
                customExecutables[existingIndex] = selected;
            try
            {
                SaveCustomExecutables();
            }
            catch (IOException)
            {
                RestoreCustomExecutables(previous);
                error = "The custom executable could not be saved in your current-user settings.";
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                RestoreCustomExecutables(previous);
                error = "The custom executable could not be saved in your current-user settings.";
                return false;
            }
            catch (SecurityException)
            {
                RestoreCustomExecutables(previous);
                error = "The custom executable could not be saved in your current-user settings.";
                return false;
            }
            catch (ArgumentException)
            {
                RestoreCustomExecutables(previous);
                error = "The custom executable could not be saved in your current-user settings.";
                return false;
            }
            configurationWarning = null;
            lastReportedWarning = null;
            string name = Path.GetFileNameWithoutExtension(normalized);
            edition = new VsCodeEdition(VsCodeEditionKind.Custom,
                String.IsNullOrEmpty(name) ? "Custom VS Code" : "Custom VS Code - " + name,
                normalized);
            return true;
        }

        internal bool TryLaunchNewWindow(VsCodeEdition edition, out string error)
        {
            return TryLaunch(edition, null, out error);
        }

        internal bool TryLaunchFolder(VsCodeEdition edition, string folder, out string error)
        {
            bool exists = false;
            if (!String.IsNullOrWhiteSpace(folder))
            {
                try
                {
                    exists = directoryExists(folder);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
                catch (SecurityException)
                {
                }
                catch (ArgumentException)
                {
                }
                catch (NotSupportedException)
                {
                }
            }
            if (!exists)
            {
                error = "The selected folder does not exist or cannot be accessed.";
                return false;
            }
            return TryLaunch(edition, folder, out error);
        }

        internal static string BuildArguments(string folder)
        {
            return String.IsNullOrEmpty(folder) ? "--new-window" :
                "--new-window " + QuoteArgument(folder);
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

        private bool TryLaunch(VsCodeEdition edition, string folder, out string error)
        {
            error = null;
            string executable;
            if (edition == null || !TryNormalizeExecutable(edition.ExecutablePath, out executable))
            {
                error = "That VS Code executable is missing or no longer valid. Choose it again.";
                return false;
            }
            if (edition.Kind == VsCodeEditionKind.Custom)
            {
                string pathError = getExecutablePathError(executable);
                if (pathError != null)
                {
                    error = "VSCTabs will not launch this custom VS Code executable from " +
                        "an untrusted or mutable path. " + pathError;
                    return false;
                }
                VsCodeExecutableSetting configured = customExecutables.FirstOrDefault(
                    setting => String.Equals(setting.Path, executable,
                        StringComparison.OrdinalIgnoreCase));
                if (configured == null || !IsValidSha256(configured.Sha256))
                {
                    error = "This custom VS Code executable has not been identity-verified. " +
                        "Choose it again with Choose custom VS Code executable... before launching.";
                    return false;
                }
                string currentIdentity;
                if (!TryReadExecutableIdentity(executable, out currentIdentity, out error))
                    return false;
                if (!String.Equals(currentIdentity, configured.Sha256,
                    StringComparison.OrdinalIgnoreCase))
                {
                    error = "The custom VS Code executable has changed since it was selected. " +
                        "Choose it again with Choose custom VS Code executable... before launching.";
                    return false;
                }
            }
            var start = new ProcessStartInfo
            {
                FileName = executable,
                Arguments = BuildArguments(folder),
                UseShellExecute = false
            };
            try
            {
                if (startProcess(start)) return true;
            }
            catch (Win32Exception)
            {
            }
            catch (InvalidOperationException)
            {
            }
            error = "Windows could not start " + edition.DisplayName +
                ". Check that the executable is still available and permitted to run.";
            return false;
        }

        private void AddInstallations(List<VsCodeEdition> result, HashSet<string> knownPaths,
            VsCodeEditionKind kind, string displayName, string relativePath)
        {
            foreach (string root in installRoots)
            {
                if (String.IsNullOrWhiteSpace(root)) continue;
                string path;
                try
                {
                    path = Path.GetFullPath(Path.Combine(root, relativePath));
                }
                catch (ArgumentException)
                {
                    continue;
                }
                catch (NotSupportedException)
                {
                    continue;
                }
                catch (IOException)
                {
                    continue;
                }
                catch (SecurityException)
                {
                    continue;
                }
                if (!fileExists(path) || !knownPaths.Add(path)) continue;
                result.Add(new VsCodeEdition(kind, displayName, path));
                return;
            }
        }

        private bool TryNormalizeExecutable(string path, out string normalized)
        {
            normalized = null;
            if (String.IsNullOrWhiteSpace(path)) return false;
            try
            {
                if (!String.Equals(Path.GetExtension(path), ".exe",
                    StringComparison.OrdinalIgnoreCase)) return false;
                normalized = Path.GetFullPath(path);
                return fileExists(normalized);
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (NotSupportedException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
            catch (SecurityException)
            {
                return false;
            }
        }

        private static string[] BuildInstallRoots(string localApplicationData,
            string programFiles, string programFilesX86)
        {
            var roots = new List<string>();
            var knownRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!String.IsNullOrWhiteSpace(localApplicationData))
            {
                try
                {
                    AddInstallRoot(roots, knownRoots,
                        Path.Combine(localApplicationData, "Programs"));
                }
                catch (ArgumentException)
                {
                }
                catch (NotSupportedException)
                {
                }
                catch (IOException)
                {
                }
            }
            AddInstallRoot(roots, knownRoots, localApplicationData);
            AddInstallRoot(roots, knownRoots, programFiles);
            AddInstallRoot(roots, knownRoots, programFilesX86);
            return roots.ToArray();
        }

        private static void AddInstallRoot(List<string> roots, HashSet<string> knownRoots,
            string root)
        {
            if (String.IsNullOrWhiteSpace(root)) return;
            string normalized;
            try
            {
                normalized = Path.GetFullPath(root);
                string pathRoot = Path.GetPathRoot(normalized);
                if (!String.Equals(normalized, pathRoot, StringComparison.OrdinalIgnoreCase))
                    normalized = normalized.TrimEnd(Path.DirectorySeparatorChar,
                        Path.AltDirectorySeparatorChar);
            }
            catch (ArgumentException)
            {
                return;
            }
            catch (NotSupportedException)
            {
                return;
            }
            catch (IOException)
            {
                return;
            }
            catch (SecurityException)
            {
                return;
            }
            if (knownRoots.Add(normalized)) roots.Add(normalized);
        }

        private void LoadCustomExecutables()
        {
            try
            {
                var identityStore = store as IVsCodeExecutableIdentityStore;
                VsCodeExecutableSetting[] saved;
                if (identityStore == null)
                {
                    string[] paths = store.Load();
                    saved = paths == null
                        ? null
                        : paths.Select(path =>
                            new VsCodeExecutableSetting(path, null)).ToArray();
                }
                else
                {
                    saved = identityStore.LoadWithIdentities();
                }
                if (saved == null) return;
                customExecutables.AddRange(saved.Where(setting =>
                    setting != null && !String.IsNullOrWhiteSpace(setting.Path)));
            }
            catch (IOException)
            {
                configurationWarning =
                    "VSCTabs could not read its custom VS Code executable settings.";
            }
            catch (UnauthorizedAccessException)
            {
                configurationWarning =
                    "VSCTabs could not read its custom VS Code executable settings.";
            }
            catch (SecurityException)
            {
                configurationWarning =
                    "VSCTabs could not read its custom VS Code executable settings.";
            }
            catch (ArgumentException)
            {
                configurationWarning =
                    "VSCTabs could not read its custom VS Code executable settings.";
            }
        }

        private void SaveCustomExecutables()
        {
            var identityStore = store as IVsCodeExecutableIdentityStore;
            if (identityStore == null)
                store.Save(customExecutables.Select(setting => setting.Path).ToArray());
            else
                identityStore.SaveWithIdentities(customExecutables.ToArray());
        }

        private bool TryReadExecutableIdentity(string path, out string identity, out string error)
        {
            identity = null;
            error = null;
            try
            {
                identity = readExecutableIdentity(path);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (SecurityException)
            {
            }
            catch (CryptographicException)
            {
            }
            catch (ArgumentException)
            {
            }
            catch (NotSupportedException)
            {
            }
            if (IsValidSha256(identity)) return true;
            error = "VSCTabs could not verify the selected VS Code executable's file identity. " +
                "Choose it again, or select another accessible executable.";
            identity = null;
            return false;
        }

        private void RestoreCustomExecutables(VsCodeExecutableSetting[] previous)
        {
            customExecutables.Clear();
            customExecutables.AddRange(previous);
        }

        internal static bool IsValidSha256(string value)
        {
            if (String.IsNullOrEmpty(value) || value.Length != 64) return false;
            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                if (character < '0' || character > '9')
                    if (character < 'A' || character > 'F')
                        if (character < 'a' || character > 'f')
                            return false;
            }
            return true;
        }

        private static string ComputeExecutableIdentity(string path)
        {
            return ExecutableTrust.ComputeSha256(path);
        }

        private void ReportConfigurationWarning()
        {
            if (configurationWarning == null || configurationWarning == lastReportedWarning) return;
            lastReportedWarning = configurationWarning;
            if (Warning != null) Warning(configurationWarning);
        }

        private static bool StartProcess(ProcessStartInfo start)
        {
            using (Process process = Process.Start(start))
                return process != null;
        }
    }
}
