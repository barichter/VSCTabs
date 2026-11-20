using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace CodeWindowTabs
{
    internal static class InteractionTests
    {
        private static int failures;

        [STAThread]
        private static int Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Run("drag gesture threshold, cancellation, and source exclusion", TestDragGesture);
            Run("tab release preserves active selection, exclusion, and failure warnings", TestTabRelease);
            if (failures == 0) Console.WriteLine("All Code Window Tabs feature tests passed.");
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
    }
}
