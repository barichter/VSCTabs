using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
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
            if (args != null && args.Length == 1 && args[0] == StartupArguments.TraySwitch &&
                !String.IsNullOrEmpty(Environment.GetEnvironmentVariable("VSCTABS_STARTUP_TEST_MARKER")))
            {
                string marker = Environment.GetEnvironmentVariable("VSCTABS_STARTUP_TEST_MARKER");
                string temporary = marker + ".tmp";
                File.WriteAllText(temporary, "started");
                File.Move(temporary, marker);
                return 0;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Run("drag gesture threshold, cancellation, and source exclusion", TestDragGesture);
            Run("tab release preserves active selection, exclusion, and failure warnings", TestTabRelease);
            Run("right-click tab menu releases the captured project", TestTabMenuRelease);
            Run("VS Code discovery, custom storage, arguments, and launch failures", TestVsCodeLauncher);
            Run("custom VS Code executable identity is persisted and verified",
                TestCustomExecutableIdentity);
            Run("custom VS Code executable paths are protected and local",
                TestCustomExecutablePathPolicy);
            Run("legacy custom executable registry state migrates without implicit trust",
                TestCustomExecutableRegistryCompatibility);
            Run("tray launch detection and current-user startup registration", TestStartupRegistration);
            Run("unsafe VSCTabs startup is denied and removable", TestUnsafeStartupUi);
            Run("the group menu exposes and synchronizes Windows startup without tray access",
                TestGroupStartupControl);
            Run("approved unsigned startup pins and verifies the exact executable",
                TestVerifiedStartup);
            Run("stable startup verification rejects changed and case-tampered commands",
                TestStartupVerificationState);
            Run("legacy startup verifier upgrades only on manual opening",
                TestLegacyStartupMigration);
            Run("legacy startup migration refuses changed, tampered, foreign, and missing entries",
                TestLegacyStartupMigrationGuards);
            Run("legacy startup migration preserves raced and failed writes",
                TestLegacyStartupMigrationWriteFailures);
            Run("transient executable reads preserve an existing startup approval",
                TestStartupVerificationFailure);
            Run("startup wrapper distinguishes changed, locked, and missing executables",
                TestStartupVerificationWrapperFailures);
            Run("startup wrapper retries a transient lock and launches after it clears",
                TestStartupVerificationRetryRecovery);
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
            Run("cross-monitor group drag survives queued location and timer updates",
                TestCrossMonitorGroupDrag);
            Run("group and idle strip drags stay on physical destination monitors",
                TestPhysicalGroupDragBetweenMonitors);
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
            string secondCustom = Path.Combine(root, "Second Portable", "Code.exe");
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
            string secondIdentity = new string('1', 64);
            var identities = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            identities[secondCustom] = secondIdentity;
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
                programFilesX86,
                delegate(string path)
                {
                    string identity;
                    identities.TryGetValue(path, out identity);
                    return identity;
                },
                delegate(string path) { return null; });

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

            files.Add(secondCustom);
            VsCodeEdition added;
            string error;
            Assert(launcher.TryAddCustom(secondCustom, out added, out error),
                "A valid custom executable could not be added: " + error);
            Assert(added.Kind == VsCodeEditionKind.Custom && store.Paths.Length == 2 &&
                store.Paths.Contains(secondCustom),
                "A custom executable was not persisted through the injected store.");

            identities[secondCustom] = new string('2', 64);
            Assert(launcher.TryAddCustom(secondCustom, out added, out error),
                "Reselecting a custom executable did not refresh its identity: " + error);
            Assert(store.GetIdentity(secondCustom) == new string('2', 64),
                "Reselecting a custom path kept its previous persisted identity.");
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
                localApplicationData, programFiles, programFilesX86,
                delegate(string path) { return new string('3', 64); },
                delegate(string path) { return null; });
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

        private static void TestCustomExecutableIdentity()
        {
            string customPath = @"C:\VSCTabs Identity Test\Code Portable.exe";
            string approvedIdentity = new string('A', 64);
            string currentIdentity = approvedIdentity;
            var store = new TestExecutableStore(new[]
            {
                new VsCodeExecutableSetting(customPath, approvedIdentity)
            });
            int starts = 0;
            int identityReads = 0;
            var launcher = new VsCodeLauncher(store,
                delegate(string path)
                {
                    return String.Equals(path, customPath, StringComparison.OrdinalIgnoreCase);
                },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { starts++; return true; },
                @"C:\Identity Local", @"C:\Identity Program Files",
                @"C:\Identity Program Files (x86)",
                delegate(string path)
                {
                    identityReads++;
                    return currentIdentity;
                },
                delegate(string path) { return null; });

            VsCodeEdition custom = launcher.Discover().Single(
                edition => edition.Kind == VsCodeEditionKind.Custom);
            string error;
            int identityReadsBeforeStableCheck = identityReads;
            Assert(launcher.TryLaunchNewWindow(custom, out error) && starts == 1 &&
                identityReads == identityReadsBeforeStableCheck + 1,
                "An approved custom executable identity did not launch: " + error);

            currentIdentity = new string('B', 64);
            Assert(!launcher.TryLaunchNewWindow(custom, out error) && starts == 1 &&
                error.IndexOf("changed", StringComparison.OrdinalIgnoreCase) >= 0 &&
                error.IndexOf("Choose it again", StringComparison.OrdinalIgnoreCase) >= 0,
                "A replaced custom executable was launched or did not give recovery guidance.");
            var mismatchWarnings = new List<string>();
            using (var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher,
                null, new StartupRegistration(new TestStartupRegistrationStore(),
                    @"C:\Identity VSCTabs\VSCTabs.exe",
                    delegate(string path) { return null; }), new TestTraySettingsStore(),
                delegate(string message) { mismatchWarnings.Add(message); }, false))
            {
                strip.CreateControl();
                Invoke(strip, "LaunchNewWindow", custom);
                Assert(starts == 1 && mismatchWarnings.Count == 1 &&
                    mismatchWarnings[0].IndexOf("changed",
                        StringComparison.OrdinalIgnoreCase) >= 0,
                    "A custom identity mismatch was not surfaced through the UI warning path.");
            }

            VsCodeEdition reselected;
            Assert(launcher.TryAddCustom(customPath, out reselected, out error) &&
                store.GetIdentity(customPath) == currentIdentity,
                "Reselecting a replaced executable did not update its identity: " + error);
            Assert(launcher.TryLaunchNewWindow(reselected, out error) && starts == 2,
                "A reselected custom executable could not launch: " + error);

            var legacyStore = new TestExecutableStore(new[] { customPath });
            int legacyStarts = 0;
            var warnings = new List<string>();
            var legacyLauncher = new VsCodeLauncher(legacyStore,
                delegate(string path)
                {
                    return String.Equals(path, customPath, StringComparison.OrdinalIgnoreCase);
                },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { legacyStarts++; return true; },
                @"C:\Legacy Local", @"C:\Legacy Program Files",
                @"C:\Legacy Program Files (x86)",
                delegate(string path) { return currentIdentity; },
                delegate(string path) { return null; });
            legacyLauncher.Warning = delegate(string warning) { warnings.Add(warning); };
            VsCodeEdition unverified = legacyLauncher.Discover().Single();
            Assert(!legacyLauncher.TryLaunchNewWindow(unverified, out error) &&
                legacyStarts == 0 && warnings.Count == 1 &&
                error.IndexOf("identity-verified", StringComparison.OrdinalIgnoreCase) >= 0,
                "A legacy path without identity was implicitly trusted or not warned.");

            string stablePath = @"C:\Identity Local\Programs\Microsoft VS Code\Code.exe";
            int defaultIdentityReads = 0;
            var defaultLauncher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path)
                {
                    return String.Equals(path, stablePath, StringComparison.OrdinalIgnoreCase);
                },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Identity Local", @"C:\Identity Program Files",
                @"C:\Identity Program Files (x86)",
                delegate(string path) { defaultIdentityReads++; return currentIdentity; });
            VsCodeEdition stable = defaultLauncher.Discover().Single();
            Assert(defaultLauncher.TryLaunchNewWindow(stable, out error) &&
                defaultIdentityReads == 0,
                "Automatically detected Stable was unexpectedly identity-hashed.");
        }

        private static void TestCustomExecutableRegistryCompatibility()
        {
            string suffix = Guid.NewGuid().ToString("N");
            string keyPath = @"Software\VSCTabs Identity Test " + suffix;
            string legacyKeyPath = @"Software\CodeWindowTabs Identity Test " + suffix;
            string executable = @"C:\Legacy Portable\Code.exe";
            const string pathValueName = "CustomVsCodeExecutables";
            const string identityValueName = "CustomVsCodeExecutableIdentities";
            try
            {
                using (RegistryKey legacy = Registry.CurrentUser.CreateSubKey(legacyKeyPath))
                    legacy.SetValue(pathValueName, executable, RegistryValueKind.String);

                var store = new CurrentUserVsCodeExecutableStore(keyPath, legacyKeyPath);
                VsCodeExecutableSetting[] loaded = store.LoadWithIdentities();
                Assert(loaded.Length == 1 &&
                    String.Equals(loaded[0].Path, executable,
                        StringComparison.OrdinalIgnoreCase) &&
                    loaded[0].Sha256 == null,
                    "A path-only legacy custom executable setting was not read compatibly.");

                string identity = new string('C', 64);
                var launcher = new VsCodeLauncher(store,
                    delegate(string path)
                    {
                        return String.Equals(path, executable,
                            StringComparison.OrdinalIgnoreCase);
                    },
                    delegate(string path) { return false; },
                    delegate(ProcessStartInfo start) { return true; },
                    @"C:\Registry Local", @"C:\Registry Program Files",
                    @"C:\Registry Program Files (x86)",
                    delegate(string path) { return identity; },
                    delegate(string path) { return null; });
                VsCodeEdition edition;
                string error;
                Assert(launcher.TryAddCustom(executable, out edition, out error),
                    "Reselecting a legacy path did not migrate it safely: " + error);

                VsCodeExecutableSetting[] reloaded =
                    new CurrentUserVsCodeExecutableStore(keyPath, legacyKeyPath)
                        .LoadWithIdentities();
                Assert(reloaded.Length == 1 &&
                    String.Equals(reloaded[0].Path, executable,
                        StringComparison.OrdinalIgnoreCase) &&
                    reloaded[0].Sha256 == identity,
                    "The selected custom executable and identity did not survive registry reload.");
                using (RegistryKey legacy = Registry.CurrentUser.OpenSubKey(legacyKeyPath, false))
                    Assert(legacy == null || legacy.GetValue(pathValueName) == null &&
                        legacy.GetValue(identityValueName) == null,
                        "Migrating a custom executable did not remove the legacy values.");
            }
            finally
            {
                Registry.CurrentUser.DeleteSubKeyTree(keyPath, false);
                Registry.CurrentUser.DeleteSubKeyTree(legacyKeyPath, false);
            }
        }

        private static void TestCustomExecutablePathPolicy()
        {
            string customPath = @"C:\Protected Install\Code.exe";
            string policyError = null;
            int starts = 0;
            var launcher = new VsCodeLauncher(
                new TestExecutableStore(new[]
                {
                    new VsCodeExecutableSetting(customPath, new string('D', 64))
                }),
                delegate(string path)
                {
                    return String.Equals(path, customPath,
                        StringComparison.OrdinalIgnoreCase);
                },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { starts++; return true; },
                @"C:\Policy Local", @"C:\Policy Program Files",
                @"C:\Policy Program Files (x86)",
                delegate(string path) { return new string('D', 64); },
                delegate(string path) { return policyError; });
            VsCodeEdition custom = launcher.Discover().Single();
            string error;
            policyError = "The custom VS Code executable cannot be on a UNC or network path.";
            Assert(!launcher.TryLaunchNewWindow(custom, out error) && starts == 0 &&
                error.IndexOf("UNC", StringComparison.OrdinalIgnoreCase) >= 0,
                "A custom executable on a disallowed path was launched.");

            policyError = "The custom VS Code executable is mutable: an unprivileged " +
                "account can replace a path component.";
            Assert(!launcher.TryAddCustom(customPath, out custom, out error) &&
                error.IndexOf("protected local location",
                    StringComparison.OrdinalIgnoreCase) >= 0,
                "A mutable custom executable location was accepted for selection.");

            policyError = null;
            Assert(launcher.TryLaunchNewWindow(custom, out error) == false ||
                starts == 0,
                "A failed selection unexpectedly produced a usable custom edition.");

            Assert(ExecutableTrust.IsUncPath(@"\\server\share\Code.exe") &&
                ExecutableTrust.IsUncPath(@"//server/share/Code.exe") &&
                !ExecutableTrust.IsUncPath(@"C:\Program Files\Code.exe"),
                "UNC path classification was incomplete.");
            Assert(ExecutableTrust.GetCustomExecutablePathError(
                @"\\server\share\Code.exe") != null &&
                ExecutableTrust.GetStartupExecutablePathError(
                    @"\\server\share\VSCTabs.exe") != null,
                "The production trust policy accepted a UNC executable path.");
            Assert(ExecutableTrust.GetStartupExecutablePathError(
                Assembly.GetExecutingAssembly().Location) != null,
                "The current unsigned test executable was incorrectly trusted for startup.");
            Assert(ExecutableTrust.IsReparsePoint(FileAttributes.ReparsePoint) &&
                !ExecutableTrust.IsReparsePoint(FileAttributes.Normal),
                "Reparse-point classification was incomplete.");
            Assert(ExecutableTrust.IsDriveAliasTarget(@"\??\C:\Protected Install") &&
                !ExecutableTrust.IsDriveAliasTarget(@"\Device\HarddiskVolume3"),
                "DOS-device and subst aliases were not distinguished from local volumes.");

            SecurityIdentifier everyone = new SecurityIdentifier(
                WellKnownSidType.WorldSid, null);
            var inherited = new FileSystemAccessRule(everyone,
                FileSystemRights.WriteData, InheritanceFlags.ObjectInherit,
                PropagationFlags.InheritOnly, AccessControlType.Allow);
            Assert(ExecutableTrust.AllowsUntrustedMutation(inherited, true) == false,
                "A file-only write rule was misclassified on a directory.");
            var mutableDirectory = new FileSystemAccessRule(everyone,
                FileSystemRights.Delete, AccessControlType.Allow);
            Assert(ExecutableTrust.AllowsUntrustedMutation(mutableDirectory, true),
                "A delete-capable directory ACE was treated as protected.");
            var creatableDirectory = new FileSystemAccessRule(everyone,
                FileSystemRights.WriteData, AccessControlType.Allow);
            Assert(ExecutableTrust.AllowsUntrustedMutation(creatableDirectory, true),
                "A directory that allows new files was treated as protected.");
            var mutableFile = new FileSystemAccessRule(everyone,
                FileSystemRights.WriteData, AccessControlType.Allow);
            Assert(ExecutableTrust.AllowsUntrustedMutation(mutableFile, false),
                "A writable file ACE was treated as protected.");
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
            var registration = new StartupRegistration(store, executable,
                delegate(string path) { return null; });
            bool? enabled;
            string error;
            StartupRegistrationState state;
            Assert(registration.TryGetEnabled(out enabled, out error) &&
                enabled.HasValue && !enabled.Value && error == null,
                "A missing own Run entry was not reported as explicitly disabled.");
            Assert(registration.TryGetState(out state, out error) &&
                state == StartupRegistrationState.Missing,
                "A missing own Run entry did not expose the Missing state.");
            store.CommandLine = "\"old command\" --tray";
            Assert(registration.TryGetState(out state, out error) &&
                state == StartupRegistrationState.Stale,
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
            Assert(registration.TryGetState(out state, out error) &&
                state == StartupRegistrationState.Current,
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
            Assert(registration.TryRemove(out state, out error) &&
                state == StartupRegistrationState.Missing && store.CommandLine == null,
                "An old startup path could not be removed without first replacing it.");
            store.InvalidValue = true;
            store.CommandLine = null;
            Assert(registration.TryGetState(out state, out error) &&
                state == StartupRegistrationState.Invalid,
                "A non-text Run value did not expose the Invalid state.");
            Assert(registration.TryRemove(out state, out error) &&
                state == StartupRegistrationState.Missing && !store.InvalidValue,
                "An invalid startup value could not be removed without replacement.");
            string moved = @"D:\Moved Install\VSCTabs.exe";
            var movedRegistration = new StartupRegistration(store, moved,
                delegate(string path) { return null; });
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

            string policyError = "The VSCTabs executable is not signed by a locally " +
                "trusted publisher.";
            var unsafeRegistration = new StartupRegistration(store, executable,
                delegate(string path) { return policyError; });
            store.CommandLine = null;
            store.FailDelete = false;
            Assert(!unsafeRegistration.TrySetEnabled(true, out enabled, out error) &&
                !enabled.HasValue && store.CommandLine == null &&
                error.IndexOf("signed", StringComparison.OrdinalIgnoreCase) >= 0,
                "An unsigned or untrusted VSCTabs executable could enable startup.");
            Assert(unsafeRegistration.TryRemove(out state, out error) &&
                state == StartupRegistrationState.Missing,
                "The unsafe-startup policy blocked removing an existing command.");
            store.CommandLine = expected;
            Assert(unsafeRegistration.TryGetState(out state, out error) &&
                state == StartupRegistrationState.Unsafe,
                "An exact command for an unsafe VSCTabs executable was reported current.");
        }

        private static void TestUnsafeStartupUi()
        {
            string executable = @"C:\Portable\VSCTabs.exe";
            var store = new TestStartupRegistrationStore
            {
                CommandLine = StartupRegistration.BuildCommandLine(executable)
            };
            var registration = new StartupRegistration(store, executable,
                delegate(string path)
                {
                    return "The VSCTabs executable is in a mutable location.";
                });
            var warnings = new List<string>();
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            using (var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher,
                null, registration, new TestTraySettingsStore { Enabled = true },
                delegate(string warning) { warnings.Add(warning); }, true))
            {
                strip.CreateControl();
                Invoke(strip, "UpdateTrayMenuState");
                var startup = (ToolStripMenuItem)GetField(strip, "trayStart");
                var remove = (ToolStripMenuItem)GetField(strip, "trayRemoveStartup");
                Assert(!startup.Checked && !startup.Enabled && remove.Available &&
                    startup.Text.IndexOf("unsafe", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    warnings.Count > 0,
                    "An unsafe own startup command was presented as removable and current.");
                int deletes = store.DeleteAttempts;
                remove.PerformClick();
                Assert(store.CommandLine == null && store.DeleteAttempts == deletes + 1 &&
                    !remove.Available,
                    "The unsafe own startup command could not be removed safely.");
            }
        }

        private static void TestGroupStartupControl()
        {
            string executable = @"C:\Program Files\VSCTabs\VSCTabs.exe";
            var store = new TestStartupRegistrationStore();
            var registration = new StartupRegistration(store, executable,
                delegate(string path) { return null; });
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            var warnings = new List<string>();
            using (var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher,
                null, registration, new TestTraySettingsStore(),
                delegate(string warning) { warnings.Add(warning); }, false))
            {
                strip.CreateControl();
                var menu = (ContextMenuStrip)GetField(strip, "menu");
                var group = (ToolStripMenuItem)GetField(strip, "groupStart");
                var remove = (ToolStripMenuItem)GetField(strip, "groupRemoveStartup");
                var tray = (ToolStripMenuItem)GetField(strip, "trayStart");
                var trayIcon = (NotifyIcon)GetField(strip, "tray");
                Assert(menu.Items.Contains(group) && menu.Items.Contains(remove) &&
                    !trayIcon.Visible && group.Enabled && !remove.Available,
                    "The startup control was not directly available without enabling the tray icon.");
                Invoke(strip, "RefreshStartupStateWithWarnings", false);
                Assert(!group.Checked && !tray.Checked && group.ToolTipText.IndexOf("sign-in",
                    StringComparison.OrdinalIgnoreCase) >= 0,
                    "The group startup button did not explain when VSCTabs launches.");
                group.PerformClick();
                Assert(group.Checked && tray.Checked &&
                    store.CommandLine == StartupRegistration.BuildCommandLine(executable),
                    "The group startup button did not write the current-user Run command.");
                group.PerformClick();
                Assert(!group.Checked && !tray.Checked && store.CommandLine == null,
                    "The group startup button did not turn off automatic launch.");
                store.CommandLine = "\"C:\\Old Location\\VSCTabs.exe\" --tray";
                Invoke(strip, "RefreshStartupStateWithWarnings", false);
                Assert(remove.Available && remove.Enabled && group.Enabled &&
                    warnings.Count == 0,
                    "A stale entry could not be removed from the group menu without a tray icon.");
                remove.PerformClick();
                Assert(store.CommandLine == null && !remove.Available && !group.Checked,
                    "Removing a stale entry from the group menu did not update both controls.");
            }

            var unsafeStore = new TestStartupRegistrationStore();
            var unsafeRegistration = new StartupRegistration(unsafeStore, executable,
                delegate(string path) { return "The executable is unsigned."; });
            using (var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher,
                null, unsafeRegistration, new TestTraySettingsStore(),
                delegate(string warning) { warnings.Add(warning); }, false))
            {
                strip.CreateControl();
                var group = (ToolStripMenuItem)GetField(strip, "groupStart");
                Invoke(strip, "RefreshStartupStateWithWarnings", false);
                Assert(group.Enabled && group.Text.IndexOf("unavailable",
                    StringComparison.OrdinalIgnoreCase) >= 0 &&
                    group.ToolTipText.IndexOf("unsigned", StringComparison.OrdinalIgnoreCase) >= 0,
                    "The group startup button did not expose the unsafe executable reason.");
                int before = warnings.Count;
                group.PerformClick();
                Assert(warnings.Count == before + 1 && !group.Checked &&
                    unsafeStore.CommandLine == null && unsafeStore.WriteAttempts == 0,
                    "Clicking an unavailable startup button did not explain the restriction safely.");
            }
        }

        private static void TestVerifiedStartup()
        {
            string executable = Assembly.GetExecutingAssembly().Location;
            var store = new TestStartupRegistrationStore();
            var registration = new StartupRegistration(store, executable,
                delegate(string path) { return "The executable is unsigned."; });
            string hash, error;
            StartupRegistrationState state;
            Assert(registration.TryGetStartupIdentity(out hash, out error) &&
                VsCodeLauncher.IsValidSha256(hash), "The startup identity could not be hashed: " + error);
            Assert(!registration.TrySetState(true, out state, out error) &&
                store.CommandLine == null,
                "An unsigned executable could register direct startup without approval.");
            Assert(registration.TrySetVerifiedState(true, out state, out error) &&
                state == StartupRegistrationState.Current &&
                store.CommandLine == StartupRegistration.BuildVerifiedCommandLine(executable, hash),
                "The explicitly approved unsigned executable did not register a verifier: " + error);
            Assert(registration.TryGetState(out state, out error) &&
                state == StartupRegistrationState.Current,
                "An approved exact executable was not recognized as current.");
            store.CommandLine = StartupRegistration.BuildVerifiedCommandLine(executable,
                new string('0', 64));
            Assert(registration.TryGetState(out state, out error) &&
                state == StartupRegistrationState.Stale,
                "A changed startup identity was silently accepted as current.");
            Assert(registration.TryRemove(out state, out error) &&
                state == StartupRegistrationState.Missing && store.CommandLine == null,
                "An approved startup entry could not be removed.");

            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            int confirmations = 0;
            bool approve = false;
            using (var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher,
                null, registration, new TestTraySettingsStore(), null, false,
                delegate(string message, string title)
                {
                    confirmations++;
                    Assert(message.IndexOf("exact executable", StringComparison.OrdinalIgnoreCase) >= 0,
                        "The unsigned startup confirmation did not explain identity verification.");
                    return approve;
                }))
            {
                strip.CreateControl();
                var group = (ToolStripMenuItem)GetField(strip, "groupStart");
                Invoke(strip, "RefreshStartupStateWithWarnings", false);
                Assert(group.Enabled && !group.Checked, "An approvable unsigned copy was disabled.");
                group.PerformClick();
                Assert(confirmations == 1 && !group.Checked && store.CommandLine == null,
                    "Declining the unsigned startup prompt registered a command.");
                approve = true;
                group.PerformClick();
                Assert(confirmations == 2 && group.Checked &&
                    store.CommandLine == StartupRegistration.BuildVerifiedCommandLine(executable, hash),
                    "Approving unsigned startup did not enable the hash-verifying command.");
            }

            string directory = Path.Combine(Path.GetTempPath(), "VSCTabs-startup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string copy = Path.Combine(directory, "VSCTabs test.exe");
                File.Copy(executable, copy);
                string copyHash = ExecutableTrust.ComputeSha256(copy);
                string command = StartupRegistration.BuildVerifiedCommandLine(copy, copyHash);
                string encoded = command.Substring(command.LastIndexOf(' ') + 1);
                string marker = Path.Combine(directory, "started.txt");
                var start = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell",
                        "v1.0", "powershell.exe"),
                    Arguments = "-NoProfile -NonInteractive -EncodedCommand " + encoded,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true
                };
                start.EnvironmentVariables["VSCTABS_STARTUP_TEST_MARKER"] = marker;
                using (Process process = Process.Start(start))
                {
                    Assert(process != null, "The hash-verifying startup wrapper could not start.");
                    if (!process.WaitForExit(10000))
                    {
                        process.Kill();
                        process.WaitForExit();
                        Assert(false, "The hash-verifying startup wrapper timed out: " +
                            process.StandardError.ReadToEnd() + process.StandardOutput.ReadToEnd());
                    }
                    Assert(process.ExitCode == 0,
                        "The hash-verifying startup wrapper did not launch the approved copy: " +
                        process.StandardError.ReadToEnd() + process.StandardOutput.ReadToEnd());
                    Assert(Native.WaitForState(delegate
                    {
                        return File.Exists(marker) && File.ReadAllText(marker) == "started";
                    }, 100, 100),
                        "The approved copy did not run with the expected startup switch.");
                }
                File.Delete(marker);
                command = StartupRegistration.BuildVerifiedCommandLine(copy,
                    copyHash == new string('0', 64) ? new string('1', 64) : new string('0', 64));
                encoded = command.Substring(command.LastIndexOf(' ') + 1);
                start.Arguments = "-NoProfile -NonInteractive -EncodedCommand " + encoded;
                using (Process process = Process.Start(start))
                {
                    Assert(process != null, "The changed-copy startup verifier could not start.");
                    bool dismissed = false;
                    for (int attempt = 0; attempt < 60 && !process.HasExited; attempt++)
                    {
                        IntPtr dialog = FindWindow(IntPtr.Zero, "VSCTabs startup");
                        if (dialog != IntPtr.Zero && !dismissed)
                        {
                            PostMessage(dialog, 0x0010, IntPtr.Zero, IntPtr.Zero);
                            dismissed = true;
                        }
                        Thread.Sleep(50);
                    }
                    if (!process.WaitForExit(1000))
                    {
                        process.Kill();
                        process.WaitForExit();
                    }
                    Assert(process.ExitCode != 0 && (!dismissed || process.ExitCode == 1) &&
                        process.StandardError.ReadToEnd().IndexOf("changed executable",
                            StringComparison.OrdinalIgnoreCase) >= 0 && !File.Exists(marker),
                        "A changed copy was launched or did not warn explicitly.");
                }
            }
            finally
            {
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        Directory.Delete(directory, true);
                        break;
                    }
                    catch (UnauthorizedAccessException)
                    {
                        if (attempt == 49) throw;
                        Thread.Sleep(100);
                    }
                    catch (IOException)
                    {
                        if (attempt == 49) throw;
                        Thread.Sleep(100);
                    }
                }
            }
        }

        private static void TestStartupVerificationState()
        {
            string executable = CreateStartupVerificationFixture();
            try
            {
                var store = new TestStartupRegistrationStore();
                var registration = new StartupRegistration(store, executable,
                    delegate(string path) { return "The executable is unsigned."; });
                string hash, error;
                StartupRegistrationState state;
                Assert(registration.TryGetStartupIdentity(out hash, out error) &&
                    VsCodeLauncher.IsValidSha256(hash),
                    "The fixture startup identity could not be hashed: " + error);
                string command = StartupRegistration.BuildVerifiedCommandLine(executable, hash);
                store.CommandLine = command;
                Assert(registration.TryGetState(out state, out error) &&
                    state == StartupRegistrationState.Current && error == null &&
                    store.WriteAttempts == 0 && store.DeleteAttempts == 0,
                    "A stable approved startup command was classified or rewritten: " + error);

                string legacy = BuildLegacyVerifiedCommandLine(executable, hash);
                string storedHash;
                store.CommandLine = legacy;
                Assert(!String.Equals(command, legacy, StringComparison.Ordinal) &&
                    registration.TryGetVerifiedCommandHash(legacy, out storedHash) &&
                    String.Equals(hash, storedHash, StringComparison.OrdinalIgnoreCase) &&
                    registration.TryGetState(out state, out error) &&
                    state == StartupRegistrationState.Current &&
                    store.CommandLine == legacy && store.WriteAttempts == 0 &&
                    store.DeleteAttempts == 0,
                    "A stable approval from the previous startup verifier was not recognized.");

                int encodedStart = command.LastIndexOf(' ') + 1;
                store.CommandLine = command.Substring(0, encodedStart).ToUpperInvariant() +
                    command.Substring(encodedStart);
                Assert(registration.TryGetState(out state, out error) &&
                    state == StartupRegistrationState.Current,
                    "Case-insensitive PowerShell command syntax changed the approved identity.");
                store.CommandLine = StartupRegistration.BuildVerifiedCommandLine(executable,
                    hash.ToLowerInvariant());
                Assert(store.CommandLine == command &&
                    registration.TryGetState(out state, out error) &&
                    state == StartupRegistrationState.Current,
                    "A case-equivalent hash changed a stable startup registration.");

                string tamperedCommand = TamperStartupCommand(command);
                store.CommandLine = tamperedCommand;
                Assert(registration.TryGetState(out state, out error) &&
                    state == StartupRegistrationState.Stale &&
                    store.WriteAttempts == 0 && store.DeleteAttempts == 0,
                    "Case-tampered Base64 was accepted as the stable approved startup command.");
                Assert(!registration.TryGetVerifiedCommandHash(tamperedCommand, out storedHash) &&
                    storedHash == null,
                    "Case-tampered Base64 returned an approved hash.");

                store.CommandLine = command;
                var raceStore = new TestStartupRegistrationStore();
                var raceRegistration = new StartupRegistration(raceStore, executable,
                    delegate(string path) { return "The executable is unsigned."; });
                var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                    delegate(string path) { return false; },
                    delegate(string path) { return false; },
                    delegate(ProcessStartInfo start) { return true; },
                    @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
                var warnings = new List<string>();
                using (var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher,
                    null, raceRegistration, new TestTraySettingsStore(),
                    delegate(string warning) { warnings.Add(warning); }, false,
                    delegate(string message, string title)
                    {
                        File.AppendAllText(executable, " changed");
                        return true;
                    }))
                {
                    strip.CreateControl();
                    var group = (ToolStripMenuItem)GetField(strip, "groupStart");
                    group.PerformClick();
                    Assert(raceStore.CommandLine == null && raceStore.WriteAttempts == 0 &&
                        warnings.Any(warning => warning.IndexOf("changed",
                            StringComparison.OrdinalIgnoreCase) >= 0),
                        "The startup UI silently reapproved a file changed during confirmation.");
                }
                string changedHash;
                Assert(registration.TryGetStartupIdentity(out changedHash, out error) &&
                    !String.Equals(hash, changedHash, StringComparison.OrdinalIgnoreCase) &&
                    registration.TryGetState(out state, out error) &&
                    state == StartupRegistrationState.Stale &&
                    store.CommandLine == command && store.WriteAttempts == 0 &&
                    store.DeleteAttempts == 0,
                    "A changed executable was trusted or silently rewrote its existing approval.");
                Assert(!registration.TrySetVerifiedState(true, hash, out state, out error) &&
                    state == StartupRegistrationState.Stale &&
                    !String.IsNullOrEmpty(error) &&
                    error.IndexOf("changed", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    store.CommandLine == command && store.WriteAttempts == 0,
                    "A file changed after approval silently received a new startup identity.");
                Assert(registration.TrySetVerifiedState(true, changedHash, out state, out error) &&
                    state == StartupRegistrationState.Current && store.WriteAttempts == 1 &&
                    registration.TryGetState(out state, out error) &&
                    state == StartupRegistrationState.Current,
                    "Explicitly reapproving a changed copy did not replace its old identity.");
            }
            finally
            {
                DeleteStartupVerificationFixture(executable);
            }
        }

        private static void TestLegacyStartupMigration()
        {
            string executable = CreateStartupVerificationFixture();
            try
            {
                string hash = ExecutableTrust.ComputeSha256(executable);
                string legacy = BuildLegacyVerifiedCommandLine(executable, hash);
                string current = StartupRegistration.BuildVerifiedCommandLine(executable, hash);
                var store = new TestStartupRegistrationStore { CommandLine = legacy };
                var registration = new StartupRegistration(store, executable,
                    delegate(string path) { return "The executable is unsigned."; });
                bool upgraded;
                string error;
                Assert(registration.TryUpgradeLegacyVerifiedCommand(false, out upgraded, out error) &&
                    !upgraded && error == null && store.CommandLine == legacy &&
                    store.ReadAttempts == 0 && store.CompareAttempts == 0 &&
                    store.WriteAttempts == 0,
                    "Tray startup attempted to upgrade an existing approval.");
                Assert(registration.TryUpgradeLegacyVerifiedCommand(true, out upgraded, out error) &&
                    upgraded && error == null && store.CommandLine == current &&
                    store.CompareAttempts == 1 && store.WriteAttempts == 1 &&
                    store.DeleteAttempts == 0,
                    "A matching legacy approval did not upgrade without a second approval: " + error);
                Assert(registration.TryUpgradeLegacyVerifiedCommand(true, out upgraded, out error) &&
                    !upgraded && error == null && store.CommandLine == current &&
                    store.CompareAttempts == 1 && store.WriteAttempts == 1,
                    "An already-current verifier was rewritten by migration.");
                StartupRegistrationState state;
                Assert(registration.TryGetState(out state, out error) &&
                    state == StartupRegistrationState.Current,
                    "The migrated verifier did not remain current.");

                var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                    delegate(string path) { return false; },
                    delegate(string path) { return false; },
                    delegate(ProcessStartInfo start) { return true; },
                    @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
                int confirmations = 0;
                var warnings = new List<string>();
                Func<string, string, bool> confirm = delegate
                {
                    confirmations++;
                    return false;
                };
                var trayStore = new TestStartupRegistrationStore { CommandLine = legacy };
                var trayRegistration = new StartupRegistration(trayStore, executable,
                    delegate(string path) { return "The executable is unsigned."; });
                using (var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher,
                    null, trayRegistration, new TestTraySettingsStore(),
                    delegate(string warning) { warnings.Add(warning); }, true, confirm))
                {
                    strip.CreateControl();
                    Assert(trayStore.CommandLine == legacy && trayStore.CompareAttempts == 0 &&
                        trayStore.WriteAttempts == 0 && confirmations == 0,
                        "Opening in tray mode migrated or prompted for an existing approval.");
                    strip.ReceiveSingleInstanceCommand(SingleInstanceCommand.None);
                    Assert(trayStore.CommandLine == legacy && trayStore.CompareAttempts == 0 &&
                        trayStore.WriteAttempts == 0,
                        "A duplicate tray launch migrated an existing approval.");
                    strip.ReceiveSingleInstanceCommand(SingleInstanceCommand.Show);
                    Assert(trayStore.CommandLine == current && trayStore.CompareAttempts == 1 &&
                        trayStore.WriteAttempts == 1 && confirmations == 0,
                        "A normal duplicate did not migrate the approval on manual opening.");
                }

                warnings.Clear();
                var manualStore = new TestStartupRegistrationStore { CommandLine = legacy };
                var manualRegistration = new StartupRegistration(manualStore, executable,
                    delegate(string path) { return "The executable is unsigned."; });
                using (var strip = new TabStrip(delegate { return new List<IntPtr>(); }, launcher,
                    null, manualRegistration, new TestTraySettingsStore(),
                    delegate(string warning) { warnings.Add(warning); }, false, confirm))
                {
                    strip.CreateControl();
                    Assert(manualStore.CommandLine == current && manualStore.CompareAttempts == 1 &&
                        manualStore.WriteAttempts == 1 && confirmations == 0 && warnings.Count == 0,
                        "Manual opening did not migrate the exact approval silently.");
                }
            }
            finally
            {
                DeleteStartupVerificationFixture(executable);
            }
        }

        private static void TestLegacyStartupMigrationGuards()
        {
            string executable = CreateStartupVerificationFixture();
            try
            {
                string hash = ExecutableTrust.ComputeSha256(executable);
                string legacy = BuildLegacyVerifiedCommandLine(executable, hash);
                string foreign = BuildLegacyVerifiedCommandLine(
                    Path.Combine(Path.GetDirectoryName(executable), "foreign.exe"), hash);
                string[] ineligible = new[]
                {
                    null,
                    TamperStartupCommand(legacy),
                    foreign,
                    StartupRegistration.BuildCommandLine(executable)
                };
                foreach (string command in ineligible)
                {
                    var store = new TestStartupRegistrationStore { CommandLine = command };
                    var registration = new StartupRegistration(store, executable,
                        delegate(string path) { return "The executable is unsigned."; });
                    bool upgraded;
                    string error;
                    Assert(registration.TryUpgradeLegacyVerifiedCommand(true, out upgraded, out error) &&
                        !upgraded && error == null && store.CommandLine == command &&
                        store.CompareAttempts == 0 && store.WriteAttempts == 0 &&
                        store.DeleteAttempts == 0,
                        "An ineligible startup command was migrated or reported as an approval.");
                }

                var invalid = new TestStartupRegistrationStore { InvalidValue = true };
                var invalidRegistration = new StartupRegistration(invalid, executable,
                    delegate(string path) { return null; });
                bool invalidUpgraded;
                string invalidError;
                Assert(invalidRegistration.TryUpgradeLegacyVerifiedCommand(true, out invalidUpgraded,
                    out invalidError) && !invalidUpgraded && invalidError == null &&
                    invalid.CompareAttempts == 0 && invalid.WriteAttempts == 0,
                    "A non-text startup registration was migrated.");

                var duplicate = new TestStartupRegistrationStore
                {
                    CommandLines = new[] { legacy, legacy }
                };
                var duplicateRegistration = new StartupRegistration(duplicate, executable,
                    delegate(string path) { return null; });
                bool duplicateUpgraded;
                string duplicateError;
                Assert(duplicateRegistration.TryUpgradeLegacyVerifiedCommand(true, out duplicateUpgraded,
                    out duplicateError) && !duplicateUpgraded && duplicateError == null &&
                    duplicate.CompareAttempts == 0 && duplicate.WriteAttempts == 0,
                    "Ambiguous duplicate startup registrations were migrated.");

                var unreadable = new TestStartupRegistrationStore
                {
                    CommandLine = legacy,
                    FailRead = true
                };
                var unreadableRegistration = new StartupRegistration(unreadable, executable,
                    delegate(string path) { return null; });
                bool unreadableUpgraded;
                string unreadableError;
                Assert(!unreadableRegistration.TryUpgradeLegacyVerifiedCommand(true,
                    out unreadableUpgraded, out unreadableError) && !unreadableUpgraded &&
                    !String.IsNullOrEmpty(unreadableError) && unreadable.CommandLine == legacy &&
                    unreadable.CompareAttempts == 0 && unreadable.WriteAttempts == 0,
                    "An unreadable registration was silently rewritten.");

                File.AppendAllText(executable, " changed");
                var changed = new TestStartupRegistrationStore { CommandLine = legacy };
                var changedRegistration = new StartupRegistration(changed, executable,
                    delegate(string path) { return null; });
                bool changedUpgraded;
                string changedError;
                Assert(changedRegistration.TryUpgradeLegacyVerifiedCommand(true, out changedUpgraded,
                    out changedError) && !changedUpgraded && changedError == null &&
                    changed.CommandLine == legacy && changed.CompareAttempts == 0 &&
                    changed.WriteAttempts == 0,
                    "A changed executable silently received a retry-aware approval.");

                File.Delete(executable);
                var missing = new TestStartupRegistrationStore { CommandLine = legacy };
                var missingRegistration = new StartupRegistration(missing, executable,
                    delegate(string path) { return null; });
                bool missingUpgraded;
                string missingError;
                Assert(!missingRegistration.TryUpgradeLegacyVerifiedCommand(true, out missingUpgraded,
                    out missingError) && !missingUpgraded && !String.IsNullOrEmpty(missingError) &&
                    missing.CommandLine == legacy && missing.CompareAttempts == 0 &&
                    missing.WriteAttempts == 0,
                    "A missing executable silently migrated its prior approval.");
            }
            finally
            {
                DeleteStartupVerificationFixture(executable);
            }
        }

        private static void TestLegacyStartupMigrationWriteFailures()
        {
            string executable = CreateStartupVerificationFixture();
            try
            {
                string hash = ExecutableTrust.ComputeSha256(executable);
                string legacy = BuildLegacyVerifiedCommandLine(executable, hash);
                string foreign = BuildLegacyVerifiedCommandLine(
                    Path.Combine(Path.GetDirectoryName(executable), "foreign.exe"), hash);
                var failed = new TestStartupRegistrationStore
                {
                    CommandLine = legacy,
                    FailWrite = true
                };
                var failedRegistration = new StartupRegistration(failed, executable,
                    delegate(string path) { return null; });
                bool upgraded;
                string error;
                Assert(!failedRegistration.TryUpgradeLegacyVerifiedCommand(true, out upgraded, out error) &&
                    !upgraded && !String.IsNullOrEmpty(error) && failed.CommandLine == legacy &&
                    failed.CompareAttempts == 1 && failed.WriteAttempts == 1 &&
                    failed.DeleteAttempts == 0,
                    "A failed migration write was reported as successful or changed the entry.");

                var raced = new TestStartupRegistrationStore { CommandLine = legacy };
                raced.BeforeCompare = delegate { raced.CommandLine = foreign; };
                var racedRegistration = new StartupRegistration(raced, executable,
                    delegate(string path) { return null; });
                Assert(!racedRegistration.TryUpgradeLegacyVerifiedCommand(true, out upgraded, out error) &&
                    !upgraded && !String.IsNullOrEmpty(error) && raced.CommandLine == foreign &&
                    raced.CompareAttempts == 1 && raced.WriteAttempts == 0 &&
                    raced.DeleteAttempts == 0,
                    "A concurrent registry change was overwritten by migration.");

                var unsupported = new TestStartupRegistrationStore { CommandLine = legacy };
                var unsupportedRegistration = new StartupRegistration(
                    new TestStartupRegistrationStoreWithoutCompare(unsupported), executable,
                    delegate(string path) { return null; });
                Assert(!unsupportedRegistration.TryUpgradeLegacyVerifiedCommand(true, out upgraded,
                    out error) && !upgraded && !String.IsNullOrEmpty(error) &&
                    unsupported.CommandLine == legacy &&
                    unsupported.CompareAttempts == 0 && unsupported.WriteAttempts == 0 &&
                    unsupported.DeleteAttempts == 0,
                    "Migration used an unconditional write when compare-and-write was unavailable.");
            }
            finally
            {
                DeleteStartupVerificationFixture(executable);
            }
        }

        private static void TestStartupVerificationFailure()
        {
            string executable = CreateStartupVerificationFixture();
            try
            {
                var store = new TestStartupRegistrationStore();
                var registration = new StartupRegistration(store, executable,
                    delegate(string path) { return "The executable is unsigned."; });
                string hash, error;
                StartupRegistrationState state;
                Assert(ExecutableTrust.IsStartupFileLock(
                    new IOException("sharing violation", unchecked((int)0x80070020))) &&
                    ExecutableTrust.IsStartupFileLock(
                        new IOException("lock violation", unchecked((int)0x80070021))) &&
                    !ExecutableTrust.IsStartupFileLock(
                        new IOException("missing file", unchecked((int)0x80070002))) &&
                    !ExecutableTrust.IsStartupFileLock(
                        new IOException("access denied", unchecked((int)0x80070005))) &&
                    !ExecutableTrust.IsStartupFileLock(null),
                    "Startup retry classification did not distinguish sharing and lock errors.");
                Assert(registration.TrySetVerifiedState(true, out state, out error) &&
                    state == StartupRegistrationState.Current && store.WriteAttempts == 1,
                    "An initial approval could not be stored: " + error);
                string command = store.CommandLine;
                Assert(registration.TryGetVerifiedCommandHash(command, out hash) &&
                    VsCodeLauncher.IsValidSha256(hash),
                    "The stored startup approval did not expose its verified identity.");
                using (var reader = new FileStream(executable, FileMode.Open, FileAccess.Read,
                    FileShare.Read))
                {
                    string sharedHash;
                    Assert(registration.TryGetStartupIdentity(out sharedHash, out error) &&
                        sharedHash == hash &&
                        registration.TryGetState(out state, out error) &&
                        state == StartupRegistrationState.Current,
                        "An ordinary shared reader made stable startup verification fail: " + error);
                }

                using (var locked = new FileStream(executable, FileMode.Open, FileAccess.ReadWrite,
                    FileShare.None))
                {
                    Assert(!registration.TrySetVerifiedState(true, hash, out state, out error) &&
                        state == StartupRegistrationState.Unverified &&
                        store.CommandLine == command && store.WriteAttempts == 1 &&
                        store.DeleteAttempts == 0 && !String.IsNullOrEmpty(error),
                        "A transient identity failure silently rewrote an existing approval.");
                    Assert(!registration.TryGetState(out state, out error) &&
                        state == StartupRegistrationState.Unverified &&
                        !String.IsNullOrEmpty(error),
                        "A transient identity failure was misreported as stale or invalid startup state.");
                    Assert(store.CommandLine == command && store.WriteAttempts == 1 &&
                        store.DeleteAttempts == 0,
                        "Reading startup state during a transient failure changed the approval.");
                }

                Assert(registration.TryGetState(out state, out error) &&
                    state == StartupRegistrationState.Current &&
                    store.CommandLine == command,
                    "An existing startup approval did not recover after a transient failure: " + error);
                File.Delete(executable);
                Assert(!registration.TryGetStartupIdentity(out hash, out error) &&
                    hash == null && !String.IsNullOrEmpty(error),
                    "A missing executable did not produce an explicit identity failure.");
                Assert(!registration.TryGetState(out state, out error) &&
                    state == StartupRegistrationState.Unverified &&
                    !String.IsNullOrEmpty(error),
                    "A missing executable was reported as a currently verified copy.");
                Assert(store.CommandLine == command && store.WriteAttempts == 1 &&
                    store.DeleteAttempts == 0,
                    "A missing executable changed the stored approval without user action.");
            }
            finally
            {
                DeleteStartupVerificationFixture(executable);
            }
        }

        private static string CreateStartupVerificationFixture()
        {
            string directory = Path.Combine(
                Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),
                "VSCTabs-startup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string executable = Path.Combine(directory, "VSCTabs 'startup'.exe");
            File.WriteAllText(executable, "VSCTabs startup verification fixture");
            return executable;
        }

        private static void DeleteStartupVerificationFixture(string executable)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    Directory.Delete(Path.GetDirectoryName(executable), true);
                    return;
                }
                catch (UnauthorizedAccessException)
                {
                    if (attempt == 49) throw;
                    Thread.Sleep(100);
                }
                catch (IOException)
                {
                    if (attempt == 49) throw;
                    Thread.Sleep(100);
                }
            }
        }

        private static void TestStartupVerificationWrapperFailures()
        {
            string executable = CreateStartupVerificationFixture();
            try
            {
                string hash = ExecutableTrust.ComputeSha256(executable);
                string marker = Path.Combine(Path.GetDirectoryName(executable), "started.txt");
                string command = StartupRegistration.BuildVerifiedCommandLine(executable, hash);
                File.AppendAllText(executable, " changed");
                int exitCode;
                string output = RunHeadlessStartupVerifier(command, marker, out exitCode);
                Assert(exitCode == 1 &&
                    output.IndexOf("changed executable", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    output.IndexOf("Only approve a copy you trust",
                        StringComparison.OrdinalIgnoreCase) >= 0 && !File.Exists(marker),
                    "A changed executable did not produce its distinct refusal: " + output);

                hash = ExecutableTrust.ComputeSha256(executable);
                command = StartupRegistration.BuildVerifiedCommandLine(executable, hash);
                using (var locked = new FileStream(executable, FileMode.Open, FileAccess.ReadWrite,
                    FileShare.None))
                {
                    output = RunHeadlessStartupVerifier(command, marker, out exitCode);
                    Assert(exitCode == 1 &&
                        output.IndexOf("temporarily in use",
                            StringComparison.OrdinalIgnoreCase) >= 0 &&
                        output.IndexOf("Reapprove only if",
                            StringComparison.OrdinalIgnoreCase) >= 0 &&
                        output.IndexOf("changed executable",
                            StringComparison.OrdinalIgnoreCase) < 0 && !File.Exists(marker),
                        "An exhausted file lock did not produce distinct transient guidance: " + output);
                }

                File.Delete(executable);
                output = RunHeadlessStartupVerifier(command, marker, out exitCode);
                Assert(exitCode == 1 &&
                    output.IndexOf("changed or could not be verified",
                        StringComparison.OrdinalIgnoreCase) >= 0 &&
                    output.IndexOf("temporarily in use",
                        StringComparison.OrdinalIgnoreCase) < 0 &&
                    output.IndexOf("Only approve a copy you trust",
                        StringComparison.OrdinalIgnoreCase) < 0 && !File.Exists(marker),
                    "A generic verification failure was mislabeled as changed or transient: " + output);
            }
            finally
            {
                DeleteStartupVerificationFixture(executable);
            }
        }

        private static string RunHeadlessStartupVerifier(string command, string marker,
            out int exitCode)
        {
            using (Process process = StartHeadlessStartupVerifier(command, marker, null))
            {
                if (!process.WaitForExit(30000))
                {
                    process.Kill();
                    process.WaitForExit();
                    Assert(false, "The headless startup verifier timed out.");
                }
                exitCode = process.ExitCode;
                return process.StandardError.ReadToEnd() + process.StandardOutput.ReadToEnd();
            }
        }

        private static void TestStartupVerificationRetryRecovery()
        {
            string executable = CreateStartupVerificationFixture();
            string marker = Path.Combine(Path.GetDirectoryName(executable), "started.txt");
            FileStream locked = null;
            Process process = null;
            Thread reader = null;
            var retrySeen = new ManualResetEvent(false);
            const string retrySignal = "VSCTABS_STARTUP_RETRY_TEST";
            try
            {
                File.Copy(Assembly.GetExecutingAssembly().Location, executable, true);
                string hash = ExecutableTrust.ComputeSha256(executable);
                string command = StartupRegistration.BuildVerifiedCommandLine(executable, hash);
                locked = new FileStream(executable, FileMode.Open, FileAccess.ReadWrite,
                    FileShare.None);
                process = StartHeadlessStartupVerifier(command, marker, retrySignal);
                string firstLine = null;
                reader = new Thread(new ThreadStart(delegate
                {
                    try { firstLine = process.StandardOutput.ReadLine(); }
                    catch (IOException) { }
                    catch (ObjectDisposedException) { }
                    finally { retrySeen.Set(); }
                }));
                reader.IsBackground = true;
                reader.Start();
                Assert(retrySeen.WaitOne(15000) && firstLine == retrySignal,
                    "The startup verifier did not retry an exclusive file lock.");
                locked.Dispose();
                locked = null;
                Assert(process.WaitForExit(30000) && process.ExitCode == 0,
                    "The startup verifier did not recover after the lock was released.");
                Assert(Native.WaitForState(delegate
                {
                    return File.Exists(marker) && File.ReadAllText(marker) == "started";
                }, 100, 100), "The recovered verifier did not launch the approved copy with --tray.");
                string stderr = process.StandardError.ReadToEnd();
                Assert(stderr.IndexOf("VSCTabs did not start",
                    StringComparison.OrdinalIgnoreCase) < 0,
                    "A recovered transient lock emitted a startup warning: " + stderr);
            }
            finally
            {
                if (process != null)
                {
                    if (!process.HasExited)
                    {
                        try { process.Kill(); }
                        catch (InvalidOperationException) { }
                        process.WaitForExit();
                    }
                }
                if (locked != null) locked.Dispose();
                if (reader != null) reader.Join(5000);
                if (process != null) process.Dispose();
                if (reader == null || !reader.IsAlive) retrySeen.Dispose();
                DeleteStartupVerificationFixture(executable);
            }
        }

        private static Process StartHeadlessStartupVerifier(string command, string marker,
            string retrySignal)
        {
            int encodedStart = command.LastIndexOf(' ') + 1;
            string script = Encoding.Unicode.GetString(
                Convert.FromBase64String(command.Substring(encodedStart)));
            const string dialog = "[void][Windows.Forms.MessageBox]::Show(";
            int dialogStart = script.IndexOf(dialog, StringComparison.Ordinal);
            Assert(dialogStart >= 0, "The startup wrapper did not contain its warning dialog.");
            int dialogEnd = script.IndexOf(");", dialogStart, StringComparison.Ordinal);
            Assert(dialogEnd >= 0, "The startup warning dialog could not be redirected.");
            // Keep production hashing, retry, and launch logic; only redirect the dialog.
            script = script.Substring(0, dialogStart) +
                "[Console]::Error.WriteLine($message)" + script.Substring(dialogEnd + 1);
            if (retrySignal != null)
            {
                const string retryDelay = "$delay*=2;";
                int retry = script.IndexOf(retryDelay, StringComparison.Ordinal);
                Assert(retry >= 0, "The startup wrapper did not contain its file-lock retry.");
                script = script.Insert(retry, "[Console]::Out.WriteLine('" +
                    retrySignal.Replace("'", "''") + "'); ");
            }
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var start = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell",
                    "v1.0", "powershell.exe"),
                Arguments = "-NoProfile -NonInteractive -EncodedCommand " + encoded,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            start.EnvironmentVariables["VSCTABS_STARTUP_TEST_MARKER"] = marker;
            Process process = Process.Start(start);
            Assert(process != null, "The headless startup verifier could not start.");
            return process;
        }

        private static string TamperStartupCommand(string command)
        {
            int encodedStart = command.LastIndexOf(' ') + 1;
            char[] tampered = command.ToCharArray();
            int index = encodedStart;
            while (index < tampered.Length && !Char.IsLetter(tampered[index])) index++;
            Assert(index < tampered.Length, "The startup verifier did not contain encoded text.");
            tampered[index] = Char.IsUpper(tampered[index])
                ? Char.ToLowerInvariant(tampered[index])
                : Char.ToUpperInvariant(tampered[index]);
            string result = new string(tampered);
            string originalScript = Encoding.Unicode.GetString(
                Convert.FromBase64String(command.Substring(encodedStart)));
            string tamperedScript = Encoding.Unicode.GetString(
                Convert.FromBase64String(result.Substring(encodedStart)));
            Assert(String.Equals(command, result, StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(originalScript, tamperedScript, StringComparison.Ordinal),
                "The case-tampering fixture did not change the decoded startup script.");
            return result;
        }

        private static string BuildLegacyVerifiedCommandLine(string path, string hash)
        {
            string script = "$ErrorActionPreference='Stop';\n" +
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
            string powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell",
                "v1.0", "powershell.exe");
            return StartupRegistration.QuoteArgument(powershell) +
                " -NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " +
                Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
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
            var registration = new StartupRegistration(startupStore, executable,
                delegate(string path) { return null; });
            string error;
            bool? enabled;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(startupKeyPath))
                    key.SetValue(legacyValueName, StartupRegistration.BuildCommandLine(executable),
                        RegistryValueKind.String);
                StartupRegistrationState state;
                Assert(registration.TryGetState(out state, out error) &&
                    state == StartupRegistrationState.Current,
                    "The native store did not recognize an exact legacy Run command: " + error);
                Assert(registration.TryRemove(out state, out error) &&
                    state == StartupRegistrationState.Missing,
                    "The native store could not remove the legacy Run command: " + error);

                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(startupKeyPath))
                    key.SetValue(startupValueName,
                        "\"C:\\Old Location\\VSCTabs.exe\" --tray", RegistryValueKind.String);
                Assert(registration.TryGetState(out state, out error) &&
                    state == StartupRegistrationState.Stale,
                    "The native store did not expose a stale Run command.");
                Assert(registration.TryRemove(out state, out error) &&
                    state == StartupRegistrationState.Missing,
                    "The native store could not remove a stale Run command.");

                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(startupKeyPath))
                    key.SetValue(startupValueName, 1, RegistryValueKind.DWord);
                Assert(registration.TryGetState(out state, out error) &&
                    state == StartupRegistrationState.Invalid,
                    "The native store did not expose a non-text Run value.");
                Assert(registration.TryRemove(out state, out error) &&
                    state == StartupRegistrationState.Missing,
                    "The native store could not remove an invalid Run value.");

                Assert(registration.TrySetEnabled(true, out enabled, out error) &&
                    enabled.HasValue && enabled.Value,
                    "The native startup store could not write its isolated Run entry: " + error);
                Assert(trayStore.TryWrite(true, out error),
                    "The native tray store could not write its isolated preference: " + error);

                var currentStartup = new CurrentUserStartupRegistrationStore(
                    startupKeyPath, startupValueName, legacyValueName);
                bool? reloaded;
                string reloadError;
                Assert(new StartupRegistration(currentStartup, executable,
                    delegate(string path) { return null; })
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
                    @"C:\VSCTabs\VSCTabs.exe", delegate(string path) { return null; }),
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
                    @"C:\VSCTabs\VSCTabs.exe", delegate(string path) { return null; }),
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
                        bool restored = Native.WaitForState(delegate
                        {
                            Application.DoEvents();
                            return Interlocked.CompareExchange(ref received, 0, 0) > 0 &&
                                strip.Visible;
                        }, 100, 50);
                        int receivedCount = Interlocked.CompareExchange(ref received, 0, 0);
                        Assert(restored && receivedCount == 1,
                            "An ordinary duplicate did not ask the existing instance to show once. " +
                            "Notifications: " + receivedCount + "; visible: " + strip.Visible + ".");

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
            var registration = new StartupRegistration(startupStore, args[4],
                delegate(string path) { return null; });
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
                @"C:\VSCTabs\VSCTabs.exe", delegate(string path) { return null; });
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
                var trayMenu = (ContextMenuStrip)GetField(strip, "trayMenu");
                ToolStripMenuItem show = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Show tab strip");
                ToolStripMenuItem hide = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Hide tab strip");
                Assert(show.Checked && !hide.Checked,
                    "The tab strip did not default to shown when tray access was disabled.");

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
                    traySettings.WriteAttempts == 1 && show.Checked && !hide.Checked &&
                    !show.Enabled && hide.Enabled,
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

            using (var normal = new TabStrip(delegate { return new List<IntPtr>(); }, launcher,
                null, registration, new TestTraySettingsStore { Enabled = true }, null, false))
            {
                var trayMenu = (ContextMenuStrip)GetField(normal, "trayMenu");
                ToolStripMenuItem show = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Show tab strip");
                ToolStripMenuItem hide = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Hide tab strip");
                Assert(show.Checked && !hide.Checked && !show.Enabled && hide.Enabled,
                    "A normal launch did not default to Show tab strip before the window was shown.");
                normal.Show();
                Pump();
                Assert(normal.Visible && show.Checked && !hide.Checked,
                    "Showing a normal launch changed the default tab-strip visibility.");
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
                    @"C:\VSCTabs\VSCTabs.exe", delegate(string path) { return null; }),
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
            var registration = new StartupRegistration(store, executable,
                delegate(string path) { return null; });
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
                var removeStartup = (ToolStripMenuItem)GetField(strip,
                    "trayRemoveStartup");
                ToolStripMenuItem help = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Help");
                ToolStripMenuItem exit = trayMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text == "Exit and release all windows");
                ToolStripMenuItem releaseAll = groupMenu.Items.OfType<ToolStripMenuItem>()
                    .Single(item => item.Text.EndsWith("release all windows",
                        StringComparison.OrdinalIgnoreCase));
                Invoke(strip, "UpdateTrayMenuState");
                Assert(startup.Checked && show.Enabled && !hide.Enabled &&
                    !show.Checked && hide.Checked,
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
                Assert(!show.Enabled && hide.Enabled && show.Checked && !hide.Checked,
                    "The tray show/hide commands did not update after the strip was shown.");
                hide.PerformClick();
                Pump();
                Assert(!strip.Visible && group.Projects.Count == 2 && timer.Enabled &&
                    show.Enabled && !hide.Enabled && !show.Checked && hide.Checked,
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
                Assert(startup.Checked && !removeStartup.Available,
                    "The tray setting did not reflect an externally added own Run entry.");

                int warningCount = warnings.Count;
                store.CommandLine = "\"C:\\Old Location\\VSCTabs.exe\" --tray";
                Invoke(strip, "UpdateTrayMenuState");
                Assert(!startup.Checked && startup.Enabled && removeStartup.Available &&
                    removeStartup.Text.IndexOf("stale", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    warnings.Count == warningCount + 1,
                    "A stale Run entry was presented as disabled without a warning or " +
                    "safe removal action. Checked=" + startup.Checked + ", enabled=" +
                    startup.Enabled + ", removeVisible=" + removeStartup.Available +
                    ", removeText=" + removeStartup.Text + ", warnings=" +
                    warnings.Count + ", expected=" + (warningCount + 1) + ".");
                int deletesBeforeStaleRemoval = store.DeleteAttempts;
                removeStartup.PerformClick();
                Assert(store.CommandLine == null && !removeStartup.Available &&
                    store.DeleteAttempts == deletesBeforeStaleRemoval + 1,
                    "Removing a stale Run entry required replacement or did not delete it.");

                warningCount = warnings.Count;
                store.InvalidValue = true;
                Invoke(strip, "UpdateTrayMenuState");
                Assert(!startup.Checked && startup.Enabled && removeStartup.Available &&
                    removeStartup.Text.IndexOf("invalid", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    warnings.Count == warningCount + 1,
                    "An invalid Run entry was not distinct from a missing setting.");
                removeStartup.PerformClick();
                Assert(!store.InvalidValue && store.CommandLine == null &&
                    !removeStartup.Available,
                    "Removing an invalid Run entry required writing a replacement.");

                store.CommandLine = StartupRegistration.BuildCommandLine(executable);
                Invoke(strip, "UpdateTrayMenuState");
                warningCount = warnings.Count;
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

        private static void TestCrossMonitorGroupDrag()
        {
            Rectangle physicalWork = Screen.PrimaryScreen.WorkingArea;
            int splitWidth = physicalWork.Width / 2;
            Rectangle sourceWork = new Rectangle(physicalWork.Left, physicalWork.Top,
                splitWidth, physicalWork.Height);
            Rectangle destinationWork = new Rectangle(physicalWork.Left + splitWidth,
                physicalWork.Top, physicalWork.Width - splitWidth, physicalWork.Height);
            int sourceWidth = Math.Min(520, Math.Max(320, sourceWork.Width - 100));
            int sourceHeight = Math.Min(380, Math.Max(220, sourceWork.Height - 180));
            int placements = 0;
            TestWindow first = new TestWindow("Drag destination A - Visual Studio Code",
                new Rectangle(sourceWork.Left + 40, sourceWork.Top + 70,
                    sourceWidth, sourceHeight));
            TestWindow second = new TestWindow("Drag destination B - Visual Studio Code",
                new Rectangle(sourceWork.Left + 80, sourceWork.Top + 110,
                    sourceWidth, sourceHeight));
            var group = new ProjectGroup(
                delegate(IntPtr window, Rectangle target)
                {
                    if (window == first.Handle) placements++;
                    return Native.Place(window, target);
                },
                delegate(Rectangle body)
                {
                    int sourceOverlap = IntersectionArea(body, sourceWork);
                    int destinationOverlap = IntersectionArea(body, destinationWork);
                    return destinationOverlap > sourceOverlap ? destinationWork : sourceWork;
                });
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            var handles = new List<IntPtr> { first.Handle, second.Handle };
            var strip = new TabStrip(delegate { return handles; }, launcher, group);
            try
            {
                strip.Show();
                Pump();
                ((System.Windows.Forms.Timer)GetField(strip, "timer")).Stop();
                group.Scan(handles, first.Handle);
                Project selected = group.Projects.Single(project =>
                    project.Window == first.Handle);
                group.Select(selected, false, false);
                Invoke(strip, "RebuildTabs");
                Invoke(strip, "PositionStripAtDpi", 96u);
                Pump();

                Project active = group.Active;
                Project[] order = group.Projects.ToArray();
                Assert(active != null && active.Window == first.Handle &&
                    order.Length == 2,
                    "The synthetic drag test did not establish the active group identity.");
                var tabs = (ToolStrip)GetField(strip, "tabs");
                Assert(tabs.Items.OfType<ToolStripButton>()
                        .Where(item => item.Tag is Project)
                        .Select(item => (Project)item.Tag)
                        .SequenceEqual(order),
                    "The synthetic drag test did not retain the displayed tab order.");

                placements = 0;
                Invoke(strip, "WindowLocationChanged", active.Window);
                Assert((bool)GetField(strip, "locationUpdatePending"),
                    "The stale location callback was not queued before the drag.");

                var gesture = (DragGesture)GetField(strip, "groupDrag");
                var grip = (Label)GetField(strip, "grip");
                Point offset = new Point(12, 9);
                Point start = new Point(strip.Left + offset.X, strip.Top + offset.Y);
                Assert((bool)Invoke(strip, "BeginGroupDragAt", grip, true, true, start),
                    "The synthetic group drag could not begin.");
                Assert(gesture.PointerPending && !gesture.Dragging &&
                    object.ReferenceEquals(GetField(strip, "dragCapture"), grip),
                    "Beginning the group drag did not retain the pointer and source.");

                Rectangle sourceBody = group.Body;
                Point firstStripLocation = new Point(destinationWork.Left + 80,
                    destinationWork.Top + 75);
                Point firstPointer = new Point(firstStripLocation.X + offset.X,
                    firstStripLocation.Y + offset.Y);
                Invoke(strip, "MoveGroupDragAt", firstPointer);
                Rectangle firstBody = ProjectGroup.FitToWorkingArea(
                    new Rectangle(firstStripLocation.X, firstStripLocation.Y + strip.Height,
                        sourceBody.Width, sourceBody.Height), destinationWork, false, strip.Height);
                Assert(gesture.Dragging && strip.Location == firstStripLocation &&
                    group.Body == firstBody && placements == 1 &&
                    BoundsEqual(Native.Bounds(active.Window), firstBody, 1),
                    "The strip moved away from its active window during a drag.");

                for (int update = 0; update < 4; update++)
                    Invoke(strip, "UpdateGroup", update % 2 == 0);
                Invoke(strip, "WindowLocationChanged", active.Window);
                Assert(strip.Location == firstStripLocation &&
                    group.Body == firstBody && placements == 1,
                    "Timer or location updates fought an active group drag.");

                int firstStripHeight = strip.Height;
                Invoke(strip, "PositionStripAtDpi", 144u);
                Assert(gesture.PointerPending && gesture.Dragging &&
                    object.ReferenceEquals(GetField(strip, "dragCapture"), grip) &&
                    strip.Left == firstStripLocation.X &&
                    strip.Top == firstStripLocation.Y + firstStripHeight - strip.Height &&
                    strip.Bottom == group.Body.Top,
                    "A DPI layout update canceled or relocated an active cross-monitor drag.");
                Invoke(strip, "PositionStripAtDpi", 96u);
                Assert(strip.Left == firstStripLocation.X && strip.Bottom == group.Body.Top,
                    "Returning to 96 DPI detached the strip from the active window.");

                Point finalStripLocation = new Point(Math.Min(destinationWork.Left + 190,
                    physicalWork.Right - sourceBody.Width - 20),
                    destinationWork.Top + 125);
                Point finalPointer = new Point(finalStripLocation.X + offset.X,
                    finalStripLocation.Y + offset.Y);
                Invoke(strip, "MoveGroupDragAt", finalPointer);
                Assert(strip.Location == finalStripLocation,
                    "The strip stopped following the pointer before drag completion.");

                strip.BeginInvoke(new Action(delegate
                {
                    Invoke(strip, "UpdateGroup", false);
                    Invoke(strip, "WindowLocationChanged", active.Window);
                }));
                int finalDropHeight = strip.Height;
                Invoke(strip, "EndGroupDragAt", finalPointer, false, false);
                Assert(!gesture.PointerPending && !gesture.Dragging &&
                    GetField(strip, "dragCapture") == null && placements == 2,
                    "Ending the group drag moved an already-placed window again.");

                int finalStripHeight = TabStripLayout.ForDpi(
                    Native.GetDpiForWindow(active.Window)).StripHeight;
                Rectangle expectedBody = ProjectGroup.FitToWorkingArea(
                    new Rectangle(finalStripLocation.X,
                        finalStripLocation.Y + finalDropHeight,
                        sourceBody.Width, sourceBody.Height),
                    destinationWork, false, finalDropHeight);
                Rectangle expectedStrip = new Rectangle(expectedBody.X,
                    expectedBody.Y - finalStripHeight, expectedBody.Width, finalStripHeight);
                Assert(group.Active == active && group.Projects.SequenceEqual(order) &&
                    group.Body == expectedBody && strip.Bounds == expectedStrip &&
                    BoundsEqual(Native.Bounds(active.Window), expectedBody, 1),
                    "Drag completion did not commit the final synthetic-monitor placement: " +
                    "body=" + group.Body + ", expected body=" + expectedBody +
                    ", strip=" + strip.Bounds + ", expected strip=" + expectedStrip +
                    ", native=" + Native.Bounds(active.Window) +
                    ", active=" + (group.Active == active) + ".");

                for (int update = 0; update < 4; update++)
                {
                    Invoke(strip, "WindowLocationChanged", active.Window);
                    Invoke(strip, "UpdateGroup", update % 2 == 0);
                    Pump();
                }
                Assert(group.Active == active && group.Projects.SequenceEqual(order) &&
                    group.Body == expectedBody && strip.Bounds == expectedStrip &&
                    placements == 2,
                    "Queued callbacks re-snapped the committed group or moved it more than once.");
                Assert(tabs.Items.OfType<ToolStripButton>()
                        .Where(item => item.Tag is Project)
                        .Select(item => (Project)item.Tag)
                        .SequenceEqual(order) &&
                    tabs.Items.OfType<ToolStripButton>().Single(
                        item => object.ReferenceEquals(item.Tag, active)).Checked,
                    "Queued drag callbacks changed tab identity, order, or active selection.");

                Point cancelStart = new Point(strip.Left + offset.X, strip.Top + offset.Y);
                Assert((bool)Invoke(strip, "BeginGroupDragAt", grip, true, true, cancelStart),
                    "The group drag cancellation scenario could not begin.");
                Point cancelPointer = new Point(sourceWork.Left + 240 + offset.X,
                    sourceWork.Top + 65 + offset.Y);
                Invoke(strip, "MoveGroupDragAt", cancelPointer);
                Invoke(strip, "UpdateGroup", true);
                Invoke(strip, "WindowLocationChanged", active.Window);
                Invoke(strip, "CancelGroupDrag");
                Pump();
                Assert(group.Active == active && group.Projects.SequenceEqual(order) &&
                    group.Body == expectedBody && placements == 4 &&
                    strip.Bounds == expectedStrip && !gesture.PointerPending &&
                    !gesture.Dragging,
                    "Cancelling a group drag changed committed group geometry or identity.");

                Point reverseOffset = new Point(12, 9);
                Point reverseStart = new Point(strip.Left + reverseOffset.X,
                    strip.Top + reverseOffset.Y);
                Point reversePointer = new Point(destinationWork.Left - 8,
                    destinationWork.Top + 85);
                Assert((bool)Invoke(strip, "BeginGroupDragAt", grip, true, true, reverseStart),
                    "The leftward edge-crossing drag could not begin.");
                Invoke(strip, "MoveGroupDragAt", reversePointer);
                Assert(strip.Location == new Point(group.Body.X, group.Body.Y - strip.Height),
                    "The strip detached while crossing back to the left-hand monitor.");
                Rectangle reverseCandidate = new Rectangle(reversePointer.X - reverseOffset.X,
                    reversePointer.Y - reverseOffset.Y + strip.Height,
                    group.Body.Width, group.Body.Height);
                Assert(IntersectionArea(reverseCandidate, destinationWork) >
                    IntersectionArea(reverseCandidate, sourceWork),
                    "The leftward test did not leave most of the window on the old monitor.");
                Rectangle reverseBody = ProjectGroup.FitToWorkingArea(reverseCandidate,
                    physicalWork, false, strip.Height);
                Assert(group.Body == reverseBody &&
                    IntersectionArea(group.Body, sourceWork) > 0 &&
                    IntersectionArea(group.Body, destinationWork) > 0,
                    "The leftward preview snapped instead of overlapping both monitors.");
                Invoke(strip, "EndGroupDragAt", reversePointer, false, false);
                Assert(group.Body == reverseBody && strip.Left == reverseBody.Left &&
                    BoundsEqual(Native.Bounds(active.Window), reverseBody, 1),
                    "A leftward pointer crossing committed the window to the old monitor: " +
                    group.Body + ", expected " + reverseBody + ".");
                for (int update = 0; update < 4; update++)
                {
                    Invoke(strip, "WindowLocationChanged", active.Window);
                    Invoke(strip, "UpdateGroup", update % 2 == 0);
                    Pump();
                }
                Assert(group.Body == reverseBody &&
                    IntersectionArea(group.Body, sourceWork) > 0 &&
                    IntersectionArea(group.Body, destinationWork) > 0,
                    "Polling snapped a released window back into one monitor.");

                Point forwardOffset = new Point(Math.Min(group.Body.Width - 24,
                    group.Body.Width / 2 + 60), 9);
                Point forwardStart = new Point(strip.Left + forwardOffset.X,
                    strip.Top + forwardOffset.Y);
                Point forwardPointer = new Point(destinationWork.Left + 20,
                    destinationWork.Top + 85);
                Assert((bool)Invoke(strip, "BeginGroupDragAt", tabs, true, true, forwardStart),
                    "The rightward edge-crossing drag could not begin.");
                Invoke(strip, "MoveGroupDragAt", forwardPointer);
                Assert(strip.Location == new Point(group.Body.X, group.Body.Y - strip.Height),
                    "The strip detached while crossing to the right-hand monitor.");
                Rectangle forwardCandidate = new Rectangle(forwardPointer.X - forwardOffset.X,
                    forwardPointer.Y - forwardOffset.Y + strip.Height,
                    group.Body.Width, group.Body.Height);
                Assert(IntersectionArea(forwardCandidate, sourceWork) >
                    IntersectionArea(forwardCandidate, destinationWork),
                    "The rightward test did not leave most of the window on the old monitor.");
                Rectangle forwardBody = ProjectGroup.FitToWorkingArea(forwardCandidate,
                    physicalWork, false, strip.Height);
                Assert(group.Body == forwardBody &&
                    IntersectionArea(group.Body, sourceWork) > 0 &&
                    IntersectionArea(group.Body, destinationWork) > 0,
                    "The rightward preview snapped instead of overlapping both monitors.");
                Invoke(strip, "EndGroupDragAt", forwardPointer, false, false);
                Assert(group.Body == forwardBody && strip.Left == forwardBody.Left &&
                    BoundsEqual(Native.Bounds(active.Window), forwardBody, 1),
                    "A rightward pointer crossing committed the window to the old monitor: " +
                    group.Body + ", expected " + forwardBody + ".");
                for (int update = 0; update < 4; update++)
                {
                    Invoke(strip, "WindowLocationChanged", active.Window);
                    Invoke(strip, "UpdateGroup", update % 2 == 0);
                    Pump();
                }
                Assert(group.Body == forwardBody && strip.Left == forwardBody.Left &&
                    group.Active == active && group.Projects.SequenceEqual(order) &&
                    BoundsEqual(Native.Bounds(active.Window), forwardBody, 1),
                    "Queued callbacks moved a pointer-targeted window back to the old monitor.");

                Project other = order.Single(project => project != active);
                group.Select(other, false, false);
                Assert(group.Active == other && group.Body == forwardBody &&
                    BoundsEqual(Native.Bounds(other.Window), forwardBody, 1),
                    "Switching projects snapped a shared overlapping window into one monitor.");
                group.Select(active, false, false);
                Assert(group.Active == active && group.Body == forwardBody &&
                    BoundsEqual(Native.Bounds(active.Window), forwardBody, 1),
                    "Switching back did not preserve the shared overlapping geometry.");

                Point edgeStart = new Point(strip.Left + reverseOffset.X, strip.Top + reverseOffset.Y);
                Point edgePointer = new Point(sourceWork.Left + 3, sourceWork.Top + 85);
                Assert((bool)Invoke(strip, "BeginGroupDragAt", grip, true, true, edgeStart),
                    "The edge-clamping drag could not begin.");
                Invoke(strip, "MoveGroupDragAt", edgePointer);
                Assert(group.Body.Left == sourceWork.Left && strip.Left == group.Body.Left &&
                    strip.Bottom == group.Body.Top &&
                    BoundsEqual(Native.Bounds(active.Window), group.Body, 1),
                    "The strip detached from the active window when it reached the working-area edge.");
                Invoke(strip, "CancelGroupDrag");
                Assert(group.Body == forwardBody && strip.Left == forwardBody.Left &&
                    BoundsEqual(Native.Bounds(active.Window), forwardBody, 1),
                    "Canceling an edge-clamped drag did not restore the committed group.");

                group.ToggleMaximize();
                Invoke(strip, "PositionStrip");
                Point maximizedStart = new Point(strip.Left + reverseOffset.X,
                    strip.Top + reverseOffset.Y);
                Assert(group.Maximized &&
                    (bool)Invoke(strip, "BeginGroupDragAt", grip, true, true, maximizedStart),
                    "A maximized group could not begin a cross-monitor drag.");
                Invoke(strip, "MoveGroupDragAt", reversePointer);
                Invoke(strip, "EndGroupDragAt", reversePointer, false, false);
                Rectangle maximizedDrag = ProjectGroup.FitToWorkingArea(
                    new Rectangle(reversePointer.X - reverseOffset.X,
                        reversePointer.Y - reverseOffset.Y + strip.Height,
                        forwardBody.Width, forwardBody.Height), physicalWork, false, strip.Height);
                Assert(!group.Maximized && group.Body.Width == forwardBody.Width &&
                    group.Body.Height == forwardBody.Height &&
                    group.Body == maximizedDrag &&
                    BoundsEqual(Native.Bounds(active.Window), group.Body, 1),
                    "A maximized group did not restore its normal size on the pointer monitor.");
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

        private static void TestPhysicalGroupDragBetweenMonitors()
        {
            Screen source = Screen.PrimaryScreen;
            Screen destination = Screen.AllScreens.FirstOrDefault(screen =>
                screen.DeviceName != source.DeviceName && screen.WorkingArea.Width >= 420 &&
                screen.WorkingArea.Height >= 320);
            if (destination == null || source.WorkingArea.Width < 420 || source.WorkingArea.Height < 320)
            {
                Console.WriteLine("[SKIP] Two usable physical monitors are not available.");
                return;
            }
            Rectangle sourceWork = source.WorkingArea;
            Rectangle destinationWork = destination.WorkingArea;
            int width = Math.Min(480, Math.Min(sourceWork.Width, destinationWork.Width) - 80);
            int height = Math.Min(300, Math.Min(sourceWork.Height, destinationWork.Height) - 120);
            var window = new TestWindow("Physical drag - Visual Studio Code",
                new Rectangle(sourceWork.Left + 40, sourceWork.Top + 70, width, height));
            var launcher = new VsCodeLauncher(new TestExecutableStore(new string[0]),
                delegate(string path) { return false; },
                delegate(string path) { return false; },
                delegate(ProcessStartInfo start) { return true; },
                @"C:\Local AppData", @"C:\Program Files", @"C:\Program Files (x86)");
            var handles = new List<IntPtr> { window.Handle };
            var warnings = new List<string>();
            var placementDetails = new List<string>();
            var group = new ProjectGroup(delegate(IntPtr handle, Rectangle target)
            {
                Native.Rect beforeRaw, afterRaw;
                GetWindowRect(handle, out beforeRaw);
                Rectangle beforeVisible = Native.Bounds(handle);
                uint beforeDpi = Native.GetDpiForWindow(handle);
                bool placed = Native.Place(handle, target);
                GetWindowRect(handle, out afterRaw);
                placementDetails.Add("target " + target + ", raw " + beforeRaw.Bounds +
                    " -> " + afterRaw.Bounds + ", visible " + beforeVisible + " -> " +
                    Native.Bounds(handle) + ", DPI " + beforeDpi + " -> " +
                    Native.GetDpiForWindow(handle) + ", accepted " + placed);
                return placed;
            });
            var strip = new TabStrip(delegate { return handles; }, launcher, group);
            try
            {
                strip.Show();
                Pump();
                Assert(Native.TryFocus(strip.Handle),
                    "The physical drag fixture could not foreground its tab strip.");
                ((System.Windows.Forms.Timer)GetField(strip, "timer")).Stop();
                group.Warning = delegate(string message) { warnings.Add(message); };
                group.Scan(handles, window.Handle);
                Project active = group.Projects.Single();
                group.Select(active, false, false);
                Invoke(strip, "RebuildTabs");
                Invoke(strip, "PositionStrip");
                var grip = (Label)GetField(strip, "grip");
                var tabs = (ToolStrip)GetField(strip, "tabs");
                var gesture = (DragGesture)GetField(strip, "groupDrag");
                Point originalCursor = Cursor.Position;
                bool mouseDown = false;

                try
                {
                    for (int index = 0; index < 2; index++)
                    {
                        Screen target = index == 0 ? destination : source;
                        Rectangle work = target.WorkingArea;
                        Point start = index == 0
                            ? grip.PointToScreen(new Point(grip.Width / 2, grip.Height / 2))
                            : tabs.PointToScreen(new Point(tabs.ClientSize.Width - 12,
                                tabs.ClientSize.Height / 2));
                        if (index == 1)
                            Assert(tabs.GetItemAt(tabs.PointToClient(start)) == null,
                                "The physical blank-strip drag did not start on blank space.");
                        Point offset = new Point(start.X - strip.Left, start.Y - strip.Top);
                        Point point = new Point(work.Left + work.Width / 2,
                            work.Top + Math.Min(140, work.Height / 2));
                        Assert(Screen.FromPoint(point).DeviceName == target.DeviceName,
                            "Windows did not resolve the physical test point to its target: " +
                            point + ", " + Screen.FromPoint(point).DeviceName + ", " + target.DeviceName);
                        MovePhysicalMouse(start);
                        Pump();
                        mouseDown = true;
                        mouse_event(2, 0, 0, 0, UIntPtr.Zero);
                        Pump();
                        Assert(gesture.PointerPending &&
                            object.ReferenceEquals(GetField(strip, "dragCapture"), index == 0 ? (Control)grip : tabs),
                            "A real mouse press did not start a physical group drag: " + index +
                            ", foreground " + Native.GetForegroundWindow() + ", strip " + strip.Handle +
                            ", cursor " + Cursor.Position + ", start " + start + ".");
                        Rectangle beforeMovement = group.Body;
                        MovePhysicalMouse(new Point(start.X + 20, start.Y));
                        Pump();
                        Assert(group.Body.X != beforeMovement.X &&
                            BoundsEqual(Native.Bounds(active.Window), group.Body, 1) &&
                            strip.Left == group.Body.X && strip.Bottom == group.Body.Top,
                            "The strip detached on the starting monitor before crossing displays: " +
                            "strip " + strip.Bounds + ", window " + Native.Bounds(active.Window) +
                            ", before " + beforeMovement + ", start " + start + ", cursor " + Cursor.Position + ".");
                        MovePhysicalMouse(point);
                        Pump();
                        Assert(gesture.Dragging &&
                            Math.Abs(strip.Left - (point.X - offset.X)) <= 3 &&
                            Math.Abs(strip.Top - (point.Y - offset.Y)) <= 3,
                            "A physical drag preview did not follow the pointer: " + strip.Location +
                            ", " + point + ", offset " + offset + ", start " + start +
                            ", body " + group.Body + ", target " + work +
                            ", dragging " + gesture.Dragging + ".");
                        Assert(Screen.FromRectangle(group.Body).DeviceName == target.DeviceName &&
                            work.Contains(group.Body) &&
                            BoundsEqual(Native.Bounds(active.Window), group.Body, 1),
                            "The VS Code window stayed on the old monitor before mouse release: " +
                            group.Body + ", target " + work + ".");
                        Assert((uint)Invoke(strip, "GetLayoutDpi") == Native.GetDpiForPoint(point),
                            "The preview used the old window DPI instead of the pointer monitor DPI.");
                        mouse_event(4, 0, 0, 0, UIntPtr.Zero);
                        mouseDown = false;
                        Pump();
                        Assert(Screen.FromRectangle(group.Body).DeviceName == target.DeviceName,
                            "A physical drag did not commit its destination: " + group.Body +
                            ", target " + work + ", strip " + strip.Bounds +
                            ", warnings " + String.Join("; ", warnings.ToArray()) +
                            ", details " + String.Join("; ", placementDetails.ToArray()) + ".");
                        Pump();
                        Invoke(strip, "WindowLocationChanged", active.Window);
                        Invoke(strip, "UpdateGroup", false);
                        Pump();
                        Rectangle nativeBody = Native.Bounds(active.Window);
                        Assert(group.Active == active && BoundsEqual(group.Body, nativeBody, 1) &&
                            work.Contains(group.Body) &&
                            Screen.FromRectangle(nativeBody).DeviceName == target.DeviceName &&
                            Screen.FromRectangle(strip.Bounds).DeviceName == target.DeviceName &&
                            Native.GetDpiForPoint(point) == Native.GetDpiForWindow(active.Window),
                            "A physical drag did not retain its destination: " + nativeBody +
                            ", target " + work + ", group " + group.Body + ".");
                    }
                }
                finally
                {
                    if (mouseDown) mouse_event(4, 0, 0, 0, UIntPtr.Zero);
                    mouseDown = false;
                    MovePhysicalMouse(originalCursor);
                    Pump();
                }

                Rectangle beforeCancel = group.Body;
                Point cancelStart = grip.PointToScreen(new Point(grip.Width / 2, grip.Height / 2));
                Point cancelDestination = new Point(destinationWork.Left + destinationWork.Width / 2,
                    destinationWork.Top + 140);
                try
                {
                    MovePhysicalMouse(cancelStart);
                    Pump();
                    mouseDown = true;
                    mouse_event(2, 0, 0, 0, UIntPtr.Zero);
                    Pump();
                    MovePhysicalMouse(cancelDestination);
                    Pump();
                    Assert(Screen.FromRectangle(group.Body).DeviceName == destination.DeviceName,
                        "The cancellation test did not first move the native window to the destination.");
                    Invoke(strip, "CancelGroupDrag");
                    Assert(group.Body == beforeCancel &&
                        BoundsEqual(Native.Bounds(active.Window), beforeCancel, 1),
                        "Canceling a physical cross-monitor drag did not restore the original window.");
                }
                finally
                {
                    if (mouseDown) mouse_event(4, 0, 0, 0, UIntPtr.Zero);
                    mouseDown = false;
                    MovePhysicalMouse(originalCursor);
                    Pump();
                }

                Assert(group.ReleaseAll().Count == 0, "The physical drag window could not be released.");
                Invoke(strip, "RebuildTabs");
                Invoke(strip, "PositionStrip");
                Point idleOffset = new Point(12, 9);
                Point idleStart = new Point(strip.Left + idleOffset.X, strip.Top + idleOffset.Y);
                Point idlePoint = new Point(destinationWork.Left + destinationWork.Width / 2,
                    destinationWork.Top + Math.Min(140, destinationWork.Height / 2));
                Assert((bool)Invoke(strip, "BeginGroupDragAt", grip, true, true, idleStart),
                    "An idle strip drag could not begin.");
                Invoke(strip, "MoveGroupDragAt", idlePoint);
                Invoke(strip, "EndGroupDragAt", idlePoint, false, false);
                Invoke(strip, "UpdateGroup", false);
                Pump();
                Assert(group.Active == null && destinationWork.Contains(strip.Bounds) &&
                    Screen.FromRectangle(strip.Bounds).DeviceName == destination.DeviceName,
                    "An idle strip drag did not retain the physical destination monitor.");
            }
            finally
            {
                strip.Close();
                Pump();
                strip.Dispose();
                window.Close();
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
            var warnings = new List<string>();
            var strip = new TabStrip(delegate { return handles; }, launcher, null,
                new StartupRegistration(new TestStartupRegistrationStore(),
                    @"C:\VSCTabs\VSCTabs.exe", delegate(string path) { return null; }),
                new TestTraySettingsStore(), delegate(string warning) { warnings.Add(warning); },
                false);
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
                Assert(warnings.Any(warning =>
                    warning.IndexOf("Windows could not start", StringComparison.OrdinalIgnoreCase) >= 0),
                    "A failed New Window launch did not report its error without a modal dialog.");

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

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool PostMessage(IntPtr handle, int message,
            IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindow(IntPtr className, string title);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr handle, out Native.Rect rect);

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);

        private static void MovePhysicalMouse(Point point)
        {
            Cursor.Position = point;
        }

        private static bool BoundsEqual(Rectangle first, Rectangle second, int tolerance)
        {
            return Math.Abs(first.Left - second.Left) <= tolerance &&
                Math.Abs(first.Top - second.Top) <= tolerance &&
                Math.Abs(first.Right - second.Right) <= tolerance &&
                Math.Abs(first.Bottom - second.Bottom) <= tolerance;
        }

        private static int IntersectionArea(Rectangle first, Rectangle second)
        {
            Rectangle overlap = Rectangle.Intersect(first, second);
            return overlap.IsEmpty ? 0 : overlap.Width * overlap.Height;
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

        private sealed class TestExecutableStore :
            IVsCodeExecutableStore, IVsCodeExecutableIdentityStore
        {
            internal string[] Paths;
            internal Dictionary<string, string> Identities =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            internal int Saves;
            internal bool ThrowOnSave;

            internal TestExecutableStore(string[] paths)
            {
                Paths = paths == null ? new string[0] : paths.ToArray();
            }

            internal TestExecutableStore(VsCodeExecutableSetting[] settings)
            {
                Paths = settings == null
                    ? new string[0]
                    : settings.Select(setting => setting.Path).ToArray();
                if (settings == null) return;
                foreach (VsCodeExecutableSetting setting in settings)
                    if (VsCodeLauncher.IsValidSha256(setting.Sha256))
                        Identities[setting.Path] = setting.Sha256;
            }

            public string[] Load()
            {
                return Paths.ToArray();
            }

            public VsCodeExecutableSetting[] LoadWithIdentities()
            {
                return Paths.Select(delegate(string path)
                {
                    string identity;
                    Identities.TryGetValue(path, out identity);
                    return new VsCodeExecutableSetting(path, identity);
                }).ToArray();
            }

            public void Save(string[] paths)
            {
                SaveWithIdentities(paths.Select(path =>
                    new VsCodeExecutableSetting(path, null)).ToArray());
            }

            public void SaveWithIdentities(VsCodeExecutableSetting[] settings)
            {
                if (ThrowOnSave) throw new IOException("Injected settings write failure.");
                Paths = settings.Select(setting => setting.Path).ToArray();
                Identities.Clear();
                foreach (VsCodeExecutableSetting setting in settings)
                    if (VsCodeLauncher.IsValidSha256(setting.Sha256))
                        Identities[setting.Path] = setting.Sha256;
                Saves++;
            }

            internal string GetIdentity(string path)
            {
                string identity;
                return Identities.TryGetValue(path, out identity) ? identity : null;
            }
        }

        private sealed class TestStartupRegistrationStore :
            IStartupRegistrationStore, IStartupRegistrationStateStore,
            IStartupRegistrationCompareStore
        {
            internal string CommandLine;
            internal string[] CommandLines;
            internal bool InvalidValue;
            internal int ReadAttempts;
            internal int WriteAttempts;
            internal int CompareAttempts;
            internal int DeleteAttempts;
            internal bool FailRead;
            internal bool FailWrite;
            internal bool FailDelete;
            internal Action BeforeCompare = delegate { };

            public bool TryRead(out string commandLine, out string error)
            {
                ReadAttempts++;
                commandLine = InvalidValue ? null : CommandLines != null
                    ? CommandLines.Length > 0 ? CommandLines[0] : null
                    : CommandLine;
                error = FailRead ? "Injected startup read failure." : null;
                if (!FailRead && InvalidValue)
                    error = "Injected non-text startup value.";
                return !FailRead && !InvalidValue;
            }

            public bool TryReadState(out StartupRegistrationReadResult result, out string error)
            {
                ReadAttempts++;
                result = new StartupRegistrationReadResult(
                    CommandLines ?? (InvalidValue || CommandLine == null
                        ? new string[0]
                        : new[] { CommandLine }),
                    InvalidValue);
                error = FailRead ? "Injected startup read failure." : null;
                return !FailRead;
            }

            public bool TryWrite(string value, out string error)
            {
                WriteAttempts++;
                error = FailWrite ? "Injected startup write failure." : null;
                if (FailWrite) return false;
                CommandLine = value;
                CommandLines = null;
                InvalidValue = false;
                return true;
            }

            public bool TryCompareAndWrite(string expected, string value, out bool written,
                out string error)
            {
                CompareAttempts++;
                written = false;
                if (BeforeCompare != null) BeforeCompare();
                if (FailRead)
                {
                    error = "Injected startup compare failure.";
                    return false;
                }
                string current = CommandLines != null
                    ? CommandLines.Length == 1 ? CommandLines[0] : null
                    : CommandLine;
                if (InvalidValue || !String.Equals(current, expected, StringComparison.Ordinal))
                {
                    error = null;
                    return true;
                }
                WriteAttempts++;
                if (FailWrite)
                {
                    error = "Injected startup write failure.";
                    return false;
                }
                CommandLine = value;
                CommandLines = null;
                InvalidValue = false;
                written = true;
                error = null;
                return true;
            }

            public bool TryDelete(out string error)
            {
                DeleteAttempts++;
                error = FailDelete ? "Injected startup delete failure." : null;
                if (FailDelete) return false;
                CommandLine = null;
                CommandLines = null;
                InvalidValue = false;
                return true;
            }
        }

        private sealed class TestStartupRegistrationStoreWithoutCompare :
            IStartupRegistrationStore, IStartupRegistrationStateStore
        {
            private readonly TestStartupRegistrationStore store;

            internal TestStartupRegistrationStoreWithoutCompare(TestStartupRegistrationStore store)
            {
                this.store = store;
            }

            public bool TryRead(out string commandLine, out string error)
            {
                return store.TryRead(out commandLine, out error);
            }

            public bool TryReadState(out StartupRegistrationReadResult result, out string error)
            {
                return store.TryReadState(out result, out error);
            }

            public bool TryWrite(string commandLine, out string error)
            {
                return store.TryWrite(commandLine, out error);
            }

            public bool TryDelete(out string error)
            {
                return store.TryDelete(out error);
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
