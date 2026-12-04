using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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

    internal interface IVsCodeExecutableStore
    {
        string[] Load();
        void Save(string[] paths);
    }

    internal sealed class CurrentUserVsCodeExecutableStore : IVsCodeExecutableStore
    {
        private const string KeyPath = @"Software\VSCTabs";
        private const string LegacyKeyPath = @"Software\CodeWindowTabs";
        private const string ValueName = "CustomVsCodeExecutables";

        public string[] Load()
        {
            object value = ReadValue(KeyPath);
            if (value == null) value = ReadValue(LegacyKeyPath);
            var values = value as string[];
            if (values != null) return values;
            var single = value as string;
            return single == null ? new string[0] : new[] { single };
        }

        private static object ReadValue(string keyPath)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath, false))
            {
                return key == null ? null : key.GetValue(ValueName);
            }
        }

        public void Save(string[] paths)
        {
            if (paths == null) throw new ArgumentNullException("paths");
            if (paths.Length == 0)
            {
                DeleteValue(KeyPath);
                DeleteValue(LegacyKeyPath);
                return;
            }
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
                key.SetValue(ValueName, paths, RegistryValueKind.MultiString);
            DeleteValue(LegacyKeyPath);
        }

        private static void DeleteValue(string keyPath)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath, true))
                if (key != null) key.DeleteValue(ValueName, false);
        }
    }

    internal sealed class VsCodeLauncher
    {
        private readonly IVsCodeExecutableStore store;
        private readonly Func<string, bool> fileExists;
        private readonly Func<string, bool> directoryExists;
        private readonly Func<ProcessStartInfo, bool> startProcess;
        private readonly string[] installRoots;
        private readonly List<string> customPaths = new List<string>();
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
        {
            if (store == null) throw new ArgumentNullException("store");
            if (fileExists == null) throw new ArgumentNullException("fileExists");
            if (directoryExists == null) throw new ArgumentNullException("directoryExists");
            if (startProcess == null) throw new ArgumentNullException("startProcess");
            this.store = store;
            this.fileExists = fileExists;
            this.directoryExists = directoryExists;
            this.startProcess = startProcess;
            installRoots = BuildInstallRoots(localApplicationData, programFiles, programFilesX86);
            LoadCustomPaths();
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

            var retained = new List<string>();
            bool changed = false;
            foreach (string path in customPaths)
            {
                string normalized;
                if (!TryNormalizeExecutable(path, out normalized) || knownPaths.Contains(normalized))
                {
                    changed = true;
                    continue;
                }
                knownPaths.Add(normalized);
                retained.Add(normalized);
                string name = Path.GetFileNameWithoutExtension(normalized);
                result.Add(new VsCodeEdition(VsCodeEditionKind.Custom,
                    String.IsNullOrEmpty(name) ? "Custom VS Code" : "Custom VS Code - " + name,
                    normalized));
            }
            if (changed)
            {
                customPaths.Clear();
                customPaths.AddRange(retained);
                try
                {
                    store.Save(customPaths.ToArray());
                }
                catch (Exception)
                {
                    configurationWarning =
                        "VSCTabs could not remove unavailable custom VS Code paths from your settings.";
                }
            }
            ReportConfigurationWarning();
            return result;
        }

        internal IList<string> CustomExecutablePaths()
        {
            return customPaths.ToArray();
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
            string extension = null;
            try
            {
                extension = Path.GetExtension(path);
            }
            catch (Exception)
            {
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
            if (Discover().Any(item => String.Equals(item.ExecutablePath, normalized,
                StringComparison.OrdinalIgnoreCase)))
            {
                error = "That VS Code executable is already available in the launch menu.";
                return false;
            }

            customPaths.Add(normalized);
            try
            {
                store.Save(customPaths.ToArray());
            }
            catch (Exception)
            {
                customPaths.RemoveAt(customPaths.Count - 1);
                error = "The custom executable could not be saved in your current-user settings.";
                return false;
            }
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
                catch (Exception)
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
            catch (Exception)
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
                catch (Exception)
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
            catch (Exception)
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
                catch (Exception)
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
            catch (Exception)
            {
                return;
            }
            if (knownRoots.Add(normalized)) roots.Add(normalized);
        }

        private void LoadCustomPaths()
        {
            try
            {
                string[] saved = store.Load();
                if (saved != null) customPaths.AddRange(saved.Where(path => !String.IsNullOrWhiteSpace(path)));
            }
            catch (Exception)
            {
                configurationWarning =
                    "VSCTabs could not read its custom VS Code executable settings.";
            }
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
