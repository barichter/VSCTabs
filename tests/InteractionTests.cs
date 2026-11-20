using System;
using System.Drawing;

namespace CodeWindowTabs
{
    internal static class InteractionTests
    {
        private static int failures;

        private static int Main()
        {
            Run("drag gesture threshold, cancellation, and source exclusion", TestDragGesture);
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

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
    }
}
