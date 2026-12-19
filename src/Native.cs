using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace VSCTabs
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
        private const int DwmTransitionsForcedDisabled = 3;
        private const int RestoreToMaximized = 2;
        private const int WpfAsyncWindowPlacement = 4;
        private const uint MonitorDefaultToNearest = 2;
        private const int EffectiveDpi = 0;
        private const uint EventObjectLocationChange = 0x0000800b;
        private const uint WinEventOutOfContext = 0;
        private const uint NoSize = 1, NoMove = 2, NoZOrder = 4, NoActivate = 16, NoOwnerZOrder = 512;
        private delegate bool EnumProc(IntPtr window, IntPtr data);
        private delegate void WinEventProc(IntPtr hook, uint eventId, IntPtr window,
            int objectId, int childId, uint eventThread, uint eventTime);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr data);
        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint eventMin,
            uint eventMax, IntPtr module, WinEventProc callback, uint process, uint thread,
            uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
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
        [DllImport("dwmapi.dll", EntryPoint = "DwmSetWindowAttribute")] private static extern int SetDwmInt(IntPtr window, int id, ref int value, int size);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Point point, uint flags);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int type,
            out uint dpiX, out uint dpiY);
        [DllImport("user32.dll")] internal static extern bool IsHungAppWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);

        internal static uint GetDpiForPoint(Point point)
        {
            IntPtr monitor = MonitorFromPoint(point, MonitorDefaultToNearest);
            uint dpiX, dpiY;
            if (monitor == IntPtr.Zero || GetDpiForMonitor(monitor, EffectiveDpi, out dpiX, out dpiY) != 0)
                return 96u;
            return Math.Max(96u, dpiX);
        }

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
            using (new TransitionSuppression(window))
            {
                if (!IsIconic(window)) ShowWindow(window, MinNoActivate);
                return WaitForState(delegate
                {
                    return IsWindow(window) && IsIconic(window);
                }, 12, 10);
            }
        }

        internal static bool TryRestore(IntPtr window)
        {
            if (!IsWindow(window)) return false;
            using (new TransitionSuppression(window))
            {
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
            if (!IsWindow(window)) return false;
            TransitionSuppression suppression = new TransitionSuppression(window);
            try
            {
                if (!SetWindowPlacement(window, ref placement)) return false;
                // Asynchronous placement is used only for an unresponsive window. Windows has
                // accepted the requested state, but it cannot be verified until the UI thread runs.
                if ((placement.Flags & WpfAsyncWindowPlacement) != 0)
                {
                    TransitionSuppression.DeferRelease(suppression, delegate
                    {
                        return PlacementStateReached(window, placement);
                    });
                    suppression = null;
                    return true;
                }
                if (placement.Show == 2)
                    return WaitForState(delegate { return IsIconic(window); }, 12, 10);
                if (placement.Show == 3 || (placement.Flags & 2) != 0)
                    return WaitForState(delegate { return IsZoomed(window); }, 12, 10);

                return WaitForState(delegate
                {
                    return IsWindow(window) && !IsIconic(window) && !IsZoomed(window);
                }, 12, 10);
            }
            finally
            {
                if (suppression != null) suppression.Dispose();
            }
        }

        internal static bool TryRestorePlacement(IntPtr window, Placement placement, Rectangle normalBounds)
        {
            if (!TryRestorePlacement(window, placement)) return false;
            if ((placement.Flags & WpfAsyncWindowPlacement) != 0 || placement.Show == 2 || placement.Show == 3 ||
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
            for (int attempt = 0; attempt < 3; attempt++)
            {
                Rect raw;
                if (!GetWindowRect(window, out raw)) return false;
                var visible = Bounds(window);
                if (visible == target) return true;
                if (!SetWindowPos(window, IntPtr.Zero,
                    target.X + raw.Left - visible.Left, target.Y + raw.Top - visible.Top,
                    target.Width + raw.Bounds.Width - visible.Width,
                    target.Height + raw.Bounds.Height - visible.Height,
                    NoActivate | NoZOrder | NoOwnerZOrder))
                    return false;
                var actual = Bounds(window);
                if (Math.Abs(actual.X - target.X) <= 1 && Math.Abs(actual.Y - target.Y) <= 1 &&
                    Math.Abs(actual.Width - target.Width) <= 1 && Math.Abs(actual.Height - target.Height) <= 1)
                    return true;
                // The destination DPI can change the invisible border after the first move.
                if (attempt < 2) Thread.Sleep(10);
            }
            return false;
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

        private static bool PlacementStateReached(IntPtr window, Placement placement)
        {
            Placement actual;
            return TryCapture(window, out actual) && PlacementMatches(actual, placement);
        }

        internal static bool PlacementMatches(Placement actual, Placement requested)
        {
            if (PlacementShowState(actual.Show) != PlacementShowState(requested.Show) ||
                (actual.Flags & RestoreToMaximized) != (requested.Flags & RestoreToMaximized))
                return false;
            return actual.Normal.Left == requested.Normal.Left &&
                actual.Normal.Top == requested.Normal.Top &&
                actual.Normal.Right == requested.Normal.Right &&
                actual.Normal.Bottom == requested.Normal.Bottom;
        }

        private static int PlacementShowState(int show)
        {
            if (show == 2 || show == 6 || show == MinNoActivate) return -1;
            if (show == 3) return 1;
            return 0;
        }

        internal sealed class WindowLocationMonitor : IDisposable
        {
            private readonly Action<IntPtr> changed;
            private readonly WinEventProc callback;
            private IntPtr hook;

            internal WindowLocationMonitor(Action<IntPtr> onChanged)
            {
                if (onChanged == null) throw new ArgumentNullException("onChanged");
                changed = onChanged;
                callback = OnWindowEvent;
                hook = SetWinEventHook(EventObjectLocationChange, EventObjectLocationChange,
                    IntPtr.Zero, callback, 0, 0, WinEventOutOfContext);
            }

            internal bool Started { get { return hook != IntPtr.Zero; } }

            private void OnWindowEvent(IntPtr eventHook, uint eventId, IntPtr window,
                int objectId, int childId, uint eventThread, uint eventTime)
            {
                if (objectId == 0 && childId == 0 && window != IntPtr.Zero)
                    changed(window);
            }

            public void Dispose()
            {
                IntPtr active = hook;
                hook = IntPtr.Zero;
                if (active != IntPtr.Zero) UnhookWinEvent(active);
            }
        }

        internal sealed class TransitionSuppression : IDisposable
        {
            internal const int DeferredMaximumMilliseconds = 1000;
            private const int DeferredPollMilliseconds = 25;
            private static readonly object Synchronizer = new object();
            private static readonly Dictionary<IntPtr, OwnedLease> Owned =
                new Dictionary<IntPtr, OwnedLease>();
            private readonly IntPtr window;
            private readonly OwnedLease lease;
            private readonly bool activatedBySet;
            private readonly int activationResult;
            private readonly string activationError;
            private int disposed;

            internal TransitionSuppression(IntPtr target)
            {
                window = target;
                TryAcquire(target, out lease, out activatedBySet, out activationResult,
                    out activationError);
            }

            internal bool IsOwned
            {
                get { return lease != null && Interlocked.CompareExchange(ref disposed, 0, 0) == 0; }
            }

            internal bool ActivatedBySet { get { return activatedBySet; } }

            internal string ActivationOutcome
            {
                get
                {
                    if (activatedBySet) return "DwmSetWindowAttribute returned S_OK while enabling suppression.";
                    if (lease != null) return "An existing owned transition suppression lease was retained.";
                    if (activationError != null)
                        return "DwmSetWindowAttribute could not be called: " + activationError;
                    return "DwmSetWindowAttribute returned HRESULT 0x" +
                        ((uint)activationResult).ToString("X8") + " while enabling suppression.";
                }
            }

            internal bool ReleaseAttempted
            {
                get
                {
                    if (lease == null) return false;
                    lock (Synchronizer) return lease.ReleaseAttempts > 0;
                }
            }

            internal bool ReleasedBySet
            {
                get
                {
                    if (lease == null) return false;
                    lock (Synchronizer)
                        return lease.ReleaseAttempts == 1 && lease.ReleaseResult == 0;
                }
            }

            internal int ReleaseAttempts
            {
                get
                {
                    if (lease == null) return 0;
                    lock (Synchronizer) return lease.ReleaseAttempts;
                }
            }

            internal string ReleaseOutcome
            {
                get
                {
                    if (lease == null) return "No owned transition suppression lease was acquired.";
                    lock (Synchronizer)
                    {
                        if (lease.ReleaseAttempts == 0)
                            return "The final owned transition suppression lease has not been released.";
                        if (lease.ReleaseError != null)
                            return "DwmSetWindowAttribute could not be called while releasing: " +
                                lease.ReleaseError;
                        return "DwmSetWindowAttribute returned HRESULT 0x" +
                            ((uint)lease.ReleaseResult).ToString("X8") + " while releasing.";
                    }
                }
            }

            internal static int ActiveLeaseCount(IntPtr window)
            {
                lock (Synchronizer)
                {
                    OwnedLease active;
                    return Owned.TryGetValue(window, out active) ? active.Count : 0;
                }
            }

            internal static bool DeferRelease(TransitionSuppression suppression, Func<bool> stateReached)
            {
                if (suppression == null) throw new ArgumentNullException("suppression");
                if (stateReached == null) throw new ArgumentNullException("stateReached");
                if (!suppression.IsOwned)
                {
                    suppression.Dispose();
                    return false;
                }
                try
                {
                    // The timer owns the lease after this handoff; callers must not dispose it.
                    new DeferredRelease(suppression, stateReached);
                    return true;
                }
                catch (Exception)
                {
                    suppression.Dispose();
                    return false;
                }
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref disposed, 1) != 0) return;
                Release(window, lease);
            }

            private static void TryAcquire(IntPtr window, out OwnedLease lease,
                out bool activatedBySet, out int result, out string error)
            {
                lock (Synchronizer)
                {
                    OwnedLease existing;
                    if (Owned.TryGetValue(window, out existing))
                    {
                        existing.Count++;
                        lease = existing;
                        activatedBySet = false;
                        result = existing.ActivationResult;
                        error = null;
                        return;
                    }

                    lease = null;
                    activatedBySet = false;
                    error = null;
                    try
                    {
                        int disabled = 1;
                        result = SetDwmInt(window, DwmTransitionsForcedDisabled,
                            ref disabled, sizeof(int));
                    }
                    catch (Exception exception)
                    {
                        result = Int32.MinValue;
                        error = exception.GetType().Name + ": " + exception.Message;
                        return;
                    }
                    if (result != 0) return;

                    lease = new OwnedLease(result);
                    Owned.Add(window, lease);
                    activatedBySet = true;
                }
            }

            private static void Release(IntPtr window, OwnedLease lease)
            {
                if (lease == null) return;
                lock (Synchronizer)
                {
                    OwnedLease active;
                    if (!Owned.TryGetValue(window, out active) ||
                        !Object.ReferenceEquals(active, lease))
                        return;
                    if (--lease.Count > 0) return;

                    lease.ReleaseAttempts++;
                    try
                    {
                        int enabled = 0;
                        lease.ReleaseResult = SetDwmInt(window, DwmTransitionsForcedDisabled,
                            ref enabled, sizeof(int));
                    }
                    catch (Exception exception)
                    {
                        lease.ReleaseResult = Int32.MinValue;
                        lease.ReleaseError = exception.GetType().Name + ": " + exception.Message;
                    }
                    Owned.Remove(window);
                }
            }

            private sealed class OwnedLease
            {
                internal readonly int ActivationResult;
                internal int Count = 1;
                internal int ReleaseAttempts;
                internal int ReleaseResult;
                internal string ReleaseError;

                internal OwnedLease(int activationResult)
                {
                    ActivationResult = activationResult;
                }
            }

            private sealed class DeferredRelease
            {
                private readonly TransitionSuppression suppression;
                private readonly Func<bool> stateReached;
                private readonly int startedAt = Environment.TickCount;
                private readonly Timer timer;
                private int released;

                internal DeferredRelease(TransitionSuppression suppression, Func<bool> stateReached)
                {
                    this.suppression = suppression;
                    this.stateReached = stateReached;
                    timer = new Timer(Poll, null, Timeout.Infinite, Timeout.Infinite);
                    timer.Change(DeferredPollMilliseconds, Timeout.Infinite);
                }

                private void Poll(object ignored)
                {
                    if (Interlocked.CompareExchange(ref released, 0, 0) != 0) return;
                    bool reached = false;
                    try
                    {
                        reached = stateReached();
                    }
                    catch (Exception)
                    {
                    }
                    if (reached ||
                        unchecked((uint)(Environment.TickCount - startedAt)) >=
                            (uint)DeferredMaximumMilliseconds)
                    {
                        Release();
                        return;
                    }
                    try
                    {
                        timer.Change(DeferredPollMilliseconds, Timeout.Infinite);
                    }
                    catch (ObjectDisposedException)
                    {
                    }
                }

                private void Release()
                {
                    if (Interlocked.Exchange(ref released, 1) != 0) return;
                    timer.Dispose();
                    suppression.Dispose();
                }
            }
        }
    }
}

