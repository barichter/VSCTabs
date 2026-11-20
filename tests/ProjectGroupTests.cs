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

        private static bool BoundsEqual(Rectangle first, Rectangle second, int tolerance)
        {
            return Math.Abs(first.Left - second.Left) <= tolerance &&
                Math.Abs(first.Top - second.Top) <= tolerance &&
                Math.Abs(first.Right - second.Right) <= tolerance &&
                Math.Abs(first.Bottom - second.Bottom) <= tolerance;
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
