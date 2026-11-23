using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CodeWindowTabs
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct Rect
        {
            public int Left, Top, Right, Bottom;
            public Rectangle Bounds { get { return Rectangle.FromLTRB(Left, Top, Right, Bottom); } }
        }
        [StructLayout(LayoutKind.Sequential)]
        internal struct Placement
        {
            public int Size, Flags, Show;
            public Point Min, Max;
            public Rect Normal;
        }

        internal const int MinNoActivate = 7, Restore = 9;
        private const uint NoSize = 1, NoMove = 2, NoZOrder = 4, NoActivate = 16, NoOwnerZOrder = 512;
        private delegate bool EnumProc(IntPtr window, IntPtr data);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr data);
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint relation);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder buffer, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder buffer, int size);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
        [DllImport("user32.dll")] private static extern bool GetWindowPlacement(IntPtr window, ref Placement placement);
        [DllImport("user32.dll")] internal static extern bool SetWindowPlacement(IntPtr window, ref Placement placement);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] private static extern int GetDwmRect(IntPtr window, int id, out Rect rect, int size);
        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] private static extern int GetDwmInt(IntPtr window, int id, out int value, int size);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool IsHungAppWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);

        internal static int Pid(IntPtr window)
        {
            int pid;
            GetWindowThreadProcessId(window, out pid);
            return pid;
        }

        internal static string Title(IntPtr window)
        {
            var buffer = new StringBuilder(1024);
            GetWindowText(window, buffer, buffer.Capacity);
            return buffer.ToString();
        }

        internal static List<IntPtr> Windows(HashSet<int> allowedPids)
        {
            var result = new List<IntPtr>();
            EnumWindows(delegate(IntPtr window, IntPtr data)
            {
                int cloaked;
                if (!IsWindowVisible(window) || GetWindow(window, 4) != IntPtr.Zero ||
                    (GetWindowLong(window, -20) & 0x80) != 0 ||
                    !allowedPids.Contains(Pid(window)) || GetDwmInt(window, 14, out cloaked, 4) == 0 && cloaked != 0)
                    return true;

                var name = new StringBuilder(80);
                GetClassName(window, name, name.Capacity);
                if (name.ToString() == "Chrome_WidgetWin_1" && Title(window).Length > 0)
                    result.Add(window);
                return true;
            }, IntPtr.Zero);
            return result;
        }

        internal static HashSet<int> CodePids()
        {
            return CodePids(new string[0]);
        }

        internal static HashSet<int> CodePids(IEnumerable<string> customExecutablePaths)
        {
            var result = new HashSet<int>();
            foreach (string name in new[] { "Code", "Code - Insiders" })
                foreach (var process in Process.GetProcessesByName(name))
                    using (process) result.Add(process.Id);
            if (customExecutablePaths == null) return result;
            foreach (string path in customExecutablePaths)
            {
                string name;
                string expected;
                try
                {
                    name = Path.GetFileNameWithoutExtension(path);
                    expected = Path.GetFullPath(path);
                }
                catch (Exception)
                {
                    continue;
                }
                if (String.IsNullOrEmpty(name)) continue;
                foreach (Process process in Process.GetProcessesByName(name))
                    using (process)
                    {
                        try
                        {
                            ProcessModule module = process.MainModule;
                            if (module != null && String.Equals(Path.GetFullPath(module.FileName), expected,
                                StringComparison.OrdinalIgnoreCase))
                                result.Add(process.Id);
                        }
                        catch (Exception)
                        {
                        }
                    }
            }
            return result;
        }

        internal static bool TryCapture(IntPtr window, out Placement placement)
        {
            placement = new Placement();
            placement.Size = Marshal.SizeOf(typeof(Placement));
            return GetWindowPlacement(window, ref placement);
        }

        internal static bool TryMinimize(IntPtr window)
        {
            if (!IsWindow(window)) return false;
            if (!IsIconic(window)) ShowWindow(window, MinNoActivate);
            return WaitForState(delegate
            {
                return IsWindow(window) && IsIconic(window);
            }, 12, 10);
        }

        internal static bool TryRestore(IntPtr window)
        {
            if (!IsWindow(window)) return false;

            if (IsIconic(window))
            {
                ShowWindow(window, Restore);
                if (!WaitForState(delegate
                {
                    return IsWindow(window) && !IsIconic(window);
                }, 12, 10))
                    return false;
            }

            if (IsZoomed(window))
            {
                ShowWindow(window, Restore);
                if (!WaitForState(delegate
                {
                    return IsWindow(window) && !IsIconic(window) && !IsZoomed(window);
                }, 12, 10))
                    return false;
            }

            return IsWindow(window) && !IsIconic(window) && !IsZoomed(window);
        }

        internal static bool TryFocus(IntPtr window)
        {
            if (!IsWindow(window)) return false;
            SetForegroundWindow(window);
            return WaitForState(delegate
            {
                return GetForegroundWindow() == window;
            }, 12, 10);
        }

        internal static bool TryRestorePlacement(IntPtr window, Placement placement)
        {
            if (!IsWindow(window) || !SetWindowPlacement(window, ref placement)) return false;
            // Asynchronous placement is used only for an unresponsive window. Windows has
            // accepted the requested state, but it cannot be verified until the UI thread runs.
            if ((placement.Flags & 4) != 0) return true;
            if (placement.Show == 2)
                return WaitForState(delegate { return IsIconic(window); }, 12, 10);
            if (placement.Show == 3 || (placement.Flags & 2) != 0)
                return WaitForState(delegate { return IsZoomed(window); }, 12, 10);

            return WaitForState(delegate
            {
                return IsWindow(window) && !IsIconic(window) && !IsZoomed(window);
            }, 12, 10);
        }

        internal static bool TryRestorePlacement(IntPtr window, Placement placement, Rectangle normalBounds)
        {
            if (!TryRestorePlacement(window, placement)) return false;
            if ((placement.Flags & 4) != 0 || placement.Show == 2 || placement.Show == 3 ||
                (placement.Flags & 2) != 0 || normalBounds.IsEmpty)
                return true;
            return Place(window, normalBounds);
        }

        internal static bool WaitForState(Func<bool> state, int attempts, int delayMilliseconds)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (attempts < 1) throw new ArgumentOutOfRangeException("attempts");
            if (delayMilliseconds < 0)
                throw new ArgumentOutOfRangeException("delayMilliseconds");
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                if (state()) return true;
                if (attempt + 1 < attempts) Thread.Sleep(delayMilliseconds);
            }
            return false;
        }

        internal static Rectangle Bounds(IntPtr window)
        {
            Rect frame;
            if (GetDwmRect(window, 9, out frame, Marshal.SizeOf(typeof(Rect))) == 0 && frame.Right > frame.Left)
                return frame.Bounds;
            GetWindowRect(window, out frame);
            return frame.Bounds;
        }

        // DWM reports the visible edge. SetWindowPos also counts the invisible resize border.
        internal static bool Place(IntPtr window, Rectangle target)
        {
            Rect raw;
            if (!GetWindowRect(window, out raw)) return false;
            var visible = Bounds(window);
            if (!SetWindowPos(window, IntPtr.Zero,
                target.X + raw.Left - visible.Left, target.Y + raw.Top - visible.Top,
                target.Width + raw.Bounds.Width - visible.Width, target.Height + raw.Bounds.Height - visible.Height,
                NoActivate | NoZOrder | NoOwnerZOrder))
                return false;
            var actual = Bounds(window);
            return Math.Abs(actual.X - target.X) <= 1 && Math.Abs(actual.Y - target.Y) <= 1 &&
                Math.Abs(actual.Width - target.Width) <= 1 && Math.Abs(actual.Height - target.Height) <= 1;
        }

        // Let other applications cover the whole group, including its tab strip.
        internal static bool StackStrip(IntPtr strip, IntPtr project)
        {
            IntPtr previous = GetWindow(project, 3);
            if (previous == strip) return true;
            // Inserting after a topmost window would make the strip topmost as well.
            if (previous != IntPtr.Zero && (GetWindowLong(previous, -20) & 8) != 0) previous = IntPtr.Zero;
            return SetWindowPos(strip, previous, 0, 0, 0, 0, NoMove | NoSize | NoActivate | NoOwnerZOrder);
        }
    }
}

