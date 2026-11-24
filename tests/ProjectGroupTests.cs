using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace CodeWindowTabs
{
    internal static class ProjectGroupTests
    {
        private static int failures;

        [STAThread]
        private static int Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Run("group discovery, switching, release, reinclude, geometry, and restoration", TestGroupLifecycle);
            Run("failed placement preserves the valid group state and warning is deduplicated", TestFailedPlacement);
            Run("side-by-side entry validates targets, enforces width, and creates equal panes",
                TestSideBySideEntry);
            Run("side-by-side entry reports insufficient height without committing state",
                TestSideBySideFitWarnings);
            Run("maximized split restore and drag preserve narrow single-view geometry",
                TestMaximizedSideBySideNarrowRestore);
            Run("maximized split derives a valid restore body from a short normal window",
                TestMaximizedSideBySideShortRestore);
            Run("normal selection exits a restored split at single-view geometry",
                TestRestoredSideBySideSelectExit);
            Run("active and inactive split release preserve single-view geometry",
                TestRestoredSideBySideReleaseExit);
            Run("split close recovery preserves single-view geometry",
                TestRestoredSideBySideCloseExit);
            Run("split external invalidation preserves single-view geometry",
                TestRestoredSideBySideExternalExit);
            Run("side-by-side foreground, selection, drag, and maximize transitions remain valid",
                TestSideBySideTransitions);
            Run("split-member release, close, and external invalidation repair the group",
                TestSideBySideRecovery);
            Run("failed side-by-side placement rolls back and ReleaseAll restores split windows",
                TestSideBySideRollback);
            if (failures == 0) Console.WriteLine("All Code Window Tabs tests passed.");
            else Console.Error.WriteLine(failures + " test group(s) failed.");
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

        private static void TestGroupLifecycle()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Alpha - Visual Studio Code",
                new Rectangle(work.Left + 90, work.Top + 80, 560, 360));
            TestWindow second = new TestWindow("Beta - Visual Studio Code",
                new Rectangle(work.Left + 180, work.Top + 120, 600, 390));
            TestWindow unrelated = new TestWindow("Unrelated native window",
                new Rectangle(work.Left + 30, work.Top + 50, 430, 280));
            try
            {
                Pump();
                Rectangle originalFirst = Native.Bounds(first.Handle);
                Rectangle originalSecond = Native.Bounds(second.Handle);
                var handles = new List<IntPtr> { first.Handle, second.Handle };
                var group = new ProjectGroup();

                group.Scan(handles);
                Assert(group.Projects.Count == 2, "Discovery did not enroll exactly the injected handles.");
                Project firstProject = group.Projects.First(p => p.Window == first.Handle);
                Project secondProject = group.Projects.First(p => p.Window == second.Handle);
                group.Select(firstProject, false, false);
                Assert(group.Active == firstProject, "Initial switching did not select the first project.");
                Assert(Native.IsIconic(second.Handle), "The inactive discovered project was not minimized.");

                Assert(Native.TryRestore(second.Handle), "The test could not restore the second native window.");
                Pump();
                group.FollowForeground(second.Handle);
                Assert(group.Active == secondProject, "Foreground-follow did not select a managed project.");
                Assert(Native.IsIconic(first.Handle), "Switching did not minimize the previous active project.");
                Assert(!Native.IsIconic(second.Handle), "Switching left the replacement project minimized.");

                group.FollowForeground(unrelated.Handle);
                Assert(group.Active == secondProject, "An unrelated foreground window changed the group selection.");

                Rectangle moved = Native.Bounds(second.Handle);
                int targetWidth = Math.Min(Math.Max(640, moved.Width), work.Width - 120);
                int targetHeight = Math.Min(Math.Max(430, moved.Height), work.Height - 100);
                second.Bounds = new Rectangle(work.Left + 65, work.Top + 70, targetWidth, targetHeight);
                Pump();
                group.Observe();
                Rectangle sharedBody = group.Body;
                Assert(!BoundsEqual(sharedBody, moved, 1) &&
                    BoundsEqual(sharedBody, Native.Bounds(second.Handle), 1),
                    "User geometry changes were not adopted by the group.");

                group.Select(firstProject, false, false);
                Assert(BoundsEqual(Native.Bounds(first.Handle), sharedBody, 1),
                    "The shared geometry was not applied when switching to the first project.");
                group.Select(secondProject, false, false);
                Assert(BoundsEqual(Native.Bounds(second.Handle), sharedBody, 1),
                    "The shared geometry was not applied when switching back to the second project.");

                Rectangle normal = group.Body;
                group.ToggleMaximize();
                Assert(group.Maximized, "Maximize did not commit group state.");
                Assert(BoundsEqual(Native.Bounds(second.Handle), group.Body, 1),
                    "Maximize geometry was not applied to the active native window.");
                group.ToggleMaximize();
                Assert(!group.Maximized && BoundsEqual(group.Body, normal, 1),
                    "Restore did not recover the prior group size.");

                Point offset = new Point(10, 6);
                group.DragTo(new Point(group.Body.X + offset.X + 24,
                    group.Body.Y + offset.Y - group.StripHeight), offset);
                Assert(BoundsEqual(Native.Bounds(second.Handle), group.Body, 1),
                    "Drag placement did not match committed group geometry.");

                Assert(group.Release(secondProject), "Release did not restore the selected project.");
                Assert(!group.Projects.Contains(secondProject), "Released project remained in the managed list.");
                Assert(!Native.IsIconic(second.Handle) && BoundsEqual(Native.Bounds(second.Handle), originalSecond, 1),
                    "Release did not independently restore the window's original geometry and state.");
                Project activeAfterRelease = group.Active;
                group.FollowForeground(second.Handle);
                Assert(group.Active == activeAfterRelease,
                    "A released foreground window changed the active managed project.");

                second.Bounds = new Rectangle(work.Left + 220, work.Top + 100, 520, 330);
                Pump();
                Rectangle releasedBody = Native.Bounds(second.Handle);
                group.Scan(handles);
                Assert(!Native.IsIconic(second.Handle) && BoundsEqual(Native.Bounds(second.Handle), releasedBody, 1),
                    "A scan minimized or repositioned a released window.");

                group.AllowReleased();
                group.Scan(handles);
                Assert(group.Projects.Count == 2, "Reinclude did not rediscover the released window.");
                secondProject = group.Projects.First(p => p.Window == second.Handle);
                Assert(Native.IsIconic(second.Handle), "Reincluded inactive window was not brought back under group control.");
                Assert(Native.TryRestore(second.Handle), "The test could not restore the reincluded window.");
                group.FollowForeground(second.Handle);
                Assert(group.Active == secondProject, "Reincluded window did not follow the foreground contract.");

                List<Project> failures = group.ReleaseAll();
                if (failures.Count > 0)
                {
                    foreach (Project failure in failures) DescribePlacement(failure);
                }
                Assert(failures.Count == 0, "ReleaseAll reported a restoration failure for healthy windows.");
                Assert(!Native.IsIconic(first.Handle) && BoundsEqual(Native.Bounds(first.Handle), originalFirst, 1),
                    "ReleaseAll did not restore the first project.");
                Assert(!Native.IsIconic(second.Handle) && BoundsEqual(Native.Bounds(second.Handle), releasedBody, 1),
                    "ReleaseAll did not restore the reincluded project's enrollment state.");
                Assert(group.Projects.Count == 0 && group.Active == null,
                    "ReleaseAll did not clear managed state.");
            }
            finally
            {
                first.Close();
                second.Close();
                unrelated.Close();
                Pump();
            }
        }

        private static void TestFailedPlacement()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Placement A - Visual Studio Code",
                new Rectangle(work.Left + 70, work.Top + 90, 560, 360));
            TestWindow second = new TestWindow("Placement B - Visual Studio Code",
                new Rectangle(work.Left + 150, work.Top + 125, 590, 390));
            try
            {
                Pump();
                bool failSecond = false;
                int warnings = 0;
                var group = new ProjectGroup(delegate(IntPtr window, Rectangle target)
                {
                    if (failSecond && window == second.Handle) return false;
                    return Native.Place(window, target);
                });
                group.Warning = delegate { warnings++; };

                group.Scan(new List<IntPtr> { first.Handle, second.Handle });
                Project firstProject = group.Projects.First(p => p.Window == first.Handle);
                Project secondProject = group.Projects.First(p => p.Window == second.Handle);
                group.Select(firstProject, false, false);
                Rectangle validBody = group.Body;

                failSecond = true;
                group.Select(secondProject, false, false);
                Assert(group.Active == firstProject, "Failed placement committed the candidate as active.");
                Assert(group.Body == validBody, "Failed placement committed invalid internal geometry.");
                Assert(!Native.IsIconic(first.Handle),
                    "Failed placement allowed the prior active project to be minimized.");
                Assert(Native.IsIconic(second.Handle),
                    "Failed placement did not restore the candidate window's prior state.");
                Assert(warnings == 1, "The first placement failure did not produce one warning.");

                group.Select(secondProject, false, false);
                Assert(warnings == 1, "Repeated polling emitted a duplicate placement warning.");
                failSecond = false;
                group.Select(secondProject, false, false);
                Assert(group.Active == secondProject, "The group did not recover after placement became valid.");
                Assert(warnings == 1, "A recovered operation emitted an unexpected warning.");

                Assert(group.ReleaseAll().Count == 0, "Failed-placement test cleanup could not restore windows.");
            }
            finally
            {
                first.Close();
                second.Close();
                Pump();
            }
        }

        private static void TestSideBySideEntry()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Split entry A - Visual Studio Code",
                WideBounds(work, 55, 65));
            TestWindow second = new TestWindow("Split entry B - Visual Studio Code",
                WideBounds(work, 115, 105));
            TestWindow third = new TestWindow("Split entry C - Visual Studio Code",
                WideBounds(work, 175, 145));
            TestWindow unrelated = new TestWindow("Split unmanaged - Visual Studio Code",
                WideBounds(work, 235, 185));
            try
            {
                Pump();
                var handles = new List<IntPtr> { first.Handle, second.Handle, third.Handle };
                var group = new ProjectGroup();
                group.Scan(handles, first.Handle);
                Project left = group.Projects.First(p => p.Window == first.Handle);
                Project right = group.Projects.First(p => p.Window == second.Handle);
                Project nonMember = group.Projects.First(p => p.Window == third.Handle);
                group.Select(left, false, false);

                Native.Placement unmanagedPlacement;
                Assert(Native.TryCapture(unrelated.Handle, out unmanagedPlacement),
                    "The unmanaged-target test could not capture its native window.");
                Project unmanaged = new Project(unrelated.Handle, unmanagedPlacement);
                Assert(!group.CanOpenSideBySide(left) &&
                    !group.CanOpenSideBySide(unmanaged) &&
                    !group.OpenSideBySide(left) &&
                    !group.OpenSideBySide(unmanaged),
                    "Side-by-side entry accepted the active or an unmanaged project.");
                var empty = new ProjectGroup();
                Assert(!empty.CanOpenSideBySide(unmanaged) &&
                    !empty.OpenSideBySide(unmanaged),
                    "Side-by-side entry did not require an active managed project.");
                Assert(group.CanOpenSideBySide(right),
                    "A distinct active/target pair was incorrectly rejected.");
                Assert(group.OpenSideBySide(right), "A valid side-by-side pair could not open.");
                AssertSplit(group, left, right);
                Assert(Native.IsIconic(nonMember.Window),
                    "A non-member remained visible after side-by-side entry.");
                Assert(!group.CanOpenSideBySide(nonMember) && !group.OpenSideBySide(nonMember),
                    "Side-by-side entry was allowed while a pair was already open.");

                group.FollowForeground(right.Window);
                Assert(group.Active == right && group.IsSideBySide &&
                    !Native.IsIconic(left.Window) && !Native.IsIconic(right.Window),
                    "Foreground activation of a split pane changed or collapsed the pair.");
                Assert(group.IsLayoutWindow(left.Window) && group.IsLayoutWindow(right.Window),
                    "The shared layout did not monitor both split panes.");

                Assert(group.ReleaseAll().Count == 0,
                    "The side-by-side entry test could not restore healthy windows.");

                TestWindow narrowFirst = new TestWindow("Split narrow A - Visual Studio Code",
                    NarrowBounds(work, 70, 75));
                TestWindow narrowSecond = new TestWindow("Split narrow B - Visual Studio Code",
                    NarrowBounds(work, 130, 115));
                try
                {
                    Pump();
                    int warnings = 0;
                    var narrow = new ProjectGroup();
                    narrow.Warning = delegate { warnings++; };
                    narrow.Scan(new List<IntPtr> { narrowFirst.Handle, narrowSecond.Handle },
                        narrowFirst.Handle);
                    Project target = narrow.Projects.First(p => p.Window == narrowSecond.Handle);
                    Assert(narrow.CanOpenSideBySide(target),
                        "A valid target was not left actionable for the narrow-width warning.");
                    Assert(!narrow.OpenSideBySide(target) && !narrow.OpenSideBySide(target) &&
                        warnings == 1,
                        "A narrow side-by-side rejection did not produce one deduplicated warning.");
                    Assert(narrow.Projects.Count == 2 && !narrow.IsSideBySide,
                        "A narrow rejection corrupted managed group state.");
                    Assert(narrow.ReleaseAll().Count == 0,
                        "The narrow rejection test could not restore its windows.");
                }
                finally
                {
                    narrowFirst.Close();
                    narrowSecond.Close();
                    Pump();
                }
            }
            finally
            {
                first.Close();
                second.Close();
                third.Close();
                unrelated.Close();
                Pump();
            }
        }

        private static void TestSideBySideFitWarnings()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            Rectangle narrow = NarrowBounds(work, 70, 75);
            TestWindow first = new TestWindow("Split fit A - Visual Studio Code",
                narrow);
            TestWindow second = new TestWindow("Split fit B - Visual Studio Code",
                NarrowBounds(work, 130, 115));
            try
            {
                Pump();
                int placements = 0;
                var warnings = new List<string>();
                var group = new ProjectGroup(delegate(IntPtr window, Rectangle bounds)
                {
                    placements++;
                    return Native.Place(window, bounds);
                });
                group.Warning = delegate(string message) { warnings.Add(message); };
                group.Scan(new List<IntPtr> { first.Handle, second.Handle }, first.Handle);
                Project active = group.Projects.First(p => p.Window == first.Handle);
                Project target = group.Projects.First(p => p.Window == second.Handle);

                Rectangle widthOnlyBody = group.Body;
                Assert(widthOnlyBody.Width < 600 && widthOnlyBody.Height >= 180,
                    "The width-only warning test did not start with insufficient width.");
                placements = 0;
                Assert(!group.OpenSideBySide(target) && !group.OpenSideBySide(target),
                    "Width-only side-by-side entry unexpectedly succeeded.");
                Assert(warnings.Count == 1 && placements == 0 &&
                    warnings[0].IndexOf("width", StringComparison.OrdinalIgnoreCase) >= 0,
                    "Width-only entry did not deduplicate its width warning before placement.");

                Rectangle wide = WideBounds(work, 70, 75);
                first.Bounds = new Rectangle(wide.X, wide.Y, wide.Width, 170);
                Pump();
                group.Observe();
                Rectangle heightOnlyBody = group.Body;
                Assert(heightOnlyBody.Width >= 600 && heightOnlyBody.Height < 180,
                    "The height regression did not produce a width-valid, height-invalid body.");
                placements = 0;
                Assert(!group.OpenSideBySide(target) && !group.OpenSideBySide(target),
                    "Height-only side-by-side entry unexpectedly succeeded.");
                Assert(warnings.Count == 2 &&
                    warnings[1].IndexOf("height", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    warnings[1].IndexOf("180", StringComparison.Ordinal) >= 0 &&
                    warnings[1].IndexOf("width", StringComparison.OrdinalIgnoreCase) < 0,
                    "A height-only rejection reused the width warning or omitted its height limit.");
                Assert(!group.IsSideBySide && group.SideBySideLeft == null &&
                    group.SideBySideRight == null && group.Active == active &&
                    group.Body == heightOnlyBody && placements == 0,
                    "A height-only rejection committed split state or attempted placement.");
                Assert(!Native.IsIconic(first.Handle) && Native.IsIconic(second.Handle),
                    "A height-only rejection changed the visible project state.");

                first.Bounds = new Rectangle(narrow.X, narrow.Y, narrow.Width, 170);
                Pump();
                group.Observe();
                Assert(group.Body.Width < 600 && group.Body.Height < 180,
                    "The combined warning test did not produce width and height failures.");
                placements = 0;
                Assert(!group.OpenSideBySide(target) && !group.OpenSideBySide(target),
                    "Combined width-and-height entry unexpectedly succeeded.");
                Assert(warnings.Count == 3 &&
                    warnings[2].IndexOf("width", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    warnings[2].IndexOf("height", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    placements == 0,
                    "A combined rejection did not provide one actionable size warning.");
                Assert(group.ReleaseAll().Count == 0,
                    "The fit-warning test could not restore its windows.");
            }
            finally
            {
                first.Close();
                second.Close();
                Pump();
            }
        }

        private static void TestSideBySideTransitions()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Split transition A - Visual Studio Code",
                WideBounds(work, 60, 70));
            TestWindow second = new TestWindow("Split transition B - Visual Studio Code",
                WideBounds(work, 120, 110));
            TestWindow third = new TestWindow("Split transition C - Visual Studio Code",
                WideBounds(work, 180, 150));
            try
            {
                Pump();
                var group = new ProjectGroup();
                group.Scan(new List<IntPtr> { first.Handle, second.Handle, third.Handle },
                    first.Handle);
                Project a = group.Projects.First(p => p.Window == first.Handle);
                Project b = group.Projects.First(p => p.Window == second.Handle);
                Project c = group.Projects.First(p => p.Window == third.Handle);
                group.Select(a, false, false);

                Assert(group.OpenSideBySide(b), "The transition test could not enter split mode.");
                Rectangle beforeDrag = group.Body;
                Point offset = new Point(14, 7);
                Point cursor = new Point(beforeDrag.Left + offset.X + 32,
                    beforeDrag.Top - group.StripHeight + offset.Y + 21);
                group.DragTo(cursor, offset);
                Assert(!group.Maximized && group.Body.X == beforeDrag.X + 32 &&
                    group.Body.Y == beforeDrag.Y + 21,
                    "Dragging the split group did not move the shared body.");
                AssertSplit(group, a, b);

                Rectangle normal = group.Body;
                group.ToggleMaximize();
                Assert(group.IsSideBySide && group.Maximized,
                    "Maximizing the split group did not retain split state.");
                AssertSplit(group, a, b);
                group.ToggleMaximize();
                Assert(group.IsSideBySide && !group.Maximized && group.Body == normal,
                    "Restoring the split group did not recover the prior equal panes.");
                AssertSplit(group, a, b);

                group.Select(a, false, false);
                AssertSingle(group, a, b, c);
                Assert(group.OpenSideBySide(b), "The left split member could not reopen the pair.");
                group.Select(b, false, false);
                AssertSingle(group, b, a, c);
                Assert(group.OpenSideBySide(a), "The right split member could not reopen the pair.");
                group.Select(c, false, false);
                AssertSingle(group, c, a, b);
                Assert(group.ReleaseAll().Count == 0,
                    "The transition test could not restore its windows.");
            }
            finally
            {
                first.Close();
                second.Close();
                third.Close();
                Pump();
            }
        }

        private static void TestRestoredSideBySideSelectExit()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Restored split select A - Visual Studio Code",
                NarrowBounds(work, 70, 70));
            TestWindow second = new TestWindow("Restored split select B - Visual Studio Code",
                WideBounds(work, 145, 115));
            try
            {
                Pump();
                var group = new ProjectGroup();
                group.Scan(new List<IntPtr> { first.Handle, second.Handle }, first.Handle);
                Project left = group.Projects.First(p => p.Window == first.Handle);
                Project right = group.Projects.First(p => p.Window == second.Handle);
                Rectangle singleNormal = group.Body;

                EnterRestoredNarrowSplit(group, left, right, singleNormal);
                group.Select(left, false, false);

                AssertSingleNormalRoundTrip(group, left, singleNormal);
                Assert(group.ReleaseAll().Count == 0,
                    "The restored-split selection test could not restore its windows.");
            }
            finally
            {
                first.Close();
                second.Close();
                Pump();
            }
        }

        private static void TestRestoredSideBySideReleaseExit()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Restored split release A - Visual Studio Code",
                NarrowBounds(work, 70, 70));
            TestWindow second = new TestWindow("Restored split release B - Visual Studio Code",
                WideBounds(work, 145, 115));
            var handles = new List<IntPtr> { first.Handle, second.Handle };
            try
            {
                Pump();
                var group = new ProjectGroup();
                group.Scan(handles, first.Handle);
                Project left = group.Projects.First(p => p.Window == first.Handle);
                Project right = group.Projects.First(p => p.Window == second.Handle);
                Rectangle singleNormal = group.Body;

                EnterRestoredNarrowSplit(group, left, right, singleNormal);
                Assert(group.Release(left), "Active split-member release did not succeed.");
                AssertSingleNormalRoundTrip(group, right, singleNormal);

                group.AllowReleased();
                group.Scan(handles, second.Handle);
                Project releasedAgain = group.Projects.First(p => p.Window == first.Handle);
                EnterRestoredNarrowSplit(group, right, releasedAgain, singleNormal);
                Assert(group.Release(releasedAgain),
                    "Inactive split-member release did not succeed.");
                AssertSingleNormalRoundTrip(group, right, singleNormal);
                Assert(group.ReleaseAll().Count == 0,
                    "The restored-split release test could not restore its surviving window.");
            }
            finally
            {
                first.Close();
                second.Close();
                Pump();
            }
        }

        private static void TestRestoredSideBySideCloseExit()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Restored split close A - Visual Studio Code",
                NarrowBounds(work, 70, 70));
            TestWindow second = new TestWindow("Restored split close B - Visual Studio Code",
                WideBounds(work, 145, 115));
            try
            {
                Pump();
                var group = new ProjectGroup();
                group.Scan(new List<IntPtr> { first.Handle, second.Handle }, first.Handle);
                Project left = group.Projects.First(p => p.Window == first.Handle);
                Project right = group.Projects.First(p => p.Window == second.Handle);
                Rectangle singleNormal = group.Body;

                EnterRestoredNarrowSplit(group, left, right, singleNormal);
                first.Close();
                Pump();
                group.Scan(new List<IntPtr> { second.Handle }, IntPtr.Zero);

                AssertSingleNormalRoundTrip(group, right, singleNormal);
                Assert(group.ReleaseAll().Count == 0,
                    "The restored-split close test could not restore its surviving window.");
            }
            finally
            {
                if (!first.IsDisposed) first.Close();
                if (!second.IsDisposed) second.Close();
                Pump();
            }
        }

        private static void TestRestoredSideBySideExternalExit()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Restored split external A - Visual Studio Code",
                NarrowBounds(work, 70, 70));
            TestWindow second = new TestWindow("Restored split external B - Visual Studio Code",
                WideBounds(work, 145, 115));
            try
            {
                Pump();
                var group = new ProjectGroup();
                group.Scan(new List<IntPtr> { first.Handle, second.Handle }, first.Handle);
                Project left = group.Projects.First(p => p.Window == first.Handle);
                Project right = group.Projects.First(p => p.Window == second.Handle);
                Rectangle singleNormal = group.Body;

                EnterRestoredNarrowSplit(group, left, right, singleNormal);
                first.WindowState = FormWindowState.Minimized;
                Pump();
                group.Observe();

                AssertSingleNormalRoundTrip(group, right, singleNormal);
                Assert(group.ReleaseAll().Count == 0,
                    "The restored-split invalidation test could not restore its windows.");
            }
            finally
            {
                first.Close();
                second.Close();
                Pump();
            }
        }

        private static void TestMaximizedSideBySideNarrowRestore()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Split narrow maximized A - Visual Studio Code",
                NarrowBounds(work, 75, 70));
            TestWindow second = new TestWindow("Split narrow maximized B - Visual Studio Code",
                WideBounds(work, 145, 120));
            try
            {
                Pump();
                var group = new ProjectGroup();
                group.Scan(new List<IntPtr> { first.Handle, second.Handle }, first.Handle);
                Project left = group.Projects.First(p => p.Window == first.Handle);
                Project right = group.Projects.First(p => p.Window == second.Handle);
                Rectangle singleNormal = group.Body;
                Assert(singleNormal.Width < 600,
                    "The narrow-width regression did not start below the split minimum.");

                group.ToggleMaximize();
                Assert(group.Maximized && group.Body.Width >= 600,
                    "The narrow group could not enter maximized mode with a wide shared body.");
                Assert(group.OpenSideBySide(right),
                    "A maximized narrow group could not enter side-by-side mode.");
                group.ToggleMaximize();
                Assert(group.IsSideBySide && !group.Maximized &&
                    group.Body.Width >= 600 && group.Body.Height >= 180,
                    "Restoring a maximized narrow split did not produce a valid split body.");
                AssertSplit(group, left, right);
                AssertBodyFitsWorkingArea(group, group.Body);
                Rectangle splitNormal = group.Body;

                group.ToggleMaximize();
                Assert(group.IsSideBySide && group.Maximized,
                    "The narrow split could not be maximized before its regression drag.");
                Point offset = new Point(12, 8);
                Point cursor = new Point(splitNormal.Left + offset.X + 28,
                    splitNormal.Top - group.StripHeight + offset.Y + 19);
                group.DragTo(cursor, offset);
                Assert(group.IsSideBySide && !group.Maximized &&
                    group.Body.Width == splitNormal.Width &&
                    group.Body.Height == splitNormal.Height &&
                    group.Body.X == splitNormal.X + 28 &&
                    group.Body.Y == splitNormal.Y + 19,
                    "Dragging a maximized narrow split did not reuse its valid split body.");
                AssertSplit(group, left, right);

                group.ToggleMaximize();
                Assert(group.IsSideBySide && group.Maximized,
                    "The moved split could not be maximized before returning to one project.");
                group.Select(left, false, false);
                Assert(!group.IsSideBySide && group.Maximized,
                    "Exiting the maximized split did not retain maximized single-view state.");
                group.ToggleMaximize();
                Assert(!group.Maximized && group.Body == singleNormal &&
                    BoundsEqual(Native.Bounds(left.Window), singleNormal, 1),
                    "The maximized split replaced the original narrow single-view restore body.");
                Assert(group.ReleaseAll().Count == 0,
                    "The narrow maximized-split test could not restore its windows.");
            }
            finally
            {
                first.Close();
                second.Close();
                Pump();
            }
        }

        private static void TestMaximizedSideBySideShortRestore()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            Rectangle initial = WideBounds(work, 70, 70);
            TestWindow first = new TestWindow("Split short maximized A - Visual Studio Code",
                initial);
            TestWindow second = new TestWindow("Split short maximized B - Visual Studio Code",
                WideBounds(work, 140, 115));
            try
            {
                Pump();
                var group = new ProjectGroup();
                group.Scan(new List<IntPtr> { first.Handle, second.Handle }, first.Handle);
                Project left = group.Projects.First(p => p.Window == first.Handle);
                Project right = group.Projects.First(p => p.Window == second.Handle);
                first.Bounds = new Rectangle(group.Body.X, group.Body.Y, group.Body.Width, 170);
                Pump();
                group.Observe();
                Rectangle singleNormal = group.Body;
                Assert(singleNormal.Width >= 600 && singleNormal.Height < 180,
                    "The short-height regression did not start with a valid width and short body.");

                group.ToggleMaximize();
                Assert(group.Maximized && group.OpenSideBySide(right),
                    "A maximized group with a short normal body could not enter split mode.");
                group.ToggleMaximize();
                Assert(group.IsSideBySide && !group.Maximized &&
                    group.Body.Width >= 600 && group.Body.Height >= 180,
                    "Restoring the short maximized split reused its undersized normal body.");
                AssertSplit(group, left, right);
                AssertBodyFitsWorkingArea(group, group.Body);

                group.ToggleMaximize();
                group.Select(left, false, false);
                Assert(!group.IsSideBySide && group.Maximized,
                    "Exiting the short maximized split did not retain single-view maximize state.");
                group.ToggleMaximize();
                Rectangle expectedSingleRestore = new Rectangle(singleNormal.X, singleNormal.Y,
                    singleNormal.Width, Math.Max(180, singleNormal.Height));
                Assert(!group.Maximized && group.Body == expectedSingleRestore &&
                    BoundsEqual(Native.Bounds(left.Window), expectedSingleRestore, 1),
                    "Returning from the short split changed single-view restore semantics.");
                Assert(group.ReleaseAll().Count == 0,
                    "The short maximized-split test could not restore its windows.");
            }
            finally
            {
                first.Close();
                second.Close();
                Pump();
            }
        }

        private static void TestSideBySideRecovery()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Split release A - Visual Studio Code",
                WideBounds(work, 55, 65));
            TestWindow second = new TestWindow("Split release B - Visual Studio Code",
                WideBounds(work, 115, 105));
            TestWindow third = new TestWindow("Split release C - Visual Studio Code",
                WideBounds(work, 175, 145));
            var handles = new List<IntPtr> { first.Handle, second.Handle, third.Handle };
            try
            {
                Pump();
                Rectangle originalFirst = Native.Bounds(first.Handle);
                var group = new ProjectGroup();
                group.Scan(handles, first.Handle);
                Project a = group.Projects.First(p => p.Window == first.Handle);
                Project b = group.Projects.First(p => p.Window == second.Handle);
                Project c = group.Projects.First(p => p.Window == third.Handle);
                group.Select(a, false, false);

                Assert(group.OpenSideBySide(b), "The release test could not enter split mode.");
                Assert(group.Release(a) && !group.IsSideBySide && group.Active == b,
                    "Releasing the active split member did not retain the survivor.");
                Assert(!Native.IsIconic(first.Handle) && BoundsEqual(Native.Bounds(first.Handle),
                    originalFirst, 1), "The released active pane was not restored independently.");
                AssertSingle(group, b, c);

                group.AllowReleased();
                group.Scan(handles, b.Window);
                a = group.Projects.First(p => p.Window == first.Handle);
                group.Select(b, false, false);
                Assert(group.OpenSideBySide(a), "The inactive release test could not reopen split.");
                Assert(group.Release(a) && !group.IsSideBySide && group.Active == b,
                    "Releasing the inactive split member changed the valid survivor.");
                Assert(!Native.IsIconic(first.Handle) && BoundsEqual(Native.Bounds(first.Handle),
                    originalFirst, 1), "The released inactive pane retained group geometry.");
                AssertSingle(group, b, c);

                group.AllowReleased();
                group.Scan(handles, b.Window);
                a = group.Projects.First(p => p.Window == first.Handle);
                group.Select(a, false, false);
                Assert(group.OpenSideBySide(b), "The external invalidation test could not open.");
                first.WindowState = FormWindowState.Minimized;
                Pump();
                group.Observe();
                Assert(!group.IsSideBySide && group.Active == b &&
                    !Native.IsIconic(second.Handle),
                    "Minimizing the active split pane did not promote its visible partner.");

                Assert(group.OpenSideBySide(a), "The moved-pane test could not reopen split.");
                TestWindow moved = group.Active.Window == first.Handle ? second : first;
                moved.Bounds = new Rectangle(moved.Left + 23, moved.Top + 17,
                    moved.Width, moved.Height);
                Pump();
                group.Observe();
                Assert(!group.IsSideBySide && group.Active != null &&
                    !Native.IsIconic(group.Active.Window) &&
                    group.Projects.Contains(group.Active) && group.Projects.Count == 3,
                    "Moving a split pane left stale side-by-side state.");

                Project maximizedPartner = group.Active == a ? b : a;
                Assert(group.OpenSideBySide(maximizedPartner),
                    "The maximize-invalidation test could not open split.");
                Project other = group.SideBySideLeft == group.Active ?
                    group.SideBySideRight : group.SideBySideLeft;
                (other.Window == first.Handle ? first : second).WindowState =
                    FormWindowState.Maximized;
                Pump();
                group.Observe();
                Assert(!group.IsSideBySide && group.Active != null &&
                    !Native.IsIconic(group.Active.Window),
                    "Externally maximizing a split member did not exit and repair split mode.");

                Project closeTarget = group.Active == a ? b : a;
                group.Select(closeTarget, false, false);
                Project activePartner = group.Projects.First(p => p != closeTarget);
                Assert(group.OpenSideBySide(activePartner),
                    "The close-survivor test could not enter split.");
                Project closed = group.Active == a ? a : b;
                (closed.Window == first.Handle ? first : second).Close();
                Pump();
                List<IntPtr> survivingHandles = handles.Where(h => Native.IsWindow(h)).ToList();
                group.Scan(survivingHandles, IntPtr.Zero);
                Assert(!group.IsSideBySide && group.Active != null && group.Active.Alive &&
                    !Native.IsIconic(group.Active.Window),
                    "Closing one split member did not leave a valid single-project group.");
                Assert(group.ReleaseAll().Count == 0,
                    "The split recovery test could not restore surviving windows.");
            }
            finally
            {
                if (!first.IsDisposed) first.Close();
                if (!second.IsDisposed) second.Close();
                if (!third.IsDisposed) third.Close();
                Pump();
            }
        }

        private static void TestSideBySideRollback()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            TestWindow first = new TestWindow("Split rollback A - Visual Studio Code",
                WideBounds(work, 60, 75));
            TestWindow second = new TestWindow("Split rollback B - Visual Studio Code",
                WideBounds(work, 125, 115));
            TestWindow third = new TestWindow("Split rollback C - Visual Studio Code",
                WideBounds(work, 190, 155));
            try
            {
                Pump();
                Rectangle originalFirst = Native.Bounds(first.Handle);
                Rectangle originalSecond = Native.Bounds(second.Handle);
                Rectangle originalThird = Native.Bounds(third.Handle);
                IntPtr rejectedPlacement = IntPtr.Zero;
                int warnings = 0;
                var group = new ProjectGroup(delegate(IntPtr window, Rectangle target)
                {
                    if (window == rejectedPlacement) return false;
                    return Native.Place(window, target);
                });
                group.Warning = delegate { warnings++; };
                group.Scan(new List<IntPtr> { first.Handle, second.Handle, third.Handle },
                    first.Handle);
                Project left = group.Projects.First(p => p.Window == first.Handle);
                Project right = group.Projects.First(p => p.Window == second.Handle);
                group.Select(left, false, false);
                Rectangle validLeft = Native.Bounds(first.Handle);

                rejectedPlacement = second.Handle;
                Assert(!group.OpenSideBySide(right) && !group.IsSideBySide &&
                    group.Active == left,
                    "A partially failed split placement committed invalid state.");
                Assert(BoundsEqual(Native.Bounds(first.Handle), validLeft, 1) &&
                    Native.IsIconic(second.Handle),
                    "A partial split failure did not roll back both native windows.");
                Assert(warnings == 1, "The initial partial split failure did not warn once.");
                Assert(!group.OpenSideBySide(right) && warnings == 1,
                    "Repeated partial split failures emitted duplicate warnings.");

                rejectedPlacement = IntPtr.Zero;
                Assert(group.OpenSideBySide(right),
                    "Side-by-side did not recover after the injected placement failure cleared.");
                AssertSplit(group, left, right);
                Rectangle splitBody = group.Body;
                Rectangle splitLeft = Native.Bounds(first.Handle);
                Rectangle splitRight = Native.Bounds(second.Handle);
                rejectedPlacement = second.Handle;
                group.ToggleMaximize();
                Assert(group.IsSideBySide && !group.Maximized && group.Body == splitBody &&
                    BoundsEqual(Native.Bounds(first.Handle), splitLeft, 1) &&
                    BoundsEqual(Native.Bounds(second.Handle), splitRight, 1),
                    "Failed split maximize did not roll both panes back.");
                group.DragTo(new Point(splitBody.Left + 50, splitBody.Top -
                    group.StripHeight + 20), new Point(10, 6));
                Assert(group.IsSideBySide && group.Body == splitBody &&
                    BoundsEqual(Native.Bounds(first.Handle), splitLeft, 1) &&
                    BoundsEqual(Native.Bounds(second.Handle), splitRight, 1),
                    "Failed split drag did not roll both panes back.");
                rejectedPlacement = first.Handle;
                group.Select(left, false, false);
                Assert(group.IsSideBySide && group.Active == left &&
                    BoundsEqual(Native.Bounds(first.Handle), splitLeft, 1) &&
                    BoundsEqual(Native.Bounds(second.Handle), splitRight, 1),
                    "Failed click-to-single exit did not retain the prior split transaction.");
                Assert(!group.Release(right) && group.IsSideBySide &&
                    group.Projects.Contains(right) && group.Active == left,
                    "Failed split release committed the release or cleared split state.");
                AssertSplit(group, left, right);
                second.Bounds = new Rectangle(splitRight.X + 19, splitRight.Y + 11,
                    splitRight.Width, splitRight.Height);
                Pump();
                group.Observe();
                Assert(group.IsSideBySide && group.Active == left,
                    "Failed split invalidation recovery committed cleared state.");
                AssertSplit(group, left, right);
                rejectedPlacement = IntPtr.Zero;
                List<Project> failures = group.ReleaseAll();
                if (failures.Count > 0)
                    foreach (Project failure in failures) DescribePlacement(failure);
                Assert(failures.Count == 0 && group.Projects.Count == 0 &&
                    group.Active == null && !group.IsSideBySide,
                    "ReleaseAll did not clear split state and restore every window.");
                Assert(!Native.IsIconic(first.Handle) && BoundsEqual(Native.Bounds(first.Handle),
                    originalFirst, 1), "ReleaseAll did not restore the active split pane.");
                Assert(!Native.IsIconic(second.Handle) && BoundsEqual(Native.Bounds(second.Handle),
                    originalSecond, 1), "ReleaseAll did not restore the inactive split pane.");
                Assert(!Native.IsIconic(third.Handle) && BoundsEqual(Native.Bounds(third.Handle),
                    originalThird, 1), "ReleaseAll did not restore a split non-member.");
            }
            finally
            {
                first.Close();
                second.Close();
                third.Close();
                Pump();
            }
        }

        private static bool BoundsEqual(Rectangle first, Rectangle second, int tolerance)
        {
            return Math.Abs(first.Left - second.Left) <= tolerance &&
                Math.Abs(first.Top - second.Top) <= tolerance &&
                Math.Abs(first.Right - second.Right) <= tolerance &&
                Math.Abs(first.Bottom - second.Bottom) <= tolerance;
        }

        private static void AssertBodyFitsWorkingArea(ProjectGroup group, Rectangle body)
        {
            Rectangle work = Screen.FromRectangle(body).WorkingArea;
            Assert(body.Left >= work.Left && body.Right <= work.Right &&
                body.Top >= work.Top + group.StripHeight && body.Bottom <= work.Bottom,
                "The derived split restore body was not clamped to its screen working area.");
        }

        private static void EnterRestoredNarrowSplit(ProjectGroup group, Project left,
            Project right, Rectangle singleNormal)
        {
            Assert(!group.IsSideBySide && !group.Maximized &&
                group.Body == singleNormal && singleNormal.Width < 600,
                "The restored-split regression did not start at a narrow single-view body.");
            group.ToggleMaximize();
            Assert(group.Maximized && group.OpenSideBySide(right),
                "The narrow single-view group could not enter maximized split mode.");
            group.ToggleMaximize();
            Assert(group.IsSideBySide && !group.Maximized &&
                group.Body != singleNormal && group.Body.Width >= 600,
                "The maximized split did not restore to a distinct valid split body.");
            AssertSplit(group, left, right);
            AssertBodyFitsWorkingArea(group, group.Body);
        }

        private static void AssertSingleNormalRoundTrip(ProjectGroup group, Project selected,
            Rectangle singleNormal)
        {
            Assert(!group.IsSideBySide && !group.Maximized && group.Active == selected &&
                group.Body == singleNormal &&
                BoundsEqual(Native.Bounds(selected.Window), singleNormal, 1),
                "Exiting the restored split did not recover the original single-view geometry.");
            group.ToggleMaximize();
            Assert(group.Maximized && !group.IsSideBySide,
                "The recovered single view could not be maximized.");
            group.ToggleMaximize();
            Assert(!group.Maximized && group.Body == singleNormal &&
                BoundsEqual(Native.Bounds(selected.Window), singleNormal, 1),
                "A later single-view maximize/restore changed the original geometry.");
        }

        private static Rectangle WideBounds(Rectangle work, int xOffset, int yOffset)
        {
            int width = Math.Min(780, work.Width - 80);
            int height = Math.Min(410, work.Height - 170);
            int x = work.Left + Math.Max(8, Math.Min(xOffset, work.Width - width - 8));
            int y = work.Top + Math.Max(55, Math.Min(yOffset, work.Height - height - 8));
            return new Rectangle(x, y, width, height);
        }

        private static Rectangle NarrowBounds(Rectangle work, int xOffset, int yOffset)
        {
            int width = Math.Min(520, work.Width - 80);
            int height = Math.Min(360, work.Height - 150);
            int x = work.Left + Math.Max(8, Math.Min(xOffset, work.Width - width - 8));
            int y = work.Top + Math.Max(55, Math.Min(yOffset, work.Height - height - 8));
            return new Rectangle(x, y, width, height);
        }

        private static void AssertSplit(ProjectGroup group, Project first, Project second)
        {
            Assert(group.IsSideBySide &&
                ((group.SideBySideLeft == first && group.SideBySideRight == second) ||
                    (group.SideBySideLeft == second && group.SideBySideRight == first)),
                "The expected projects were not committed as the side-by-side members.");
            int leftWidth = group.Body.Width / 2;
            Rectangle expectedLeft = new Rectangle(group.Body.Left, group.Body.Top,
                leftWidth, group.Body.Height);
            Rectangle expectedRight = Rectangle.FromLTRB(group.Body.Left + leftWidth,
                group.Body.Top, group.Body.Right, group.Body.Bottom);
            Assert(expectedLeft.Width >= 300 && expectedRight.Width >= 300 &&
                Math.Abs(expectedLeft.Width - expectedRight.Width) <= 1,
                "Side-by-side panes were not equal usable halves.");
            Assert(BoundsEqual(Native.Bounds(group.SideBySideLeft.Window), expectedLeft, 1) &&
                BoundsEqual(Native.Bounds(group.SideBySideRight.Window), expectedRight, 1),
                "Side-by-side native window bounds did not match the shared body.");
            Assert(!Native.IsIconic(group.SideBySideLeft.Window) &&
                !Native.IsIconic(group.SideBySideRight.Window) &&
                !Native.IsZoomed(group.SideBySideLeft.Window) &&
                !Native.IsZoomed(group.SideBySideRight.Window),
                "A side-by-side member was not visible in a normal pane state.");
        }

        private static void AssertSingle(ProjectGroup group, Project selected,
            params Project[] inactive)
        {
            Assert(!group.IsSideBySide && group.Active == selected &&
                !Native.IsIconic(selected.Window),
                "Normal selection did not retain exactly one active managed project.");
            Assert(BoundsEqual(Native.Bounds(selected.Window), group.Body, 1),
                "The selected project did not occupy the shared group body.");
            foreach (Project project in inactive)
                Assert(Native.IsIconic(project.Window),
                    "Returning to a single project left another managed project visible.");
        }

        private static void DescribePlacement(Project project)
        {
            Native.Placement actual;
            Native.TryCapture(project.Window, out actual);
            Console.Error.WriteLine(Project.Label(project.Title) + " expected " +
                project.Original.Show + " " + project.Original.Normal.Bounds + ", actual " +
                actual.Show + " " + actual.Normal.Bounds);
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
    }
}
