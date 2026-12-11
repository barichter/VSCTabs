using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace VSCTabs
{
    internal static class InteractionTests
    {
        private static int failures;

        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length > 0 &&
                args[0] == "--registry-persistence-probe")
                return RunRegistryPersistenceProbe(args);
            if (args != null && args.Length > 0 &&
                args[0] == "--single-instance-probe")
                return RunSingleInstanceProbe(args);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Run("drag gesture threshold, cancellation, and source exclusion", TestDragGesture);
            Run("tab release preserves active selection, exclusion, and failure warnings", TestTabRelease);
            Run("right-click tab menu releases the captured project", TestTabMenuRelease);
            Run("VS Code discovery, custom storage, arguments, and launch failures", TestVsCodeLauncher);
            Run("tray launch detection and current-user startup registration", TestStartupRegistration);
            Run("current-user tray and startup settings survive a fresh process",
                TestNativeTrayPersistence);
            Run("single-instance arguments classify normal and startup-tray launches",
                TestSingleInstanceCommandClassification);
            Run("single-instance commands dispatch to the same-process tab strip",
                TestSingleInstanceCommandDispatch);
            Run("Program.Run distinguishes primary, normal duplicate, and --tray launches",
                TestSingleInstanceApplicationSemantics);
            Run("duplicate launch restores the primary while --tray leaves it unchanged",
                TestSingleInstanceLifecycle);
            Run("single-instance failures stay duplicate, clean, and recoverable",
                TestSingleInstanceFailureBehavior);
            Run("tray icon is opt-in and the Settings switch persists", TestTrayIconPreference);
            Run("tray menu shows the current version before Exit", TestTrayMenuVersion);
            Run("tray commands retain state and distinguish release-all from exit",
                TestTrayOperation);
            Run("window transitions retry, foreground settles, and failed focus rolls back", TestAtomicTabSwitch);
            Run("async placement matching compares state, geometry, and restore flags",
                TestPlacementMatching);
            Run("owned DWM transition leases handle nesting, release, and async placement",
                TestTransitionSuppression);
            Run("normal, maximized, and minimized windows restore before project selection",
                TestRestoreTransitions);
            Run("tab reorder target calculation, identity, and cancellation", TestTabReorder);
            Run("DPI layout transitions preserve tab identity, order, and hit targets",
                TestDpiLayoutTransition);
            Run("ToolStrip item and captured mouse routes drive tab reorder", TestTabDragEventRouting);
            Run("group menu Help item opens the built-in end-user popup", TestHelpMenu);
            Run("Help starts unselected and preserves guide selection on reactivation",
                TestHelpSelectionAndActivation);
            Run("Help keeps Close visible at manual scales, larger fonts, and compact sizes",
                TestHelpLayout);
            Run("Help Enter and Escape close from both the guide and Close button",
                TestHelpKeyboard);
            Run("no-active strip collapses a prior high-DPI layout height", TestNoActiveStripHeight);
            Run("plus button opens the detected-edition launch menu", TestNewWindowButton);
            Run("window location monitor delivers active-window movement events",
                TestWindowLocationMonitor);
            if (failures == 0) Console.WriteLine("All VSCTabs feature tests passed.");
            else Console.Error.WriteLine(failures + " feature test group(s) failed.");
            return failures == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                Console.WriteLine("[PASS] " + name);
            }
            catch (Exception error)
            {
                failures++;
                Console.Error.WriteLine("[FAIL] " + name);
                Console.Error.WriteLine(error.ToString());
            }
        }

        private static void TestDragGesture()
        {
            var gesture = new DragGesture(4);
            Point start = new Point(100, 100);
            Point offset = new Point(8, 3);

            Assert(!gesture.Begin(false, true, start, offset),
                "A non-primary mouse button began a drag gesture.");
            Assert(!gesture.PointerPending && !gesture.Dragging,
                "A right-click left gesture state pending.");
            Assert(!gesture.Begin(true, false, start, offset),
                "An excluded surface began a drag gesture.");

            Assert(gesture.Begin(true, true, start, offset),
                "A primary-button press on an eligible surface was ignored.");
            Assert(!gesture.Move(new Point(102, 101)),
                "The drag began below the movement threshold.");
            Assert(!gesture.Dragging && gesture.PointerPending,
                "A press below the threshold lost its pending state.");
            Assert(gesture.Move(new Point(104, 100)),
                "The drag did not begin at the movement threshold.");
            Assert(gesture.Dragging && gesture.Offset == offset,
                "The active drag did not retain its cursor offset.");
            Assert(gesture.Move(new Point(112, 107)),
                "An active drag stopped reporting movement.");

            Assert(gesture.End(), "Ending an active drag did not report the captured press.");
            Assert(!gesture.PointerPending && !gesture.Dragging,
                "Ending a drag left gesture state active.");
            Assert(!gesture.Move(new Point(120, 110)),
                "A completed gesture continued receiving movement.");

            Assert(gesture.Begin(true, true, start, offset),
                "The gesture could not be reused after completion.");
            Assert(gesture.Move(new Point(105, 100)), "The reused gesture did not enter drag state.");
            gesture.Cancel();
            Assert(!gesture.PointerPending && !gesture.Dragging && !gesture.Move(new Point(130, 100)),
                "Cancelling did not clear the drag state.");

            Assert(gesture.Begin(true, true, start, offset),
                "The gesture could not be reused after cancellation.");
            Assert(!gesture.Move(new Point(101, 102)), "A click moved beyond the intended click tolerance.");
            Assert(gesture.End() && !gesture.Dragging,
                "A below-threshold click did not end cleanly without dragging.");
        }

        private static void TestTabRelease()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Release A - Visual Studio Code",
                new Rectangle(work.Left + 70, work.Top + 70, 560, 350));
            TestWindow second = new TestWindow("Release B - Visual Studio Code",
                new Rectangle(work.Left + 145, work.Top + 110, 590, 380));
            try
            {
                Pump();
                var handles = new List<IntPtr> { first.Handle, second.Handle };
                var group = new ProjectGroup();
                group.Scan(handles);
                Project active = group.Projects[0];
                Project inactive = group.Projects[1];
                group.Select(active, false, false);
                Rectangle originalInactive = inactive.OriginalBounds;

                Assert(group.Release(inactive), "An inactive tab release was not restored.");
                Assert(group.Active == active && group.Projects.Count == 1,
                    "Releasing an inactive tab changed the active project.");
                Assert(!Native.IsIconic(inactive.Window) &&
                    BoundsEqual(Native.Bounds(inactive.Window), originalInactive, 1),
                    "The released inactive window did not regain its independent state.");
                group.FollowForeground(inactive.Window);
                Assert(group.Active == active,
                    "A released foreground window changed the active project.");
                Rectangle inactiveBounds = Native.Bounds(inactive.Window);
                group.Scan(handles);
                Assert(group.Projects.Count == 1 &&
                    BoundsEqual(Native.Bounds(inactive.Window), inactiveBounds, 1),
                    "A released tab was reenrolled or repositioned by scanning.");

                group.AllowReleased();
                group.Scan(handles);
                Assert(group.Projects.Count == 2, "Reinclude did not reenroll the released project.");
                Project replacement = group.Projects.Single(p => p != active);
                Assert(group.Release(active), "The active tab release did not restore the window.");
                Assert(group.Active == replacement && group.Projects.Count == 1,
                    "Releasing the active tab did not select a remaining managed project.");
                Assert(group.ReleaseAll().Count == 0, "Healthy release test windows could not be restored.");
            }
            finally
            {
                first.Close();
                second.Close();
                Pump();
            }

            TestFailedReleaseWarning();
        }

        private static void TestFailedReleaseWarning()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow window = new TestWindow("Release failure - Visual Studio Code",
                new Rectangle(work.Left + 100, work.Top + 90, 560, 350));
            try
            {
                Pump();
                int warnings = 0;
                var group = new ProjectGroup(
                    new Func<IntPtr, Rectangle, bool>(Native.Place),
                    delegate(Project released) { return false; });
                group.Warning = delegate(string message)
                {
                    warnings++;
                    Assert(message.IndexOf("released", StringComparison.OrdinalIgnoreCase) >= 0,
                        "The failed-release warning did not describe the release.");
                };
                group.Scan(new List<IntPtr> { window.Handle });
                Project project = group.Projects.Single();
                Assert(!group.Release(project), "A rejected restoration was reported as successful.");
                Assert(group.Active == null && group.Projects.Count == 0,
                    "A failed release retained the project in managed state.");
                Assert(warnings == 1, "A failed release did not produce exactly one warning.");
            }
            finally
            {
                window.Close();
                Pump();
            }
        }

        private static void TestTabMenuRelease()
        {
            const int wmRightButtonDown = 0x0204;
            const int wmRightButtonUp = 0x0205;
            const int mouseButtonRight = 0x0002;
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Menu release A - Visual Studio Code",
                new Rectangle(work.Left + 60, work.Top + 60, 560, 350));
            TestWindow second = new TestWindow("Menu release B - Visual Studio Code",
                new Rectangle(work.Left + 140, work.Top + 105, 590, 380));
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            var handles = new List<IntPtr> { first.Handle, second.Handle };
            var strip = new TabStrip(delegate { return handles; }, launcher);
            try
            {
                strip.Show();
                Pump();
                var group = (ProjectGroup)GetField(strip, "group");
                group.Scan(handles);
                Invoke(strip, "RebuildTabs");
                var tabs = (ToolStrip)GetField(strip, "tabs");
                Project inactive = group.Projects[1];
                ToolStripButton tab = tabs.Items.OfType<ToolStripButton>()
                    .Single(item => object.ReferenceEquals(item.Tag, inactive));
                Point location = new Point(tab.Bounds.Left + tab.Bounds.Width / 2,
                    tab.Bounds.Top + tab.Bounds.Height / 2);

                SendMessage(tabs.Handle, wmRightButtonDown, (IntPtr)mouseButtonRight,
                    MouseLParam(location));
                SendMessage(tabs.Handle, wmRightButtonUp, IntPtr.Zero,
                    MouseLParam(location));
                Assert(object.ReferenceEquals(ReleaseTag(strip), inactive),
                    "Right-clicking a tab did not capture its project.");
                var release = (ToolStripMenuItem)GetField(strip, "releaseTab");
                Assert(release.Enabled, "The tab release command was disabled for a managed project.");
                int clicks = 0;
                release.Click += delegate { clicks++; };
                release.PerformClick();
                Pump();

                Assert(clicks == 1, "The release menu item's Click event was not raised.");
                Assert(!group.Projects.Contains(inactive) && group.Active != inactive,
                    "The tab menu command did not release its captured project.");
                Assert(!tabs.Items.OfType<ToolStripButton>().Any(
                    item => object.ReferenceEquals(item.Tag, inactive)),
                    "The released project remained visible in the tab strip.");
            }
            finally
            {
                strip.Close();
                Pump();
                strip.Dispose();
                first.Close();
                second.Close();
                Pump();
            }
        }

        private static object ReleaseTag(TabStrip strip)
        {
            return ((ToolStripMenuItem)GetField(strip, "releaseTab")).Tag;
        }

        private static void TestVsCodeLauncher()
        {
            string root = Path.GetFullPath(@"C:\VSCTabs Test");
            string localApplicationData = Path.Combine(root, "Local AppData");
            string programs = Path.Combine(localApplicationData, "Programs");
            string programFiles = Path.Combine(root, "Program Files");
            string programFilesX86 = Path.Combine(root, "Program Files (x86)");
            string stablePath = Path.Combine(programs, "Microsoft VS Code", "Code.exe");
            string insidersPath = Path.Combine(programs, "Microsoft VS Code Insiders",
                "Code - Insiders.exe");
            string customPath = Path.Combine(root, "Portable Apps", "Code Portable.exe");
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                stablePath,
                insidersPath,
                customPath
            };
            var store = new TestExecutableStore(new[]
            {
                stablePath.ToLowerInvariant(),
                customPath
            });
            ProcessStartInfo started = null;
            int starts = 0;
            bool launchSucceeds = true;
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string folder = Path.Combine(root, "Folder With Spaces");
            folders.Add(folder);
            var launcher = new VsCodeLauncher(store,
                delegate(string path) { return files.Contains(path); },
                delegate(string path) { return folders.Contains(path); },
                delegate(ProcessStartInfo start)
                {
                    starts++;
                    started = start;
                    return launchSucceeds;
                },
                localApplicationData,
                programFiles,
                programFilesX86);

            List<VsCodeEdition> editions = launcher.Discover();
            Assert(editions.Select(item => item.Kind).SequenceEqual(new[]
                {
                    VsCodeEditionKind.Stable,
                    VsCodeEditionKind.Insiders,
                    VsCodeEditionKind.Custom
                }),
                "Stable, Insiders, and custom editions were not deduplicated and ordered.");
            Assert(store.Saves == 1 && store.Paths.Length == 1 &&
                String.Equals(store.Paths[0], customPath, StringComparison.OrdinalIgnoreCase),
                "The duplicate installed alias was not removed from custom settings.");
            Assert(String.Equals(editions[2].ExecutablePath, customPath,
                StringComparison.OrdinalIgnoreCase),
                "The custom executable with spaces was not discovered.");

            string secondCustom = Path.Combine(root, "Second Portable", "Code.exe");
            files.Add(secondCustom);
            VsCodeEdition added;
            string error;
            Assert(launcher.TryAddCustom(secondCustom, out added, out error),
                "A valid custom executable could not be added: " + error);
            Assert(added.Kind == VsCodeEditionKind.Custom && store.Paths.Length == 2 &&
                store.Paths.Contains(secondCustom),
                "A custom executable was not persisted through the injected store.");

            Assert(!launcher.TryAddCustom(secondCustom, out added, out error),
                "Adding a duplicate custom executable unexpectedly succeeded.");
            Assert(error != null, "A duplicate custom executable did not report a reason.");
            string notExecutable = Path.ChangeExtension(secondCustom, ".cmd");
            files.Add(notExecutable);
            Assert(!launcher.TryAddCustom(notExecutable, out added, out error),
                "A non-executable custom path was accepted.");

            Assert(VsCodeLauncher.BuildArguments(null) == "--new-window" &&
                VsCodeLauncher.BuildArguments(String.Empty) == "--new-window",
                "New-window argument construction was incorrect.");
            Assert(VsCodeLauncher.BuildArguments(folder) ==
                "--new-window " + VsCodeLauncher.QuoteArgument(folder),
                "Folder arguments were not constructed with a quoted path.");
            Assert(VsCodeLauncher.QuoteArgument("A \"B\"") == "\"A \\\"B\\\"\"",
                "Embedded quotes were not escaped using Windows argument rules.");
            Assert(VsCodeLauncher.QuoteArgument(@"C:\Folder\") == "\"C:\\Folder\\\\\"",
                "Trailing path separators were not escaped using Windows argument rules.");

            Assert(launcher.TryLaunchNewWindow(editions[0], out error),
                "A healthy direct process start failed: " + error);
            Assert(starts == 1 && started != null && !started.UseShellExecute &&
                started.FileName == stablePath && started.Arguments == "--new-window",
                "New-window launch did not invoke the executable directly.");
            Assert(launcher.TryLaunchFolder(editions[1], folder, out error),
                "A healthy Open Folder launch failed: " + error);
            Assert(starts == 2 && started.FileName == insidersPath &&
                started.Arguments == "--new-window " + VsCodeLauncher.QuoteArgument(folder),
                "Open Folder launch did not quote and pass the selected directory.");

            int beforeMissingFolder = starts;
            Assert(!launcher.TryLaunchFolder(editions[0], folder + " Missing", out error) &&
                starts == beforeMissingFolder && error != null,
                "A missing folder was launched or did not report a reason.");
            launchSucceeds = false;
            Assert(!launcher.TryLaunchNewWindow(editions[0], out error) &&
                starts == beforeMissingFolder + 1 && error != null,
                "A failed process start did not produce exactly one failure.");

            files.Remove(customPath);
            launcher.Discover();
            Assert(!launcher.CustomExecutablePaths().Any(path =>
                String.Equals(path, customPath, StringComparison.OrdinalIgnoreCase)),
                "A moved custom executable remained configured.");
            Assert(!store.Paths.Any(path =>
                String.Equals(path, customPath, StringComparison.OrdinalIgnoreCase)),
                "A moved custom executable was not removed from persistent settings.");

            var throwingStore = new TestExecutableStore(new string[0]) { ThrowOnSave = true };
            var rejected = new VsCodeLauncher(throwingStore,
                delegate(string path) { return files.Contains(path); },
                delegate(string path) { return folders.Contains(path); },
                delegate(ProcessStartInfo start) { return true; },
                localApplicationData, programFiles, programFilesX86);
            Assert(!rejected.TryAddCustom(secondCustom, out added, out error) &&
                rejected.CustomExecutablePaths().Count == 0,
                "A failed custom settings write was left in memory.");
            Assert(error != null, "A failed custom settings write did not report a reason.");

            string machineStable = Path.Combine(programFiles, "Microsoft VS Code", "Code.exe");
            string machineInsiders = Path.Combine(programFilesX86,
                "Microsoft VS Code Insiders", "Code - Insiders.exe");
            var machineLauncher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path)
                {
                    return String.Equals(path, machineStable, StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(path, machineInsiders, StringComparison.OrdinalIgnoreCase);
                },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                localApplicationData, programFiles, programFilesX86);
            List<VsCodeEdition> machineEditions = machineLauncher.Discover();
            Assert(machineEditions.Count == 2 &&
                String.Equals(machineEditions[0].ExecutablePath, machineStable,
                    StringComparison.OrdinalIgnoreCase) &&
                String.Equals(machineEditions[1].ExecutablePath, machineInsiders,
                    StringComparison.OrdinalIgnoreCase),
                "Program Files and Program Files (x86) fallback discovery was lost.");

            var checkedPaths = new List<string>();
            var deduplicatedLauncher = new VsCodeLauncher(
                new TestExecutableStore(new string[0]),
                delegate(string path) { checkedPaths.Add(path); return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                localApplicationData, programFiles, programFiles);
            deduplicatedLauncher.Discover();
            Assert(checkedPaths.Count == checkedPaths.Distinct(
                StringComparer.OrdinalIgnoreCase).Count(),
                "Duplicate installation roots caused duplicate discovery checks.");
        }

        private static void TestStartupRegistration()
        {
            Assert(!TrayStartupState.StartsHidden(false, false) &&
                !TrayStartupState.StartsHidden(false, true) &&
                !TrayStartupState.StartsHidden(true, false) &&
                TrayStartupState.StartsHidden(true, true),
                "The tray-start state matrix did not require both an explicit startup tray " +
                "request and the persisted tray preference.");
            Assert(!StartupArguments.RequestsTrayMode(null) &&
                !StartupArguments.RequestsTrayMode(new[] { "--other" }),
                "An unrelated or missing command line was treated as a tray launch.");
            Assert(StartupArguments.RequestsTrayMode(new[]
                {
                    "--other",
                    "--TRAY"
                }),
                "The tray startup switch was not recognized independently of case or position.");
            string executable = @"C:\Program Files\VSCTabs\VSCTabs.exe";
            string expected = "\"C:\\Program Files\\VSCTabs\\VSCTabs.exe\" " +
                StartupArguments.TraySwitch;
            Assert(StartupRegistration.BuildCommandLine(executable) == expected,
                "The startup command did not quote the executable path and append the tray switch.");
            Assert(StartupRegistration.BuildCommandLine(@"C:\Portable\VSCTabs.exe") ==
                "\"C:\\Portable\\VSCTabs.exe\" --tray",
                "A path without spaces did not produce a deterministic startup command.");
            Assert(StartupRegistration.QuoteArgument(@"C:\Portable\") ==
                "\"C:\\Portable\\\\\"",
                "A trailing separator was not escaped in the startup command.");

            var store = new TestStartupRegistrationStore();
            var registration = new StartupRegistration(store, executable);
            bool? enabled;
            string error;
            Assert(registration.TryGetEnabled(out enabled, out error) &&
                enabled.HasValue && !enabled.Value && error == null,
                "A missing own Run entry was not reported as explicitly disabled.");
            store.CommandLine = "\"old command\" --tray";
            Assert(registration.TryGetEnabled(out enabled, out error) &&
                enabled.HasValue && !enabled.Value,
                "A stale Run entry was incorrectly reported as startup-to-tray.");
            store.CommandLine = "\"" + executable + "\"";
            Assert(registration.TryGetEnabled(out enabled, out error) &&
                enabled.HasValue && !enabled.Value,
                "A startup entry without the tray switch was reported as startup-to-tray.");
            store.CommandLine = StartupRegistration.BuildCommandLine(
                @"C:\Old Location\VSCTabs.exe");
            Assert(registration.TryGetEnabled(out enabled, out error) &&
                enabled.HasValue && !enabled.Value,
                "A moved executable's Run entry was reported as current startup-to-tray.");
            store.CommandLine = expected;
            Assert(registration.TryGetEnabled(out enabled, out error) &&
                enabled.HasValue && enabled.Value,
                "The exact current tray-start command was not reported as enabled.");

            Assert(registration.TrySetEnabled(true, out enabled, out error) &&
                enabled.HasValue && enabled.Value && store.CommandLine == expected &&
                store.WriteAttempts == 1,
                "Enabling startup did not replace only the injected current-user command.");
            Assert(registration.TrySetEnabled(false, out enabled, out error) &&
                enabled.HasValue && !enabled.Value && store.CommandLine == null &&
                store.DeleteAttempts == 1,
                "Disabling startup did not remove only the own injected entry.");

            store.CommandLine = "\"C:\\Old Location\\VSCTabs.exe\" --tray";
            Assert(registration.TrySetEnabled(false, out enabled, out error),
                "An old startup path could not be removed.");
            string moved = @"D:\Moved Install\VSCTabs.exe";
            var movedRegistration = new StartupRegistration(store, moved);
            Assert(movedRegistration.TrySetEnabled(true, out enabled, out error) &&
                store.CommandLine == StartupRegistration.BuildCommandLine(moved),
                "Toggle off/on could not replace a moved executable's startup command.");

            int writesBeforeReadFailure = store.WriteAttempts;
            int deletesBeforeReadFailure = store.DeleteAttempts;
            store.FailRead = true;
            enabled = true;
            Assert(!registration.TryGetEnabled(out enabled, out error) &&
                !enabled.HasValue && !String.IsNullOrEmpty(error),
                "A failed read silently defaulted the startup state to enabled or disabled.");
            Assert(store.WriteAttempts == writesBeforeReadFailure &&
                store.DeleteAttempts == deletesBeforeReadFailure,
                "A failed startup read changed persistent state.");

            store.FailRead = false;
            store.CommandLine = null;
            store.FailWrite = true;
            Assert(!registration.TrySetEnabled(true, out enabled, out error) &&
                !enabled.HasValue && !String.IsNullOrEmpty(error) &&
                store.CommandLine == null,
                "A failed opt-in claimed success or changed the startup entry.");

            store.CommandLine = expected;
            store.FailDelete = true;
            Assert(!registration.TrySetEnabled(false, out enabled, out error) &&
                !enabled.HasValue && !String.IsNullOrEmpty(error) &&
                store.CommandLine == expected,
                "A failed disable claimed success or removed the startup entry.");
        }

        private static void TestNativeTrayPersistence()
        {
            const string startupKeyPath =
                @"Software\Microsoft\Windows\CurrentVersion\Run";
            const string trayKeyPath = @"Software\VSCTabs";
            string suffix = Guid.NewGuid().ToString("N");
            string startupValueName = "VSCTabs Test " + suffix;
            string legacyValueName = "Code Window Tabs Test " + suffix;
            string trayValueName = "ShowTrayIconTest" + suffix;
            string executable = @"C:\Program Files\VSCTabs\VSCTabs.exe";
            var startupStore = new CurrentUserStartupRegistrationStore(
                startupKeyPath, startupValueName, legacyValueName);
            var trayStore = new CurrentUserTraySettingsStore(trayKeyPath, trayValueName);
            var registration = new StartupRegistration(startupStore, executable);
            string error;
            bool? enabled;
            try
            {
                Assert(registration.TrySetEnabled(true, out enabled, out error) &&
                    enabled.HasValue && enabled.Value,
                    "The native startup store could not write its isolated Run entry: " + error);
                Assert(trayStore.TryWrite(true, out error),
                    "The native tray store could not write its isolated preference: " + error);

                var currentStartup = new CurrentUserStartupRegistrationStore(
                    startupKeyPath, startupValueName, legacyValueName);
                bool? reloaded;
                string reloadError;
                Assert(new StartupRegistration(currentStartup, executable)
                    .TryGetEnabled(out reloaded, out reloadError) &&
                    reloaded.HasValue && reloaded.Value,
                    "A new store did not read the current-user startup command: " + reloadError);
                bool trayEnabled;
                Assert(new CurrentUserTraySettingsStore(trayKeyPath, trayValueName)
                    .TryRead(out trayEnabled, out reloadError) && trayEnabled,
                    "A new store did not read the current-user tray preference: " + reloadError);

                string output;
                int exitCode = RunRegistryProbeProcess(startupKeyPath, startupValueName,
                    legacyValueName, executable, trayKeyPath, trayValueName, out output);
                Assert(exitCode == 0,
                    "A fresh process did not reconstruct Windows-startup-to-tray state. " +
                    "Exit " + exitCode + ". " + output.Trim());
            }
            finally
            {
                registration.TrySetEnabled(false, out enabled, out error);
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(trayKeyPath, true))
                    if (key != null) key.DeleteValue(trayValueName, false);
            }
        }

        private static void TestSingleInstanceCommandDispatch()
        {
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher,
                null, new StartupRegistration(new TestStartupRegistrationStore(),
                    @"C:\VSCTabs\VSCTabs.exe"),
                new TestTraySettingsStore { Enabled = true }, null, true);
            try
            {
                strip.CreateControl();
                Assert(!strip.Visible && strip.StartsInTray,
                    "The command-dispatch fixture did not start hidden in tray mode.");
                strip.ReceiveSingleInstanceCommand(SingleInstanceCommand.None);
                Pump();
                Assert(!strip.Visible,
                    "A tray-mode command changed the hidden same-process strip.");
                strip.ReceiveSingleInstanceCommand(SingleInstanceCommand.Show);
                Pump();
                Assert(strip.Visible,
                    "An ordinary same-process command did not restore the hidden strip.");
                strip.ReceiveSingleInstanceCommand(SingleInstanceCommand.None);
                Pump();
                Assert(strip.Visible,
                    "A later no-op command changed the already visible strip.");
            }
            finally
            {
                if (!strip.IsDisposed) strip.Dispose();
                Pump();
            }
        }

        private static void TestSingleInstanceCommandClassification()
        {
            Assert(StartupArguments.GetSingleInstanceCommand(null) ==
                    SingleInstanceCommand.Show &&
                StartupArguments.GetSingleInstanceCommand(new[] { "--other" }) ==
                    SingleInstanceCommand.Show &&
                StartupArguments.GetSingleInstanceCommand(new[]
                {
                    "--other",
                    "--TRAY"
                }) == SingleInstanceCommand.None,
                "The single-instance command did not distinguish ordinary and tray launches.");
        }

        private static void TestSingleInstanceApplicationSemantics()
        {
            string suffix = Guid.NewGuid().ToString("N");
            string legacyName = @"Local\VSCTabs-Application-Legacy-" + suffix;
            string currentName = @"Local\VSCTabs-Application-Current-" + suffix;
            string commandName = @"Local\VSCTabs-Application-Command-" + suffix;
            int primaryRuns = 0;
            Assert(Program.Run(new[] { StartupArguments.TraySwitch },
                new SingleInstanceSession(legacyName, currentName, commandName),
                delegate(string[] args, SingleInstanceSession instance)
                {
                    primaryRuns++;
                    Assert(args.Length == 1 && instance.IsPrimary,
                        "Program.Run did not preserve the primary startup arguments and session.");
                }) && primaryRuns == 1,
                "A first --tray launch was not allowed to become the primary application.");

            int duplicateRuns = 0;
            int received = 0;
            using (var commandReceived = new ManualResetEvent(false))
            using (var owner = new SingleInstanceSession(
                legacyName, currentName, commandName))
            using (owner.Listen(delegate(SingleInstanceCommand command)
            {
                if (command == SingleInstanceCommand.Show)
                    Interlocked.Increment(ref received);
                commandReceived.Set();
            }))
            {
                Assert(owner.IsPrimary, "The application-semantic owner did not become primary.");
                Assert(!Program.Run(new string[0],
                    new SingleInstanceSession(legacyName, currentName, commandName),
                    delegate { duplicateRuns++; }) &&
                    commandReceived.WaitOne(2000) &&
                    Interlocked.CompareExchange(ref received, 0, 0) == 1,
                    "A normal second launch did not request the existing primary and exit.");

                commandReceived.Reset();
                Assert(!Program.Run(new[] { StartupArguments.TraySwitch },
                    new SingleInstanceSession(legacyName, currentName, commandName),
                    delegate { duplicateRuns++; }) &&
                    !commandReceived.WaitOne(250) &&
                    Interlocked.CompareExchange(ref received, 0, 0) == 1,
                    "A --tray second launch changed or notified the existing primary.");
            }
            Assert(duplicateRuns == 0,
                "A duplicate launch entered the primary application's startup path.");
        }

        private static void TestSingleInstanceLifecycle()
        {
            int notifications = 0;
            Assert(SingleInstanceCommandPath.ContinueAsPrimary(true,
                SingleInstanceCommand.Show, delegate { notifications++; }) &&
                notifications == 0,
                "The primary launch notified itself instead of continuing normally.");
            Assert(!SingleInstanceCommandPath.ContinueAsPrimary(false,
                SingleInstanceCommand.None, delegate { notifications++; }) &&
                notifications == 0,
                "A duplicate --tray launch took a command action.");
            Assert(!SingleInstanceCommandPath.ContinueAsPrimary(false,
                SingleInstanceCommand.Show, delegate { notifications++; }) &&
                notifications == 1,
                "A duplicate ordinary launch did not notify the existing instance.");

            string suffix = Guid.NewGuid().ToString("N");
            string legacyName = @"Local\VSCTabs-Legacy-Test-" + suffix;
            string currentName = @"Local\VSCTabs-Current-Test-" + suffix;
            string commandName = @"Local\VSCTabs-Command-Test-" + suffix;
            int received = 0;
            int unexpected = 0;
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher,
                null, new StartupRegistration(new TestStartupRegistrationStore(),
                    @"C:\VSCTabs\VSCTabs.exe"),
                new TestTraySettingsStore { Enabled = true }, null, true);
            try
            {
                strip.CreateControl();
                using (var owner = new SingleInstanceSession(
                    legacyName, currentName, commandName))
                {
                    Assert(owner.IsPrimary,
                        "The initial isolated instance did not acquire both mutex namespaces.");
                    using (owner.Listen(delegate(SingleInstanceCommand command)
                    {
                        if (command != SingleInstanceCommand.Show)
                            Interlocked.Increment(ref unexpected);
                        Interlocked.Increment(ref received);
                        strip.ReceiveSingleInstanceCommand(command);
                    }))
                    {
                        string output;
                        int exitCode = RunSingleInstanceProbeProcess(
                            legacyName, currentName, commandName, true, out output);
                        Assert(exitCode == 0,
                            "The isolated --tray duplicate did not exit through the duplicate path. " +
                            "Exit " + exitCode + ". " + output.Trim());
                        Thread.Sleep(200);
                        Pump();
                        Assert(Interlocked.CompareExchange(ref received, 0, 0) == 0 &&
                            !strip.Visible,
                            "A duplicate --tray process changed the existing instance.");

                        exitCode = RunSingleInstanceProbeProcess(
                            legacyName, currentName, commandName, false, out output);
                        Assert(exitCode == 0,
                            "The isolated ordinary duplicate did not exit through the duplicate path. " +
                            "Exit " + exitCode + ". " + output.Trim());
                        for (int attempt = 0; attempt < 100 &&
                            Interlocked.CompareExchange(ref received, 0, 0) == 0; attempt++)
                            Thread.Sleep(20);
                        Pump();
                        Assert(Interlocked.CompareExchange(ref received, 0, 0) == 1 &&
                            strip.Visible,
                            "An ordinary duplicate did not ask the existing instance to show once.");

                        exitCode = RunSingleInstanceProbeProcess(
                            legacyName, currentName, commandName, true, out output);
                        Assert(exitCode == 0,
                            "A later --tray duplicate did not exit through the duplicate path. " +
                            "Exit " + exitCode + ". " + output.Trim());
                        Thread.Sleep(100);
                        Pump();
                        Assert(Interlocked.CompareExchange(ref received, 0, 0) == 1 &&
                            strip.Visible,
                            "A later startup --tray duplicate changed the existing instance.");
                        Assert(Interlocked.CompareExchange(ref unexpected, 0, 0) == 0,
                            "The native command channel delivered an unexpected command.");
                    }
                }
            }
            finally
            {
                if (!strip.IsDisposed) strip.Dispose();
                Pump();
            }

            using (var restarted = new SingleInstanceSession(
                legacyName, currentName, commandName))
            {
                Assert(restarted.IsPrimary,
                    "An abandoned mutex namespace did not become available after its owner exited.");
            }

            bool legacyOwned;
            using (var legacyOwner = new Mutex(true, legacyName, out legacyOwned))
            {
                Assert(legacyOwned, "The legacy-only test owner could not acquire its namespace.");
                using (var contender = new SingleInstanceSession(
                    legacyName, currentName, commandName))
                {
                    Assert(!contender.IsPrimary,
                        "A live legacy owner did not block the new instance.");
                }
                bool availableCurrent;
                using (var currentProbe = new Mutex(true, currentName, out availableCurrent))
                {
                    Assert(availableCurrent,
                        "Rejecting a legacy-owned duplicate retained the current mutex.");
                }
            }

            bool currentOwned;
            using (var currentOwner = new Mutex(true, currentName, out currentOwned))
            {
                Assert(currentOwned, "The current-only test owner could not acquire its namespace.");
                using (var contender = new SingleInstanceSession(
                    legacyName, currentName, commandName))
                {
                    Assert(!contender.IsPrimary,
                        "A live current owner did not block the new instance.");
                }
                bool availableLegacy;
                using (var legacyProbe = new Mutex(true, legacyName, out availableLegacy))
                {
                    Assert(availableLegacy,
                        "Rejecting a current-owned duplicate retained the legacy mutex.");
                }
            }
        }

        private static void TestSingleInstanceFailureBehavior()
        {
            string suffix = Guid.NewGuid().ToString("N");
            string legacyName = @"Local\VSCTabs-Failure-Legacy-" + suffix;
            string currentName = @"Local\VSCTabs-Failure-Current-" + suffix;
            string commandName = @"Local\VSCTabs-Failure-Command-" + suffix;
            bool legacyOwned;
            bool currentOwned;
            using (var legacyOwner = new Mutex(true, legacyName, out legacyOwned))
            using (var currentOwner = new Mutex(true, currentName, out currentOwned))
            {
                Assert(legacyOwned && currentOwned,
                    "The command-failure fixture could not own both mutex namespaces.");
                int primaryRuns = 0;
                Assert(!Program.Run(new string[0],
                    new SingleInstanceSession(legacyName, currentName, commandName),
                    delegate { primaryRuns++; }) && primaryRuns == 0,
                    "A duplicate with an unavailable command endpoint did not exit cleanly.");
                Assert(!Program.Run(new[] { StartupArguments.TraySwitch },
                    new SingleInstanceSession(legacyName, currentName, commandName),
                    delegate { primaryRuns++; }) && primaryRuns == 0,
                    "A --tray duplicate with an unavailable command endpoint entered primary.");
            }
            using (var recovered = new SingleInstanceSession(
                legacyName, currentName, commandName))
            {
                Assert(recovered.IsPrimary,
                    "A failed duplicate notification prevented later primary ownership.");
            }

            bool invalidCommandRejected = false;
            try
            {
                SingleInstanceCommandPath.Dispatch((SingleInstanceCommand)42,
                    delegate { });
            }
            catch (ArgumentOutOfRangeException)
            {
                invalidCommandRejected = true;
            }
            Assert(invalidCommandRejected,
                "An invalid single-instance command was silently accepted.");
        }

        private static int RunSingleInstanceProbeProcess(string legacyName,
            string currentName, string commandName, bool trayMode, out string output)
        {
            var arguments = new List<string>
            {
                "--single-instance-probe",
                legacyName,
                currentName,
                commandName
            };
            if (trayMode) arguments.Add(StartupArguments.TraySwitch);
            var start = new ProcessStartInfo
            {
                FileName = Assembly.GetExecutingAssembly().Location,
                Arguments = String.Join(" ", arguments.Select(
                    argument => VsCodeLauncher.QuoteArgument(argument)).ToArray()),
                CreateNoWindow = true,
                ErrorDialog = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false
            };
            using (Process process = Process.Start(start))
            {
                Assert(process != null, "The isolated single-instance probe could not be started.");
                if (!process.WaitForExit(10000))
                {
                    process.Kill();
                    process.WaitForExit();
                    output = process.StandardOutput.ReadToEnd() +
                        process.StandardError.ReadToEnd();
                    return -1;
                }
                output = process.StandardOutput.ReadToEnd() +
                    process.StandardError.ReadToEnd();
                return process.ExitCode;
            }
        }

        private static int RunSingleInstanceProbe(string[] args)
        {
            if (args.Length < 4 || args.Length > 5)
            {
                Console.Error.WriteLine("The single-instance probe received invalid arguments.");
                return 2;
            }
            string[] commandArguments = args.Skip(4).ToArray();
            bool primary = Program.Run(commandArguments,
                new SingleInstanceSession(args[1], args[2], args[3]),
                delegate
                {
                });
            if (primary)
            {
                Console.Error.WriteLine("The single-instance probe unexpectedly became primary.");
                return 3;
            }
            Console.WriteLine("Single-instance probe passed.");
            return 0;
        }

        private static int RunRegistryProbeProcess(string startupKeyPath,
            string startupValueName, string legacyValueName, string executable,
            string trayKeyPath, string trayValueName, out string output)
        {
            string[] arguments =
            {
                "--registry-persistence-probe",
                startupKeyPath,
                startupValueName,
                legacyValueName,
                executable,
                trayKeyPath,
                trayValueName
            };
            var start = new ProcessStartInfo
            {
                FileName = Assembly.GetExecutingAssembly().Location,
                Arguments = String.Join(" ", arguments.Select(
                    argument => VsCodeLauncher.QuoteArgument(argument)).ToArray()),
                CreateNoWindow = true,
                ErrorDialog = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false
            };
            using (Process process = Process.Start(start))
            {
                Assert(process != null, "The fresh-process registry probe could not be started.");
                if (!process.WaitForExit(10000))
                {
                    process.Kill();
                    process.WaitForExit();
                    output = process.StandardOutput.ReadToEnd() +
                        process.StandardError.ReadToEnd();
                    return -1;
                }
                output = process.StandardOutput.ReadToEnd() +
                    process.StandardError.ReadToEnd();
                return process.ExitCode;
            }
        }

        private static int RunRegistryPersistenceProbe(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length != 7)
            {
                Console.Error.WriteLine("The registry persistence probe received invalid arguments.");
                return 2;
            }
            var startupStore = new CurrentUserStartupRegistrationStore(
                args[1], args[2], args[3]);
            var registration = new StartupRegistration(startupStore, args[4]);
            bool? enabled;
            string error;
            if (!registration.TryGetEnabled(out enabled, out error) ||
                !enabled.HasValue || !enabled.Value)
            {
                Console.Error.WriteLine(error ?? "The isolated Run entry was not startup-to-tray.");
                return 3;
            }
            bool trayEnabled;
            var trayStore = new CurrentUserTraySettingsStore(args[5], args[6]);
            if (!trayStore.TryRead(out trayEnabled, out error) || !trayEnabled)
            {
                Console.Error.WriteLine(error ?? "The isolated tray preference was disabled.");
                return 4;
            }

            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            using (var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher,
                null, registration, trayStore, null, true))
            {
                if (!strip.StartsInTray)
                {
                    Console.Error.WriteLine("The fresh process did not derive tray startup state.");
                    return 5;
                }
            }
            Console.WriteLine("Registry persistence probe passed.");
            return 0;
        }

        private static void TestTrayIconPreference()
        {
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            var startupStore = new TestStartupRegistrationStore
            {
                CommandLine = "\"C:\\Existing\\VSCTabs.exe\" --tray"
            };
            var registration = new StartupRegistration(startupStore,
                @"C:\VSCTabs\VSCTabs.exe");
            string originalStartupCommand = startupStore.CommandLine;
            var traySettings = new TestTraySettingsStore();
            var warnings = new List<string>();
            var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher, null,
                registration, traySettings, delegate(string message)
                {
                    warnings.Add(message);
                }, true);
            try
            {
                strip.CreateControl();
                strip.Show();
                Pump();
                var tray = (NotifyIcon)GetField(strip, "tray");
                Assert(strip.Visible && !strip.StartsInTray && !tray.Visible,
                    "A first launch with --tray ignored the default-off preference.");

                var groupMenu = (ContextMenuStrip)GetField(strip, "menu");
                ToolStripMenuItem settings = groupMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Settings");
                ToolStripMenuItem traySetting = settings.DropDownItems
                    .OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Show tray icon");
                Assert(!traySetting.Checked,
                    "The Settings switch did not start off on a new preference store.");

                traySetting.PerformClick();
                Pump();
                Assert(tray.Visible && traySetting.Checked && traySettings.Enabled &&
                    traySettings.WriteAttempts == 1,
                    "Enabling the tray icon did not persist and apply the setting.");

                int warningCount = warnings.Count;
                traySettings.FailRead = true;
                Invoke(strip, "RefreshTrayIconPreference");
                Assert(tray.Visible && !traySetting.Enabled &&
                    warnings.Count == warningCount + 1,
                    "A failed tray-setting read hid the icon or hid its error.");
                traySettings.FailRead = false;
                Invoke(strip, "RefreshTrayIconPreference");
                Assert(traySetting.Enabled && traySetting.Checked,
                    "The tray setting did not recover after a read failure.");

                warningCount = warnings.Count;
                traySettings.FailWrite = true;
                traySetting.PerformClick();
                Pump();
                Assert(tray.Visible && traySetting.Checked && traySettings.Enabled &&
                    warnings.Count == warningCount + 1,
                    "A failed tray-setting write changed the icon or hid its error.");

                traySettings.FailWrite = false;
                traySetting.PerformClick();
                Pump();
                Assert(!tray.Visible && !traySetting.Checked && !traySettings.Enabled &&
                    strip.Visible && startupStore.CommandLine == originalStartupCommand &&
                    startupStore.WriteAttempts == 0 && startupStore.DeleteAttempts == 0,
                    "Changing the tray preference changed Windows startup or hid the strip " +
                    "without a route back.");
            }
            finally
            {
                if (!strip.IsDisposed) strip.Dispose();
                Pump();
            }
        }

        private static void TestTrayMenuVersion()
        {
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher, null,
                new StartupRegistration(new TestStartupRegistrationStore(),
                    @"C:\VSCTabs\VSCTabs.exe"),
                new TestTraySettingsStore { Enabled = true }, null, true);
            try
            {
                strip.CreateControl();
                var tray = (NotifyIcon)GetField(strip, "tray");
                var trayMenu = (ContextMenuStrip)GetField(strip, "trayMenu");
                var groupMenu = (ContextMenuStrip)GetField(strip, "menu");
                string versionText = "VSCTabs " + Application.ProductVersion;
                ToolStripMenuItem version = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == versionText);
                ToolStripMenuItem help = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Help");
                ToolStripMenuItem exit = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Exit and release all windows");
                int versionIndex = trayMenu.Items.IndexOf(version);

                Assert(!object.ReferenceEquals(trayMenu, groupMenu) &&
                    object.ReferenceEquals(tray.ContextMenuStrip, trayMenu) && !version.Enabled,
                    "The dedicated tray menu did not contain the disabled current version row.");
                Assert(versionIndex == trayMenu.Items.Count - 2 &&
                    trayMenu.Items[versionIndex - 2] == help &&
                    trayMenu.Items[versionIndex - 1] is ToolStripSeparator &&
                    trayMenu.Items[versionIndex + 1] == exit,
                    "The tray version row was not placed between Help and Exit.");
                Assert(tray.Text.IndexOf(Application.ProductVersion,
                    StringComparison.Ordinal) >= 0,
                    "The notification icon hover text no longer includes the app version.");
            }
            finally
            {
                if (!strip.IsDisposed) strip.Dispose();
                Pump();
            }
        }

        private static void TestTrayOperation()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            var window = new TestWindow("Tray operation - Visual Studio Code",
                new Rectangle(work.Left + 90, work.Top + 80, 560, 350));
            var second = new TestWindow("Tray release - Visual Studio Code",
                new Rectangle(work.Left + 160, work.Top + 120, 590, 380));
            var handles = new List<IntPtr> { window.Handle, second.Handle };
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            string executable = @"C:\VSCTabs\VSCTabs.exe";
            var store = new TestStartupRegistrationStore
            {
                CommandLine = StartupRegistration.BuildCommandLine(executable)
            };
            var registration = new StartupRegistration(store, executable);
            var warnings = new List<string>();
            int discoveries = 0;
            var strip = new TabStrip(delegate
            {
                discoveries++;
                return new List<IntPtr>(handles);
            }, launcher, null, registration,
                new TestTraySettingsStore { Enabled = true }, delegate(string message)
            {
                warnings.Add(message);
            }, true);
            try
            {
                strip.CreateControl();
                Pump();
                var timer = (System.Windows.Forms.Timer)GetField(strip, "timer");
                timer.Interval = 10;
                Invoke(strip, "UpdateGroup", true);
                Pump();

                var group = (ProjectGroup)GetField(strip, "group");
                var tray = (NotifyIcon)GetField(strip, "tray");
                var trayMenu = (ContextMenuStrip)GetField(strip, "trayMenu");
                var groupMenu = (ContextMenuStrip)GetField(strip, "menu");
                Assert(!strip.Visible && timer.Enabled && group.Projects.Count == 2,
                    "Tray startup did not keep the strip hidden while beginning discovery.");
                Assert(!object.ReferenceEquals(trayMenu, groupMenu) &&
                    object.ReferenceEquals(tray.ContextMenuStrip, trayMenu),
                    "The notification icon did not own a dedicated tray menu.");

                ToolStripMenuItem show = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Show tab strip");
                ToolStripMenuItem hide = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Hide tab strip");
                ToolStripMenuItem startup = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Start with Windows (in tray)");
                ToolStripMenuItem help = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Help");
                ToolStripMenuItem exit = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Exit and release all windows");
                ToolStripMenuItem releaseAll = groupMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text.EndsWith("release all windows",
                        StringComparison.OrdinalIgnoreCase));
                Invoke(strip, "UpdateTrayMenuState");
                Assert(startup.Checked && show.Enabled && !hide.Enabled,
                    "The tray menu did not reflect the external startup state and hidden strip.");

                help.PerformClick();
                Pump();
                var dialog = (HelpDialog)GetField(strip, "helpDialog");
                Assert(!strip.Visible && dialog != null && dialog.Visible && !dialog.Modal &&
                    strip.OwnedForms.Count(form => form is HelpDialog) == 1,
                    "Tray Help did not open as the strip's modeless owned dialog while hidden.");
                help.PerformClick();
                Pump();
                Assert(object.ReferenceEquals(dialog, GetField(strip, "helpDialog")) &&
                    strip.OwnedForms.Count(form => form is HelpDialog) == 1,
                    "Opening tray Help twice created a second Help instance.");
                dialog.Close();
                Pump();

                show.PerformClick();
                Pump();
                Assert(strip.Visible && group.Projects.Count == 2 &&
                    group.Active != null,
                    "Showing from the tray did not restore strip and group access.");
                Invoke(strip, "UpdateTrayMenuState");
                Assert(!show.Enabled && hide.Enabled,
                    "The tray show/hide commands did not update after the strip was shown.");
                hide.PerformClick();
                Pump();
                Assert(!strip.Visible && group.Projects.Count == 2 && timer.Enabled,
                    "Hiding the strip stopped the timer or discarded managed group state.");

                int beforeHiddenUpdate = discoveries;
                Invoke(strip, "UpdateGroup", true);
                Assert(discoveries == beforeHiddenUpdate + 1 && !strip.Visible,
                    "Updating the hidden strip made it reappear or skipped discovery.");
                beforeHiddenUpdate = discoveries;
                for (int attempt = 0; attempt < 30 && discoveries == beforeHiddenUpdate; attempt++)
                    Pump();
                Assert(discoveries > beforeHiddenUpdate && !strip.Visible,
                    "The timer stopped discovering while the strip was hidden.");

                show.PerformClick();
                Pump();
                Assert(strip.Visible, "The hidden strip could not be shown a second time.");

                store.CommandLine = null;
                Invoke(strip, "UpdateTrayMenuState");
                Assert(!startup.Checked && startup.Enabled,
                    "The tray setting did not reflect an externally removed own Run entry.");
                store.CommandLine = StartupRegistration.BuildCommandLine(executable);
                Invoke(strip, "UpdateTrayMenuState");
                Assert(startup.Checked,
                    "The tray setting did not reflect an externally added own Run entry.");

                int warningCount = warnings.Count;
                store.FailRead = true;
                Invoke(strip, "UpdateTrayMenuState");
                Assert(startup.Checked && !startup.Enabled && warnings.Count == warningCount + 1,
                    "A failed read silently toggled the checked state or hid the error.");
                store.FailRead = false;
                store.CommandLine = null;
                Invoke(strip, "UpdateTrayMenuState");
                Assert(!startup.Checked && startup.Enabled,
                    "Startup status did not recover after the read failure ended.");

                warningCount = warnings.Count;
                store.FailWrite = true;
                startup.PerformClick();
                Assert(!startup.Checked && startup.Enabled && store.CommandLine == null &&
                    warnings.Count == warningCount + 1,
                    "A failed startup opt-in claimed success or hid its error.");
                store.FailWrite = false;
                startup.PerformClick();
                Assert(startup.Checked &&
                    store.CommandLine == StartupRegistration.BuildCommandLine(executable),
                    "A healthy opt-in did not check the menu and write the current executable.");

                warningCount = warnings.Count;
                store.FailDelete = true;
                startup.PerformClick();
                Assert(startup.Checked && warnings.Count == warningCount + 1 &&
                    store.CommandLine == StartupRegistration.BuildCommandLine(executable),
                    "A failed startup disable claimed success or removed the own entry.");
                store.FailDelete = false;

                Project[] released = group.Projects.ToArray();
                releaseAll.PerformClick();
                Pump();
                Assert(!strip.IsDisposed && tray.Visible && timer.Enabled &&
                    !strip.Visible && group.Projects.Count == 0,
                    "The group-menu release-all command exited the tray app or left the strip visible.");
                Assert(released.All(entry => entry.Alive &&
                    !Native.IsIconic(entry.Window) &&
                    BoundsEqual(Native.Bounds(entry.Window), entry.OriginalBounds, 1)),
                    "Release-all did not restore every managed window's independent state.");

                int beforeReleasedUpdate = discoveries;
                Invoke(strip, "UpdateGroup", true);
                for (int attempt = 0; attempt < 30 &&
                    discoveries <= beforeReleasedUpdate + 1; attempt++) Pump();
                Assert(discoveries > beforeReleasedUpdate + 1 &&
                    group.Projects.Count == 0 && !strip.Visible && tray.Visible,
                    "Discovery reenrolled released windows, reopened the strip, or stopped running.");

                show.PerformClick();
                Pump();
                Assert(strip.Visible && group.Projects.Count == 0,
                    "Showing the strip could not recover it without regrouping released windows.");
                tray.Visible = false;
                Invoke(strip, "UpdateTrayVisibilityCommands");
                Assert(!releaseAll.Enabled,
                    "Release-all remained available without a tray icon to recover the strip.");
                tray.Visible = true;
                Invoke(strip, "UpdateTrayVisibilityCommands");
                Assert(releaseAll.Enabled,
                    "Restoring tray access did not reenable release-all.");
                groupMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Include released windows again").PerformClick();
                Pump();
                Assert(group.Projects.Count == 2 && group.Active != null,
                    "Released windows could not be explicitly regrouped after showing the strip.");

                hide.PerformClick();
                Pump();
                Assert(!strip.Visible && group.Projects.Count == 2,
                    "The tray exit test could not leave a managed group hidden.");
                Project project = group.Projects[0];
                Rectangle original = project.OriginalBounds;
                exit.PerformClick();
                Pump();
                Assert(!strip.Visible && group.Projects.Count == 0 &&
                    project.Alive && !Native.IsIconic(project.Window) &&
                    BoundsEqual(Native.Bounds(project.Window), original, 1),
                    "Tray exit did not retain the existing release-and-restore behavior.");
            }
            finally
            {
                if (!strip.IsDisposed) strip.Dispose();
                Pump();
                window.Close();
                second.Close();
                Pump();
            }
        }

        private static void TestAtomicTabSwitch()
        {
            const int settleMilliseconds = 10;
            int checks = 0;
            Assert(Native.WaitForState(delegate
            {
                return ++checks == 3;
            }, 4, 1), "A delayed window state transition was not retried.");
            Assert(checks == 3, "The state retry completed at an unexpected attempt.");

            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Atomic focus A - Visual Studio Code",
                new Rectangle(work.Left + 75, work.Top + 80, 560, 350));
            TestWindow second = new TestWindow("Atomic focus B - Visual Studio Code",
                new Rectangle(work.Left + 145, work.Top + 120, 590, 380));
            TestWindow third = new TestWindow("Atomic focus C - Visual Studio Code",
                new Rectangle(work.Left + 215, work.Top + 160, 540, 360));
            try
            {
                Pump();
                int warnings = 0;
                int focusAttempts = 0;
                int clockReads = 0;
                int tick = int.MinValue;
                var handles = new List<IntPtr> { first.Handle, second.Handle, third.Handle };
                var group = new ProjectGroup(
                    new Func<IntPtr, Rectangle, bool>(Native.Place),
                    delegate(Project project)
                    {
                        return Native.TryRestorePlacement(project.Window,
                            project.Original, project.OriginalBounds);
                    },
                    delegate(Project project)
                    {
                        focusAttempts++;
                        return project.Window != second.Handle;
                    },
                    delegate { clockReads++; return tick; },
                    settleMilliseconds);
                group.Warning = delegate(string message)
                {
                    warnings++;
                    Assert(message.IndexOf("previous", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        message.IndexOf("focus", StringComparison.OrdinalIgnoreCase) >= 0,
                        "The failed-focus warning did not explain the preserved previous state.");
                };
                group.Scan(handles, first.Handle);
                Project firstProject = group.Projects.First(p => p.Window == first.Handle);
                Project secondProject = group.Projects.First(p => p.Window == second.Handle);
                group.Select(secondProject, false, false);
                Assert(Native.TryRestore(first.Handle),
                    "The negative-tick test could not surface the inactive project.");
                group.FollowForeground(first.Handle);
                Assert(group.Active == firstProject,
                    "An unset settle guard blocked foreground following at a negative tick.");
                group.Select(secondProject, false, false);

                tick = int.MaxValue - 2;
                int clockReadsBeforeFocusedSelect = clockReads;
                group.Select(firstProject, false, true);
                Assert(group.Active == firstProject && focusAttempts == 1,
                    "The focused select did not commit through a successful focus handoff.");
                Assert(clockReads == clockReadsBeforeFocusedSelect + 1,
                    "The successful focused select did not install exactly one settle guard.");
                Assert(Native.TryRestore(second.Handle),
                    "The foreground-settle test could not surface the inactive project.");
                Assert(Native.TryRestore(third.Handle),
                    "The foreground-settle test could not surface the unrelated inactive project.");
                tick = unchecked(tick + settleMilliseconds - 1);
                int clockReadsBeforeScan = clockReads;
                group.Scan(handles, second.Handle);
                Assert(clockReads == clockReadsBeforeScan + 1,
                    "The settle scan did not share one clock snapshot across foreground handling.");
                Assert(group.Active == firstProject,
                    "Scanning a transient foreground window reversed the just-selected project during settling.");
                Assert(!Native.IsIconic(second.Handle),
                    "The settle scan minimized the managed foreground window it ignored.");
                Assert(Native.IsIconic(third.Handle),
                    "The settle scan failed to minimize an unrelated inactive project.");
                tick = unchecked(tick + 2);
                group.FollowForeground(second.Handle);
                Assert(group.Active == secondProject,
                    "Foreground following did not resume after the settle guard expired.");
                Assert(Native.IsIconic(first.Handle),
                    "Foreground following did not minimize the prior active project after settling.");
                group.Select(firstProject, false, false);
                Rectangle validBody = group.Body;

                group.Select(secondProject, false, true);
                Assert(group.Active == firstProject && group.Body == validBody,
                    "A failed foreground handoff committed the candidate project.");
                Assert(!Native.IsIconic(first.Handle),
                    "A failed foreground handoff minimized the previous active project.");
                Assert(Native.IsIconic(second.Handle),
                    "A failed foreground handoff did not restore the candidate's prior minimized state.");
                Assert(focusAttempts == 2,
                    "A failed foreground handoff did not make exactly one additional focus attempt.");
                Assert(warnings == 1,
                    "A failed foreground handoff did not produce exactly one actionable warning.");
                Assert(group.ReleaseAll().Count == 0,
                    "Atomic focus rollback cleanup could not restore the windows.");
            }
            finally
            {
                first.Close();
                second.Close();
                third.Close();
                Pump();
            }
        }

        private static void TestRestoreTransitions()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Restore A - Visual Studio Code",
                new Rectangle(work.Left + 65, work.Top + 75, 560, 350));
            TestWindow second = new TestWindow("Restore B - Visual Studio Code",
                new Rectangle(work.Left + 140, work.Top + 115, 590, 380));
            try
            {
                Pump();
                IntPtr secondHandle = second.Handle;

                Assert(Native.TryRestore(secondHandle) &&
                    !Native.IsIconic(secondHandle) && !Native.IsZoomed(secondHandle),
                    "An already-normal window did not remain in normal state.");

                second.WindowState = FormWindowState.Maximized;
                Pump();
                Assert(Native.WaitForState(delegate { return Native.IsZoomed(secondHandle); }, 12, 10),
                    "The test window did not become maximized.");
                Assert(Native.TryRestore(secondHandle) &&
                    !Native.IsIconic(secondHandle) && !Native.IsZoomed(secondHandle),
                    "A maximized window did not restore to normal state.");

                second.WindowState = FormWindowState.Minimized;
                Pump();
                Assert(Native.WaitForState(delegate { return Native.IsIconic(secondHandle); }, 12, 10),
                    "The normal test window did not become minimized.");
                Assert(Native.TryRestore(secondHandle) &&
                    !Native.IsIconic(secondHandle) && !Native.IsZoomed(secondHandle),
                    "A minimized normal window did not restore to normal state.");

                MinimizeMaximized(second);
                Assert(Native.TryRestore(secondHandle) &&
                    !Native.IsIconic(secondHandle) && !Native.IsZoomed(secondHandle),
                    "A minimized maximized window did not reach normal state.");

                MinimizeMaximized(second);
                var group = new ProjectGroup();
                group.Scan(new List<IntPtr> { first.Handle, secondHandle });
                Project firstProject = group.Projects.First(p => p.Window == first.Handle);
                Project secondProject = group.Projects.First(p => p.Window == secondHandle);
                Assert((secondProject.Original.Flags & 2) != 0,
                    "The regression setup did not retain the restore-to-maximized placement flag.");
                group.Select(firstProject, false, false);

                group.Select(secondProject, false, false);
                Assert(group.Active == secondProject &&
                    !Native.IsIconic(secondHandle) && !Native.IsZoomed(secondHandle),
                    "Project selection did not restore a minimized maximized project to normal state.");
                Assert(Native.IsIconic(first.Handle),
                    "Project selection did not minimize the previous active project.");
            }
            finally
            {
                first.Close();
                second.Close();
                Pump();
            }
        }

        private static void MinimizeMaximized(TestWindow window)
        {
            IntPtr handle = window.Handle;
            window.WindowState = FormWindowState.Maximized;
            Pump();
            Assert(Native.WaitForState(delegate { return Native.IsZoomed(handle); }, 12, 10),
                "The regression test window did not become maximized.");
            window.WindowState = FormWindowState.Minimized;
            Pump();
            Assert(Native.WaitForState(delegate { return Native.IsIconic(handle); }, 12, 10),
                "The regression test window did not become minimized after maximizing.");

            Native.Placement placement;
            Assert(Native.TryCapture(handle, out placement) && placement.Show == 2 &&
                (placement.Flags & 2) != 0,
                "The regression test did not produce a restore-to-maximized minimized placement.");
        }

        private static void TestPlacementMatching()
        {
            var requested = new Native.Placement();
            requested.Show = 1;
            requested.Flags = 4;
            requested.Normal.Left = 120;
            requested.Normal.Top = 80;
            requested.Normal.Right = 760;
            requested.Normal.Bottom = 480;

            Native.Placement actual = requested;
            actual.Flags = 0;
            Assert(Native.PlacementMatches(actual, requested),
                "The same normal placement was not reached after the asynchronous flag was consumed.");

            actual.Normal.Right++;
            Assert(!Native.PlacementMatches(actual, requested),
                "A normal placement with different requested geometry was reported as reached.");

            actual = requested;
            actual.Flags = 0;
            actual.Show = 3;
            Assert(!Native.PlacementMatches(actual, requested),
                "A maximized placement was reported as reaching a normal request.");

            requested.Flags |= 2;
            actual = requested;
            actual.Flags = 2;
            Assert(Native.PlacementMatches(actual, requested),
                "A normal placement with the same restore-to-maximized flag was not reached.");
            actual.Flags = 0;
            Assert(!Native.PlacementMatches(actual, requested),
                "A placement with a different restore-to-maximized flag was reported as reached.");
        }

        private static void TestTransitionSuppression()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow window = new TestWindow("Transition state - Visual Studio Code",
                new Rectangle(work.Left + 110, work.Top + 95, 560, 350));
            try
            {
                Pump();
                IntPtr handle = window.Handle;
                var outer = new Native.TransitionSuppression(handle);
                try
                {
                    Assert(outer.ActivatedBySet,
                        "DWM transition suppression is unavailable in this environment: " +
                        outer.ActivationOutcome);
                    Assert(outer.IsOwned &&
                        Native.TransitionSuppression.ActiveLeaseCount(handle) == 1,
                        "The first owned transition suppression lease was not retained.");

                    var nested = new Native.TransitionSuppression(handle);
                    try
                    {
                        Assert(nested.IsOwned &&
                            Native.TransitionSuppression.ActiveLeaseCount(handle) == 2,
                            "A nested transition suppression lease did not share ownership.");
                    }
                    finally
                    {
                        nested.Dispose();
                    }
                    Assert(outer.IsOwned &&
                        Native.TransitionSuppression.ActiveLeaseCount(handle) == 1,
                        "Disposing a nested lease released the outer transition suppression owner.");

                    Assert(Native.TryMinimize(handle),
                        "Minimizing with transition suppression did not reach the minimized state.");
                    Assert(Native.TransitionSuppression.ActiveLeaseCount(handle) == 1,
                        "Minimize released the enclosing transition suppression owner.");
                    Assert(Native.TryRestore(handle),
                        "Restoring with transition suppression did not reach the normal state.");
                    Assert(Native.TransitionSuppression.ActiveLeaseCount(handle) == 1,
                        "Restore released the enclosing transition suppression owner.");

                    Native.Placement asynchronous;
                    Assert(Native.TryCapture(handle, out asynchronous),
                        "The asynchronous placement test could not capture the window state.");
                    asynchronous.Flags |= 4;
                    Assert(Native.TryRestorePlacement(handle, asynchronous),
                        "Windows rejected an asynchronous placement request.");
                    Assert(Native.TransitionSuppression.ActiveLeaseCount(handle) == 2,
                        "Asynchronous placement did not retain transition suppression past its return.");
                    Assert(Native.WaitForState(delegate
                    {
                        return Native.TransitionSuppression.ActiveLeaseCount(handle) == 1;
                    }, Native.TransitionSuppression.DeferredMaximumMilliseconds / 10 + 20, 10),
                        "Asynchronous placement did not release suppression after observing its state.");
                }
                finally
                {
                    outer.Dispose();
                    outer.Dispose();
                }

                Assert(!outer.IsOwned &&
                    Native.TransitionSuppression.ActiveLeaseCount(handle) == 0,
                    "Final transition suppression disposal left an owned lease active.");
                Assert(outer.ReleaseAttempts == 1 && outer.ReleasedBySet,
                    "Final transition suppression disposal did not make exactly one successful " +
                    "DwmSetWindowAttribute(FALSE) call: " + outer.ReleaseOutcome);

                var timerPath = new Native.TransitionSuppression(handle);
                var timerPolled = new ManualResetEvent(false);
                try
                {
                    Assert(timerPath.ActivatedBySet,
                        "The deferred timer constructor path could not activate suppression: " +
                        timerPath.ActivationOutcome);
                    Assert(Native.TransitionSuppression.DeferRelease(timerPath, delegate
                    {
                        timerPolled.Set();
                        return true;
                    }), "The deferred timer constructor path could not retain its lease.");
                    Assert(timerPolled.WaitOne(500),
                        "The safely initialized deferred timer did not run its polling callback.");
                    Assert(Native.WaitForState(delegate
                    {
                        return Native.TransitionSuppression.ActiveLeaseCount(handle) == 0;
                    }, 40, 10),
                        "The initialized deferred timer did not release its transition lease.");
                    Assert(timerPath.ReleasedBySet,
                        "The initialized deferred timer did not release through DWM: " +
                        timerPath.ReleaseOutcome);
                }
                finally
                {
                    timerPath.Dispose();
                    timerPolled.Dispose();
                }

                var bounded = new Native.TransitionSuppression(handle);
                Stopwatch elapsed = Stopwatch.StartNew();
                Assert(bounded.ActivatedBySet,
                    "The bounded async transition test could not activate suppression: " +
                    bounded.ActivationOutcome);
                Assert(Native.TransitionSuppression.DeferRelease(
                    bounded, delegate { return false; }),
                    "The bounded transition suppression lease could not be deferred.");
                Assert(Native.TransitionSuppression.ActiveLeaseCount(handle) == 1,
                    "The bounded async transition lease was not retained.");
                Assert(Native.WaitForState(delegate
                {
                    return Native.TransitionSuppression.ActiveLeaseCount(handle) == 0;
                }, Native.TransitionSuppression.DeferredMaximumMilliseconds / 10 + 40, 10),
                    "The bounded async transition lease did not expire.");
                elapsed.Stop();
                Assert(elapsed.ElapsedMilliseconds >=
                    Native.TransitionSuppression.DeferredMaximumMilliseconds - 25,
                    "The bounded async transition lease released before its maximum duration.");
                Assert(bounded.ReleasedBySet,
                    "The bounded async transition lease did not release through DWM: " +
                    bounded.ReleaseOutcome);
            }
            finally
            {
                window.Close();
                Pump();
            }
        }

        private static void TestTabReorder()
        {
            int finalIndex;
            Assert(TabReorder.TryFinalIndex(3, 0, 3, out finalIndex) && finalIndex == 2,
                "Dropping the first tab at the final boundary did not target the last slot.");
            Assert(TabReorder.TryFinalIndex(3, 2, 0, out finalIndex) && finalIndex == 0,
                "Dropping the last tab at the first boundary did not target the first slot.");
            Assert(TabReorder.TryFinalIndex(3, 1, 1, out finalIndex) && finalIndex == 1,
                "A middle-tab no-op drop did not retain its index.");
            Assert(!TabReorder.TryFinalIndex(3, 1, 4, out finalIndex),
                "An out-of-range drop boundary was accepted.");

            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Reorder A - Visual Studio Code",
                new Rectangle(work.Left + 60, work.Top + 65, 540, 340));
            TestWindow second = new TestWindow("Reorder B - Visual Studio Code",
                new Rectangle(work.Left + 125, work.Top + 105, 570, 370));
            TestWindow third = new TestWindow("Reorder C - Visual Studio Code",
                new Rectangle(work.Left + 190, work.Top + 145, 600, 400));
            try
            {
                Pump();
                var handles = new List<IntPtr> { first.Handle, second.Handle, third.Handle };
                var group = new ProjectGroup();
                group.Scan(handles);
                Project a = group.Projects[0];
                Project b = group.Projects[1];
                Project c = group.Projects[2];
                group.Select(b, false, false);

                var click = new DragGesture(4);
                Assert(click.Begin(true, true, new Point(20, 20), Point.Empty) &&
                    !click.Move(new Point(22, 21)) && click.End() && !click.Dragging,
                    "A below-threshold tab press was not classified as a click.");
                group.Select(c, false, false);
                Assert(group.Active == c, "A normal tab click no longer selected its project.");
                group.Select(b, false, false);

                Assert(group.Reorder(a, 2) && group.Projects.SequenceEqual(new[] { b, c, a }),
                    "The first tab could not be moved to the final position.");
                Assert(group.Active == b, "First-to-last reorder changed the active project.");
                Assert(group.Reorder(a, 0) && group.Projects.SequenceEqual(new[] { a, b, c }),
                    "The last tab could not be moved to the first position.");
                Assert(group.Active == b, "Last-to-first reorder changed the active project.");
                Assert(group.Reorder(b, 2) && group.Projects.SequenceEqual(new[] { a, c, b }),
                    "The middle tab could not be moved to the last position.");
                Assert(group.Active == b, "Moving the active middle tab changed its identity.");
                Assert(group.Reorder(b, 1) && group.Projects.SequenceEqual(new[] { a, b, c }),
                    "The active tab could not be returned to the middle.");

                Project[] beforeCancel = group.Projects.ToArray();
                var gesture = new DragGesture(4);
                Assert(gesture.Begin(true, true, new Point(10, 10), Point.Empty) &&
                    gesture.Move(new Point(18, 10)),
                    "The cancellation test gesture did not become active.");
                gesture.Cancel();
                Assert(group.Projects.SequenceEqual(beforeCancel),
                    "A cancelled drag mutated managed tab order.");
                Assert(!group.Reorder(a, -1) && group.Projects.SequenceEqual(beforeCancel),
                    "An invalid/cancelled drop mutated managed tab order.");

                Assert(group.Release(c), "The reorder test could not release an inactive project.");
                Assert(group.Reorder(a, 1) && group.Projects.SequenceEqual(new[] { b, a }),
                    "Managed tabs could not be reordered after a project release.");
                group.Scan(handles);
                Assert(!group.Projects.Contains(c) && group.Active == b,
                    "Reordering or scanning changed the released-project exclusion.");
                Assert(group.ReleaseAll().Count == 0, "Reordered native windows could not be restored.");
            }
            finally
            {
                first.Close();
                second.Close();
                third.Close();
                Pump();
            }
        }

        private static void TestDpiLayoutTransition()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("DPI A - Visual Studio Code",
                new Rectangle(work.Left + 60, work.Top + 65, 620, 380));
            TestWindow second = new TestWindow("DPI B - Visual Studio Code",
                new Rectangle(work.Left + 125, work.Top + 105, 620, 380));
            TestWindow third = new TestWindow("DPI C - Visual Studio Code",
                new Rectangle(work.Left + 190, work.Top + 145, 620, 380));
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            var handles = new List<IntPtr> { first.Handle, second.Handle, third.Handle };
            var strip = new TabStrip(delegate { return handles; }, launcher);
            try
            {
                strip.Show();
                Pump();
                ((System.Windows.Forms.Timer)GetField(strip, "timer")).Stop();
                var group = (ProjectGroup)GetField(strip, "group");
                group.Scan(handles, first.Handle);
                Project a = group.Projects.Single(item => item.Window == first.Handle);
                Project b = group.Projects.Single(item => item.Window == second.Handle);
                Project c = group.Projects.Single(item => item.Window == third.Handle);
                Assert(group.Reorder(c, 0), "The DPI test could not establish a custom tab order.");
                group.Select(a, false, false);
                Assert(group.Active == a, "The DPI test could not select its transition window.");
                Invoke(strip, "RebuildTabs");
                Invoke(strip, "PositionStripAtDpi", 96u);
                var tabs = (ToolStrip)GetField(strip, "tabs");
                var grip = (Label)GetField(strip, "grip");
                var menuButton = (Button)GetField(strip, "menuButton");
                tabs.PerformLayout();

                Project[] before = group.Projects.ToArray();
                Dictionary<Project, ToolStripButton> buttons =
                    tabs.Items.OfType<ToolStripButton>()
                        .Where(item => item.Tag is Project)
                        .ToDictionary(item => (Project)item.Tag);
                ToolStripButton plus = tabs.Items.OfType<ToolStripButton>()
                    .Single(item => item.Name == "newWindowTab");
                Font beforeFont = (Font)GetField(strip, "tabFont");

                Screen secondary = Screen.AllScreens.FirstOrDefault(
                    screen => screen.DeviceName != Screen.PrimaryScreen.DeviceName);
                if (secondary != null)
                {
                    Rectangle area = secondary.WorkingArea;
                    first.Bounds = new Rectangle(area.Left + Math.Min(40, area.Width / 10),
                        area.Top + Math.Min(100, area.Height / 8),
                        Math.Min(first.Width, area.Width), Math.Min(first.Height,
                            area.Height - ProjectGroup.StripHeightForDpi(
                                Native.GetDpiForWindow(first.Handle))));
                    for (int attempt = 0; attempt < 20 &&
                        Screen.FromRectangle(group.Body).DeviceName != secondary.DeviceName;
                        attempt++) Pump();
                    Assert(group.Active == a && group.Projects.SequenceEqual(before),
                        "A physical monitor transition changed project identity or tab order: " +
                        (group.Active == a) + ", " + group.Projects.SequenceEqual(before) + ".");
                    Assert(Screen.FromRectangle(group.Body).DeviceName == secondary.DeviceName &&
                        Screen.FromRectangle(strip.Bounds).DeviceName == secondary.DeviceName &&
                        strip.Left == group.Body.Left &&
                        Math.Abs(strip.Bottom - group.Body.Top) <= 1,
                        "The strip did not track the active body in physical coordinates " +
                        "on the other monitor.");
                    foreach (Project project in before)
                        Assert(Object.ReferenceEquals(buttons[project],
                            tabs.Items.OfType<ToolStripButton>().Single(
                                item => Object.ReferenceEquals(item.Tag, project))),
                            "A physical monitor transition recreated a surviving project tab.");
                }

                Invoke(strip, "PositionStripAtDpi", 144u);
                tabs.PerformLayout();
                TabStripLayout high = TabStripLayout.ForDpi(144);
                Assert(strip.Height == high.StripHeight &&
                    grip.Height == high.StripHeight &&
                    tabs.Height == high.StripHeight &&
                    menuButton.Height == high.StripHeight &&
                    menuButton.Width == high.StripHeight + high.MenuButtonExtraWidth,
                    "The 150-percent layout did not apply one consistent strip geometry.");
                Assert(buttons[a].Padding.Left == high.ProjectHorizontalPadding &&
                    plus.Padding.Left == high.NewWindowHorizontalPadding &&
                    buttons[a].Margin == high.ProjectMargin,
                    "Tab padding and margins stayed in the wrong DPI coordinate space.");
                Assert(!Object.ReferenceEquals(beforeFont, GetField(strip, "tabFont")) &&
                    tabs.Font.SizeInPoints == 9F && tabs.Font.Unit == GraphicsUnit.Point,
                    "A monitor transition reused a stale font object or changed its point size: " +
                    Object.ReferenceEquals(beforeFont, GetField(strip, "tabFont")) + ", " +
                    tabs.Font.SizeInPoints + " " + tabs.Font.Unit + ".");
                Assert(group.Active != null && group.Projects.SequenceEqual(before),
                    "A DPI layout transition changed the active project or managed order.");
                Project[] displayed = tabs.Items.OfType<ToolStripButton>()
                    .Where(item => item.Tag is Project)
                    .Select(item => (Project)item.Tag).ToArray();
                Assert(displayed.SequenceEqual(before),
                    "The displayed tab order diverged from managed project identity.");
                foreach (Project project in before)
                    Assert(Object.ReferenceEquals(
                        buttons[project], tabs.Items.OfType<ToolStripButton>()
                            .Single(item => Object.ReferenceEquals(item.Tag, project))),
                        "A DPI transition recreated or retagged a surviving project tab.");
                ToolStripButton hitTarget = buttons[b];
                Point hit = new Point(hitTarget.Bounds.Left + hitTarget.Bounds.Width / 2,
                    hitTarget.Bounds.Top + hitTarget.Bounds.Height / 2);
                Assert(tabs.GetItemAt(hit) == hitTarget,
                    "A high-DPI tab's client hit target did not map back to its project.");

                var gesture = (DragGesture)GetField(strip, "tabDrag");
                Assert(gesture.Threshold == high.DragThreshold &&
                    gesture.Begin(true, true, tabs.PointToScreen(hit), Point.Empty) &&
                    gesture.PointerPending,
                    "The high-DPI drag threshold or coordinate-space press state was wrong.");
                Project[] beforeRevert = group.Projects.ToArray();
                Invoke(strip, "PositionStripAtDpi", 96u);
                Assert(!gesture.PointerPending && !gesture.Dragging &&
                    gesture.Threshold == TabStripLayout.ForDpi(96).DragThreshold &&
                    group.Projects.SequenceEqual(beforeRevert),
                    "Crossing DPI canceled neither stale input safely nor preserved tab order.");

                Assert(group.Reorder(a, 2), "The DPI test could not reorder after a transition.");
                Invoke(strip, "RebuildTabs");
                tabs.PerformLayout();
                Project[] afterReorder = group.Projects.ToArray();
                Assert(tabs.Items.OfType<ToolStripButton>()
                    .Where(item => item.Tag is Project)
                    .Select(item => (Project)item.Tag)
                    .SequenceEqual(afterReorder),
                    "Rebuilding after a DPI transition lost the requested tab order.");
                foreach (Project project in afterReorder)
                    Assert(Object.ReferenceEquals(buttons[project],
                        tabs.Items.OfType<ToolStripButton>().Single(
                            item => Object.ReferenceEquals(item.Tag, project))) &&
                        !buttons[project].IsDisposed,
                        "An ordinary tab rebuild disposed or replaced a surviving project item.");
            }
            finally
            {
                if (!strip.IsDisposed) strip.Dispose();
                first.Close();
                second.Close();
                third.Close();
                Pump();
            }
        }

        private static void TestTabDragEventRouting()
        {
            const int wmMouseMove = 0x0200;
            const int wmLeftButtonDown = 0x0201;
            const int wmLeftButtonUp = 0x0202;
            const int mouseButtonLeft = 0x0001;
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher);
            Exception routingFailure = null;
            try
            {
                var tabs = (ToolStrip)GetField(strip, "tabs");
                var gesture = (DragGesture)GetField(strip, "tabDrag");
                var button = new ToolStripButton("Routing tab");
                int itemMoves = 0;
                int itemUps = 0;
                int selections = 0;
                button.MouseMove += delegate { itemMoves++; };
                button.MouseUp += delegate { itemUps++; };
                button.Click += delegate
                {
                    if (!(bool)GetField(strip, "suppressNextTabClick")) selections++;
                };
                tabs.Items.Add(button);
                strip.Shown += delegate
                {
                    try
                    {
                        tabs.PerformLayout();
                        Point item = new Point(button.Bounds.Left + button.Bounds.Width / 2,
                            button.Bounds.Top + button.Bounds.Height / 2);
                        Assert(button.Bounds.Contains(item),
                            "The event-routing test tab did not have a hittable item.");
                        Point start = tabs.PointToScreen(item);
                        Assert(gesture.Begin(true, true, start, Point.Empty),
                            "The control-level routing test could not begin a tab gesture.");
                        SendMessage(tabs.Handle, wmLeftButtonDown, (IntPtr)mouseButtonLeft,
                            MouseLParam(item));
                        SendMessage(tabs.Handle, wmMouseMove, (IntPtr)mouseButtonLeft,
                            MouseLParam(new Point(item.X + 5, item.Y)));

                        Assert(itemMoves == 1 && gesture.Dragging &&
                            (bool)GetField(strip, "suppressNextTabClick"),
                            "An item-level mouse move did not reach the tab drag route or suppress its click.");
                        Assert(tabs.Capture,
                            "Crossing the tab drag threshold did not capture subsequent messages.");
                        SendMessage(tabs.Handle, wmLeftButtonUp, IntPtr.Zero,
                            MouseLParam(new Point(item.X + 5, item.Y)));
                        Assert(!gesture.PointerPending && !gesture.Dragging && itemUps == 1,
                            "An item-level mouse up did not end the routed tab drag.");
                        Assert(selections == 0,
                            "The drag-up click selected a tab instead of being suppressed.");

                        SetField(strip, "suppressNextTabClick", false);
                        Assert(gesture.Begin(true, true, start, Point.Empty),
                            "The captured-routing test could not begin a second tab gesture.");
                        SendMessage(tabs.Handle, wmLeftButtonDown, (IntPtr)mouseButtonLeft,
                            MouseLParam(item));
                        SendMessage(tabs.Handle, wmMouseMove, (IntPtr)mouseButtonLeft,
                            MouseLParam(new Point(item.X + 5, item.Y)));
                        Assert(tabs.Capture,
                            "The second tab drag was not captured for an outside movement test.");
                        Point outside = new Point(tabs.ClientSize.Width + 40,
                            tabs.ClientSize.Height + 40);
                        SendMessage(tabs.Handle, wmMouseMove, (IntPtr)mouseButtonLeft,
                            MouseLParam(outside));
                        SendMessage(tabs.Handle, wmLeftButtonUp, IntPtr.Zero,
                            MouseLParam(outside));
                        Assert(!gesture.PointerPending && !gesture.Dragging && !tabs.Capture,
                            "A captured mouse up outside the ToolStrip did not end the tab drag.");

                        SetField(strip, "suppressNextTabClick", false);
                        int beforeItemMoves = itemMoves;
                        int beforeItemUps = itemUps;
                        Assert(gesture.Begin(true, true, start, Point.Empty),
                            "The click-routing test could not begin a third tab gesture.");
                        SendMessage(tabs.Handle, wmLeftButtonDown, (IntPtr)mouseButtonLeft,
                            MouseLParam(item));
                        SendMessage(tabs.Handle, wmMouseMove, (IntPtr)mouseButtonLeft,
                            MouseLParam(new Point(item.X + 2, item.Y)));
                        Assert(!gesture.Dragging &&
                            !(bool)GetField(strip, "suppressNextTabClick") &&
                            itemMoves == beforeItemMoves + 1,
                            "Below-threshold item movement started a drag or suppressed the click.");
                        SendMessage(tabs.Handle, wmLeftButtonUp, IntPtr.Zero,
                            MouseLParam(new Point(item.X + 2, item.Y)));
                        Assert(itemUps == beforeItemUps + 1 && selections == 1,
                            "A below-threshold tab click was not delivered normally.");
                    }
                    catch (Exception error)
                    {
                        routingFailure = error;
                    }
                    finally
                    {
                        strip.Close();
                    }
                };
                Application.Run(strip);
                if (routingFailure != null) throw routingFailure;
            }
            finally
            {
                strip.Dispose();
                Pump();
            }
        }

        private static void TestHelpMenu()
        {
            Form helpOwner = null;
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher,
                delegate(Form owner) { helpOwner = owner; });
            try
            {
                var menu = (ContextMenuStrip)GetField(strip, "menu");
                ToolStripMenuItem help = menu.Items.OfType<ToolStripMenuItem>().Single(
                    item => item.Text.StartsWith("Help - ", StringComparison.Ordinal));
                Assert(help.ToolTipText.IndexOf("built-in",
                    StringComparison.OrdinalIgnoreCase) >= 0,
                    "The Help menu item did not describe the built-in guide.");
                help.PerformClick();
                Assert(object.ReferenceEquals(helpOwner, strip),
                    "The Help menu item did not open the popup for the tab strip.");
                Assert(HelpDialog.UserGuideText.IndexOf("COMMON CONTROLS",
                    StringComparison.Ordinal) >= 0 &&
                    HelpDialog.UserGuideText.IndexOf("TROUBLESHOOTING",
                        StringComparison.Ordinal) >= 0,
                    "The Help popup omitted end-user controls or troubleshooting.");
                using (var dialog = new HelpDialog())
                {
                    Assert(dialog.Text == "VSCTabs Help",
                        "The built-in Help popup did not have an end-user title.");
                    dialog.Show();
                    Assert(!dialog.Modal && dialog.Visible,
                        "The Help popup blocked access to the tab strip.");
                    Button close = dialog.Controls.Find("helpCloseButton", true)
                        .OfType<Button>().Single();
                    close.PerformClick();
                    Pump();
                    Assert(!dialog.Visible || dialog.IsDisposed,
                        "The Help popup Close button did not close the modeless window.");
                }
            }
            finally
            {
                strip.Dispose();
                Pump();
            }
        }

        private static void TestHelpSelectionAndActivation()
        {
            const int wmChar = 0x0102;
            const int emGetFirstVisibleLine = 0x00ce;
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            using (var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher))
            {
                strip.Show();
                Pump();
                Invoke(strip, "ShowHelpDialog");
                Pump();
                var dialog = (HelpDialog)GetField(strip, "helpDialog");
                TextBox guide = HelpGuide(dialog);
                Button close = HelpClose(dialog);
                Assert(guide.SelectionLength == 0,
                    "Opening Help selected the guide before the user selected any text.");
                Assert(close.Focused,
                    "Opening Help did not give initial keyboard focus to Close.");
                Assert(PreprocessKey(close, Keys.Tab), "Tab was not handled from Close.");
                Pump();
                Assert(guide.Focused, "Tab from Close did not focus the guide.");
                Assert(PreprocessKey(guide, Keys.Tab), "Tab was not handled from the guide.");
                Pump();
                Assert(close.Focused, "Tab from the guide did not return to Close.");

                guide.Focus();
                guide.SelectAll();
                Assert(guide.ShortcutsEnabled && guide.SelectedText == guide.Text,
                    "The read-only guide did not allow selecting all text for copying.");
                string text = guide.Text;
                SendMessage(guide.Handle, wmChar, (IntPtr)'X', IntPtr.Zero);
                Assert(guide.Text == text, "Typing changed the read-only guide.");
                int start = guide.Text.IndexOf("TROUBLESHOOTING", StringComparison.Ordinal);
                guide.Select(start, 30);
                guide.ScrollToCaret();
                Pump();
                IntPtr firstLine = SendMessage(guide.Handle, emGetFirstVisibleLine,
                    IntPtr.Zero, IntPtr.Zero);
                Assert(firstLine.ToInt32() > 0, "The guide did not scroll to the selection.");
                strip.Activate();
                Pump();
                Assert(!dialog.ContainsFocus,
                    "The reactivation test did not first move focus away from Help.");
                Invoke(strip, "ShowHelpDialog");
                Pump();
                Assert(object.ReferenceEquals(dialog, GetField(strip, "helpDialog")) &&
                    strip.OwnedForms.Count(form => form is HelpDialog) == 1 &&
                    !dialog.Modal && dialog.Visible,
                    "Reopening Help did not reuse the existing modeless, owned dialog.");
                Assert(guide.SelectionStart == start && guide.SelectionLength == 30 &&
                    SendMessage(guide.Handle, emGetFirstVisibleLine,
                        IntPtr.Zero, IntPtr.Zero) == firstLine,
                    "Reactivating Help changed the user's selection or scroll position.");
                close.PerformClick();
                Pump();
                Assert(GetField(strip, "helpDialog") == null,
                    "Closing Help did not release the tab strip's dialog reference.");
            }
            Pump();
        }

        private static void TestHelpLayout()
        {
            using (var dialog = new HelpDialog())
            {
                dialog.Show();
                Pump();
                AssertHelpLayout(dialog, "default layout");
            }
            foreach (float scale in new[] { 1F, 1.25F, 1.5F, 2F })
            {
                using (var font = new Font(SystemFonts.MessageBoxFont.FontFamily,
                    SystemFonts.MessageBoxFont.SizeInPoints * scale * 1.25F,
                    SystemFonts.MessageBoxFont.Style))
                using (var dialog = new HelpDialog())
                {
                    dialog.Font = font;
                    dialog.Scale(new SizeF(scale, scale));
                    dialog.Show();
                    Pump();
                    string scenario = scale.ToString("0.##") + "x manual scale / larger font";
                    Assert(Screen.FromControl(dialog).WorkingArea.Contains(dialog.Bounds),
                        scenario + ": the initial Help window extended beyond the working area.");
                    AssertHelpLayout(dialog, scenario);
                    dialog.Size = new Size((int)(360 * scale), (int)(280 * scale));
                    Pump();
                    AssertHelpLayout(dialog, scenario + " / compact window");
                }
            }
            Pump();
        }

        private static void AssertHelpLayout(HelpDialog dialog, string scenario)
        {
            Button close = HelpClose(dialog);
            TextBox guide = HelpGuide(dialog);
            Assert(close.Visible && close.Width > 0 && close.Height > 0,
                scenario + ": Close was not visible.");
            Rectangle bounds = close.Parent.RectangleToScreen(close.Bounds);
            for (Control parent = close.Parent; parent != null; parent = parent.Parent)
            {
                Assert(parent.RectangleToScreen(parent.ClientRectangle).Contains(bounds),
                    scenario + ": Close " + bounds + " was clipped by " +
                    parent.GetType().Name + " " +
                    parent.RectangleToScreen(parent.ClientRectangle) + ".");
            }
            Size text = TextRenderer.MeasureText(close.Text, close.Font, Size.Empty,
                TextFormatFlags.SingleLine);
            Assert(close.ClientSize.Width >= text.Width && close.ClientSize.Height >= text.Height,
                scenario + ": the Close button's client area clipped its label.");
            Assert(guide.Visible && guide.ClientSize.Height >= guide.Font.Height * 2 &&
                guide.RectangleToScreen(guide.ClientRectangle).Bottom <= bounds.Top,
                scenario + ": the guide lost its readable area or overlapped Close.");
        }

        private static void TestHelpKeyboard()
        {
            foreach (Keys key in new[] { Keys.Enter, Keys.Escape })
            {
                foreach (bool focusGuide in new[] { false, true })
                {
                    using (var dialog = new HelpDialog())
                    {
                        dialog.Show();
                        Pump();
                        Control target = focusGuide ? (Control)HelpGuide(dialog) : HelpClose(dialog);
                        Assert(target.Focus(), "Could not focus the Help keyboard test target.");
                        Assert(PreprocessKey(target, key),
                            key + " was not handled with " + target.GetType().Name + " focused.");
                        Pump();
                        Assert(dialog.IsDisposed || !dialog.Visible,
                            key + " did not close the modeless Help window from " +
                            target.GetType().Name + ".");
                    }
                }
            }
        }

        private static TextBox HelpGuide(HelpDialog dialog)
        {
            return dialog.Controls.OfType<TableLayoutPanel>().Single()
                .Controls.OfType<TextBox>().Single();
        }

        private static Button HelpClose(HelpDialog dialog)
        {
            return dialog.Controls.Find("helpCloseButton", true).OfType<Button>().Single();
        }

        private static bool PreprocessKey(Control target, Keys key)
        {
            Message message = Message.Create(target.Handle, 0x0100, (IntPtr)key, IntPtr.Zero);
            return target.PreProcessMessage(ref message);
        }

        private static void TestNoActiveStripHeight()
        {
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\VSCTabs Layout Test\Local AppData",
                @"C:\VSCTabs Layout Test\Program Files",
                @"C:\VSCTabs Layout Test\Program Files (x86)");
            var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher);
            try
            {
                strip.Show();
                Pump();
                var grip = (Label)GetField(strip, "grip");
                var tabs = (ToolStrip)GetField(strip, "tabs");
                var menuButton = (Button)GetField(strip, "menuButton");
                var plus = tabs.Items.OfType<ToolStripButton>().Single(
                    item => item.AccessibleName == "New VS Code window");

                strip.Height = 72;
                grip.Height = 72;
                tabs.Height = 72;
                menuButton.Height = 72;
                Invoke(strip, "PositionStrip");
                strip.PerformLayout();

                int height = TabStripLayout.ForDpi(
                    Native.GetDpiForWindow(strip.Handle)).StripHeight;
                Assert(strip.Height == height &&
                    grip.Height == height && tabs.Height == height &&
                    menuButton.Height == height,
                    "The no-active strip retained a prior high-DPI form or control height: " +
                    height + ", form " + strip.Height + ", grip " + grip.Height +
                    ", tabs " + tabs.Height + ", menu " + menuButton.Height + ".");
                Assert(tabs.ClientRectangle.Contains(plus.Bounds),
                    "The no-active new-window item was not fully contained by the strip.");
                Assert(tabs.Right == menuButton.Left &&
                    menuButton.Right == strip.ClientSize.Width,
                    "The no-active group menu was not right-aligned beside the tab row.");
            }
            finally
            {
                strip.Close();
                Pump();
                strip.Dispose();
                Pump();
            }
        }

        private static void TestNewWindowButton()
        {
            string localApplicationData = @"C:\VSCTabs Button Test\Local AppData";
            string programFiles = @"C:\VSCTabs Button Test\Program Files";
            string stablePath = Path.Combine(localApplicationData, "Programs",
                "Microsoft VS Code", "Code.exe");
            string customPath = @"C:\VSCTabs Button Test\Portable\Code Portable.exe";
            int starts = 0;
            bool launchSucceeds = true;
            ProcessStartInfo started = null;
            var launcher = new VsCodeLauncher(new TestExecutableStore(new[] { customPath }),
                delegate(string path)
                {
                    return String.Equals(path, stablePath, StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(path, customPath, StringComparison.OrdinalIgnoreCase);
                },
                delegate(string path) { return true; },
                delegate(ProcessStartInfo start)
                {
                    starts++;
                    started = start;
                    return launchSucceeds;
                },
                localApplicationData, programFiles, programFiles + " (x86)");
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            var projectWindow = new TestWindow("Launch focus - Visual Studio Code",
                new Rectangle(work.Left + 100, work.Top + 80, 560, 350));
            var handles = new List<IntPtr> { projectWindow.Handle };
            var strip = new TabStrip(delegate { return handles; }, launcher);
            try
            {
                strip.Show();
                Pump();
                var group = (ProjectGroup)GetField(strip, "group");
                group.Scan(handles, projectWindow.Handle);
                Invoke(strip, "RebuildTabs");
                Invoke(strip, "PositionStrip");
                Assert(group.Active != null,
                    "The launch menu test could not establish an active project.");
                var tabs = (ToolStrip)GetField(strip, "tabs");
                ToolStripButton plus = tabs.Items.OfType<ToolStripButton>().Single(
                    item => item.AccessibleName == "New VS Code window");
                ToolStripButton projectTab = tabs.Items.OfType<ToolStripButton>().Single(
                    item => item.Tag is Project);
                var menuButton = (Button)GetField(strip, "menuButton");
                tabs.PerformLayout();
                Assert(plus.AccessibleName == "New VS Code window",
                    "The new-window button did not expose an accessible name.");
                Assert(tabs.Items[tabs.Items.IndexOf(plus) - 1] == projectTab &&
                    plus.Overflow == ToolStripItemOverflow.Never &&
                    tabs.ClientRectangle.Contains(plus.Bounds),
                    "The plus button was not placed as a visible non-overflowing item after the tabs.");
                Assert(tabs.Right == menuButton.Left &&
                    menuButton.Right == strip.ClientSize.Width,
                    "The plus tab row was not directly adjacent to the far-right group menu.");

                plus.PerformClick();
                Pump();
                var launchMenu = (ContextMenuStrip)GetField(strip, "launchMenu");
                Assert(launchMenu.Visible,
                    "Clicking the plus button did not show the launch menu.");
                ToolStripMenuItem stable = launchMenu.Items.OfType<ToolStripMenuItem>().Single(
                    item => item.Text == "Visual Studio Code");
                ToolStripMenuItem custom = launchMenu.Items.OfType<ToolStripMenuItem>().Single(
                    item => item.Text == "Custom VS Code - Code Portable");
                Assert(stable != null && custom.ToolTipText == customPath,
                    "The plus launch menu did not include the detected Stable edition.");
                string[] stableCommands = stable.DropDownItems.OfType<ToolStripMenuItem>()
                    .Select(item => item.Text).ToArray();
                Assert(stableCommands.SequenceEqual(new[]
                    {
                        "New Window",
                        "Open Folder..."
                    }),
                    "The detected edition submenu did not contain its New Window and Open Folder actions.");
                Assert(launchMenu.Items.OfType<ToolStripMenuItem>().Any(
                    item => item.Text == "Choose custom VS Code executable..."),
                    "The launch menu omitted its custom executable chooser.");

                ToolStripMenuItem newWindow = stable.DropDownItems
                    .OfType<ToolStripMenuItem>().Single(item => item.Text == "New Window");
                launchMenu.Close();
                newWindow.PerformClick();
                Assert(Native.TryFocus(strip.Handle),
                    "The successful launch race test could not make the strip the foreground owner.");
                Pump();
                Assert(starts == 1 && started != null && started.FileName == stablePath &&
                    started.Arguments == "--new-window",
                    "The New Window action did not call the injected launcher successfully.");
                Assert(Native.GetForegroundWindow() == strip.Handle,
                    "A successful New Window launch restored the old project's focus after menu close.");

                launchSucceeds = false;
                plus.PerformClick();
                Pump();
                stable = launchMenu.Items.OfType<ToolStripMenuItem>().Single(
                    item => item.Text == "Visual Studio Code");
                newWindow = stable.DropDownItems.OfType<ToolStripMenuItem>().Single(
                    item => item.Text == "New Window");
                launchMenu.Close();
                newWindow.PerformClick();
                Assert(Native.TryFocus(strip.Handle),
                    "The failed launch race test could not make the strip the foreground owner.");
                Pump();
                Assert(starts == 2 && Native.GetForegroundWindow() == projectWindow.Handle,
                    "A failed New Window launch did not restore the old project's focus.");

                plus.PerformClick();
                Pump();
                Assert(launchMenu.Visible,
                    "The plus button could not reopen the launch menu after a failed launch.");
                launchMenu.Close();
                Assert(Native.TryFocus(strip.Handle),
                    "The cancelled launch test could not make the strip the foreground owner.");
                Pump();
                Assert(Native.GetForegroundWindow() == projectWindow.Handle,
                    "Cancelling the launch menu did not restore the old project's focus.");
            }
            finally
            {
                ((ContextMenuStrip)GetField(strip, "launchMenu")).Close();
                strip.Close();
                Pump();
                strip.Dispose();
                Pump();
                projectWindow.Close();
                Pump();
            }
        }

        private static void TestWindowLocationMonitor()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow window = new TestWindow("Location event - Visual Studio Code",
                new Rectangle(work.Left + 80, work.Top + 85, 560, 350));
            Native.WindowLocationMonitor monitor = null;
            try
            {
                Pump();
                IntPtr handle = window.Handle;
                int events = 0;
                monitor = new Native.WindowLocationMonitor(delegate(IntPtr moved)
                {
                    if (moved == handle) events++;
                });
                Assert(monitor.Started, "The Win32 window-location monitor did not start.");

                int before = events;
                window.Bounds = new Rectangle(window.Left + 24, window.Top + 18,
                    window.Width, window.Height);
                for (int attempt = 0; attempt < 20 && events == before; attempt++)
                    Pump();
                Assert(events > before,
                    "Moving a window did not deliver an EVENT_OBJECT_LOCATIONCHANGE callback.");

                monitor.Dispose();
                Assert(!monitor.Started, "Disposing the location monitor did not unhook it.");
                Pump();
                int afterDispose = events;
                window.Bounds = new Rectangle(window.Left + 16, window.Top,
                    window.Width, window.Height);
                for (int attempt = 0; attempt < 3; attempt++) Pump();
                Assert(events == afterDispose,
                    "A disposed location monitor continued reporting window movement.");
            }
            finally
            {
                if (monitor != null) monitor.Dispose();
                window.Close();
                Pump();
            }
        }

        private static object GetField(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert(field != null, "The event-routing test could not find field " + name + ".");
            return field.GetValue(target);
        }

        private static object Invoke(object target, string name, params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert(method != null, "The UI test could not find method " + name + ".");
            return method.Invoke(target, arguments);
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert(field != null, "The event-routing test could not set field " + name + ".");
            field.SetValue(target, value);
        }

        private static IntPtr MouseLParam(Point location)
        {
            int x = location.X & 0xffff;
            int y = location.Y & 0xffff;
            return new IntPtr(x | (y << 16));
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr handle, int message,
            IntPtr wParam, IntPtr lParam);

        private static bool BoundsEqual(Rectangle first, Rectangle second, int tolerance)
        {
            return Math.Abs(first.Left - second.Left) <= tolerance &&
                Math.Abs(first.Top - second.Top) <= tolerance &&
                Math.Abs(first.Right - second.Right) <= tolerance &&
                Math.Abs(first.Bottom - second.Bottom) <= tolerance;
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static void Pump()
        {
            Application.DoEvents();
            Thread.Sleep(40);
            Application.DoEvents();
        }

        private sealed class TestWindow : Form
        {
            internal TestWindow(string title, Rectangle bounds)
            {
                Text = title;
                StartPosition = FormStartPosition.Manual;
                FormBorderStyle = FormBorderStyle.Sizable;
                ShowInTaskbar = false;
                WindowState = FormWindowState.Normal;
                Bounds = bounds;
                Show();
            }
        }

        private sealed class TestExecutableStore : IVsCodeExecutableStore
        {
            internal string[] Paths;
            internal int Saves;
            internal bool ThrowOnSave;

            internal TestExecutableStore(string[] paths)
            {
                Paths = paths == null ? new string[0] : paths.ToArray();
            }

            public string[] Load()
            {
                return Paths.ToArray();
            }

            public void Save(string[] paths)
            {
                if (ThrowOnSave) throw new IOException("Injected settings write failure.");
                Paths = paths.ToArray();
                Saves++;
            }
        }

        private sealed class TestStartupRegistrationStore : IStartupRegistrationStore
        {
            internal string CommandLine;
            internal int ReadAttempts;
            internal int WriteAttempts;
            internal int DeleteAttempts;
            internal bool FailRead;
            internal bool FailWrite;
            internal bool FailDelete;

            public bool TryRead(out string commandLine, out string error)
            {
                ReadAttempts++;
                commandLine = CommandLine;
                error = FailRead ? "Injected startup read failure." : null;
                return !FailRead;
            }

            public bool TryWrite(string value, out string error)
            {
                WriteAttempts++;
                error = FailWrite ? "Injected startup write failure." : null;
                if (FailWrite) return false;
                CommandLine = value;
                return true;
            }

            public bool TryDelete(out string error)
            {
                DeleteAttempts++;
                error = FailDelete ? "Injected startup delete failure." : null;
                if (FailDelete) return false;
                CommandLine = null;
                return true;
            }
        }

        private sealed class TestTraySettingsStore : ITraySettingsStore
        {
            internal bool Enabled;
            internal int ReadAttempts;
            internal int WriteAttempts;
            internal bool FailRead;
            internal bool FailWrite;

            public bool TryRead(out bool enabled, out string error)
            {
                ReadAttempts++;
                enabled = Enabled;
                error = FailRead ? "Injected tray setting read failure." : null;
                return !FailRead;
            }

            public bool TryWrite(bool enabled, out string error)
            {
                WriteAttempts++;
                error = FailWrite ? "Injected tray setting write failure." : null;
                if (FailWrite) return false;
                Enabled = enabled;
                return true;
            }
        }
    }
}
