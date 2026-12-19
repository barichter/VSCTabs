using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace VSCTabs
{
    internal sealed class Project
    {
        internal readonly IntPtr Window;
        internal readonly int ProcessId;
        internal Native.Placement Original;
        internal readonly Rectangle OriginalBounds;
        internal string Title;
        internal bool Alive { get { return Native.IsWindow(Window) && Native.Pid(Window) == ProcessId; } }

        internal Project(IntPtr window, Native.Placement placement)
        {
            Window = window;
            ProcessId = Native.Pid(window);
            Original = placement;
            OriginalBounds = Native.Bounds(window);
            Title = Native.Title(window);
        }

        internal static string Label(string title)
        {
            const string product = "Visual Studio Code";
            string cleaned = title.Trim();
            foreach (var sep in new[] { " - ", " \u2014 ", " \u2013 " })
            {
                int pos = cleaned.LastIndexOf(sep + product, StringComparison.OrdinalIgnoreCase);
                if (pos < 0) continue;
                cleaned = cleaned.Substring(0, pos);
                pos = cleaned.LastIndexOf(sep, StringComparison.Ordinal);
                return pos < 0 ? cleaned : cleaned.Substring(pos + sep.Length);
            }
            return cleaned.Length == 0 ? "VS Code" : cleaned;
        }
    }

    internal sealed class ProjectGroup
    {
        private const int ForegroundSettleMilliseconds = 500;
        internal struct DragState
        {
            internal readonly Rectangle Body, NormalBody;
            internal readonly bool Maximized;

            internal DragState(Rectangle body, Rectangle normalBody, bool maximized)
            {
                Body = body;
                NormalBody = normalBody;
                Maximized = maximized;
            }
        }
        internal readonly List<Project> Projects = new List<Project>();
        private readonly Dictionary<IntPtr, int> excluded = new Dictionary<IntPtr, int>();
        private readonly Dictionary<string, string> warningStates = new Dictionary<string, string>();
        private readonly Func<IntPtr, Rectangle, bool> placeWindow;
        private readonly Func<Project, bool> returnWindow;
        private readonly Func<Project, bool> focusWindow;
        private readonly Func<int> monotonicTickCount;
        private readonly Func<Rectangle, Rectangle> workingAreaForBody;
        private readonly int foregroundSettleMilliseconds;
        private bool foregroundFollowSuppressed;
        private int foregroundFollowSuppressedAt;
        internal Action<string> Warning;
        internal Project Active { get; private set; }
        internal Rectangle Body { get; private set; }
        internal bool Maximized { get; private set; }
        private Rectangle normalBody;
        internal bool Changed { get; set; }

        internal ProjectGroup() : this(new Func<IntPtr, Rectangle, bool>(Native.Place)) { }

        internal ProjectGroup(Func<IntPtr, Rectangle, bool> place)
            : this(place, ReturnWindow) { }

        internal ProjectGroup(Func<IntPtr, Rectangle, bool> place,
            Func<Rectangle, Rectangle> workingArea)
            : this(place, ReturnWindow, delegate(Project project)
            {
                return Native.TryFocus(project.Window);
            }, delegate { return Environment.TickCount; },
                ForegroundSettleMilliseconds, workingArea) { }

        internal ProjectGroup(Func<IntPtr, Rectangle, bool> place, Func<Project, bool> restore)
            : this(place, restore, delegate(Project project)
            {
                return Native.TryFocus(project.Window);
            }) { }

        internal ProjectGroup(Func<IntPtr, Rectangle, bool> place, Func<Project, bool> restore,
            Func<Project, bool> focus)
            : this(place, restore, focus,
                delegate { return Environment.TickCount; }, ForegroundSettleMilliseconds) { }

        internal ProjectGroup(Func<IntPtr, Rectangle, bool> place, Func<Project, bool> restore,
            Func<Project, bool> focus, Func<int> monotonicTickCount, int foregroundSettleMilliseconds)
            : this(place, restore, focus, monotonicTickCount, foregroundSettleMilliseconds, null) { }

        private ProjectGroup(Func<IntPtr, Rectangle, bool> place, Func<Project, bool> restore,
            Func<Project, bool> focus, Func<int> monotonicTickCount,
            int foregroundSettleMilliseconds, Func<Rectangle, Rectangle> workingArea)
        {
            if (place == null) throw new ArgumentNullException("place");
            if (restore == null) throw new ArgumentNullException("restore");
            if (focus == null) throw new ArgumentNullException("focus");
            if (monotonicTickCount == null) throw new ArgumentNullException("monotonicTickCount");
            if (foregroundSettleMilliseconds < 0)
                throw new ArgumentOutOfRangeException("foregroundSettleMilliseconds");
            placeWindow = place;
            returnWindow = restore;
            focusWindow = focus;
            this.monotonicTickCount = monotonicTickCount;
            this.foregroundSettleMilliseconds = foregroundSettleMilliseconds;
            workingAreaForBody = workingArea;
        }

        internal int StripHeight
        {
            get
            {
                uint dpi = Active == null ? 96u : Native.GetDpiForWindow(Active.Window);
                return StripHeightForDpi(dpi);
            }
        }

        internal static int StripHeightForDpi(uint dpi)
        {
            return Math.Max(32, (int)Math.Round(36 * Math.Max(96u, dpi) / 96.0));
        }

        internal void Scan(IEnumerable<IntPtr> handles)
        {
            Scan(handles, Native.GetForegroundWindow());
        }

        internal void Scan(IEnumerable<IntPtr> handles, IntPtr foreground)
        {
            int tickCount = monotonicTickCount();
            if (Projects.RemoveAll(p => !p.Alive) > 0) Changed = true;
            foreach (IntPtr key in excluded.Keys.ToArray())
                if (!Native.IsWindow(key) || Native.Pid(key) != excluded[key]) excluded.Remove(key);

            foreach (IntPtr h in handles)
            {
                if (excluded.ContainsKey(h) || Projects.Any(p => p.Window == h) || Native.IsHungAppWindow(h)) continue;
                Native.Placement initial;
                string captureOperation = "capture:" + h.ToString();
                if (!Native.TryCapture(h, out initial))
                {
                    ReportFailure(captureOperation, "state-unavailable",
                        "A VS Code window could not be enrolled because Windows denied its state. " +
                        "Restore that window from the taskbar and leave the project open.");
                    continue;
                }
                ClearFailure(captureOperation);
                Projects.Add(new Project(h, initial));
                Changed = true;
            }

            if ((Active != null && !Projects.Contains(Active)) || (Active == null && Projects.Count > 0))
            {
                Active = null;
                var first = Projects.FirstOrDefault(p => p.Window == foreground) ??
                    Projects.FirstOrDefault(p => !Native.IsIconic(p.Window)) ?? Projects.FirstOrDefault();
                if (first != null) Select(first, Body.IsEmpty, false);
                else { Body = Rectangle.Empty; Maximized = false; }
                Changed = true;
            }
            Project preservedForeground = FollowForeground(foreground, tickCount);
            foreach (var p in Projects)
            {
                string title = Native.Title(p.Window);
                if (p.Title != title) { p.Title = title; Changed = true; }
                if (Active != null && p != Active && p != preservedForeground &&
                    !Native.IsIconic(p.Window) &&
                    !Native.IsHungAppWindow(p.Window))
                    Minimize(p);
            }
        }

        internal void FollowForeground()
        {
            FollowForeground(Native.GetForegroundWindow());
        }

        internal void FollowForeground(IntPtr foreground)
        {
            FollowForeground(foreground, monotonicTickCount());
        }

        private Project FollowForeground(IntPtr foreground, int tickCount)
        {
            if (foregroundFollowSuppressed)
            {
                uint elapsed = unchecked((uint)(tickCount - foregroundFollowSuppressedAt));
                if (elapsed < (uint)foregroundSettleMilliseconds)
                    return Projects.FirstOrDefault(w => w.Window == foreground &&
                        w.Alive && !Native.IsIconic(w.Window));
                foregroundFollowSuppressed = false;
            }
            var p = Projects.FirstOrDefault(w => w.Window == foreground && w.Alive && !Native.IsIconic(w.Window));
            if (p != null && p != Active) Select(p, false, false);
            return null;
        }

        private void SuppressForegroundFollow()
        {
            foregroundFollowSuppressed = foregroundSettleMilliseconds > 0;
            if (foregroundFollowSuppressed)
                foregroundFollowSuppressedAt = monotonicTickCount();
        }

        internal void Select(Project next, bool initial, bool focus)
        {
            if (next == null || !next.Alive || Native.IsHungAppWindow(next.Window)) return;
            var last = Active;
            bool wasMax = Native.IsZoomed(next.Window) || (Native.IsIconic(next.Window) && (next.Original.Flags & 2) != 0);
            if (last != null && last.Alive && last != next && !Native.IsIconic(last.Window)) Observe();

            Native.Placement previous;
            if (!Native.TryCapture(next.Window, out previous))
            {
                ReportFailure(Operation("capture-before-select", next), "state-unavailable",
                    "Could not read the state of \"" + ProjectName(next) +
                    "\". Restore that VS Code window, then select it again.");
                return;
            }
            Rectangle previousBounds = Native.Bounds(next.Window);
            ClearFailure(Operation("capture-before-select", next));

            if (Native.IsIconic(next.Window) || Native.IsZoomed(next.Window))
            {
                if (!Native.TryRestore(next.Window))
                {
                    bool recovered = Native.TryRestorePlacement(next.Window, previous, previousBounds);
                    ReportFailure(Operation("restore-for-select", next), recovered ? "recovered" : "not-recovered",
                        "Windows could not restore \"" + ProjectName(next) + "\". " +
                        (recovered ? "Its previous state was restored; try selecting it again." :
                            "Restore it from the taskbar before selecting it again."));
                    return;
                }
                ClearFailure(Operation("restore-for-select", next));
            }

            bool useInitial = initial || Body.IsEmpty;
            bool candidateMax = useInitial ? wasMax : Maximized;
            uint nextDpi = Native.GetDpiForWindow(next.Window);
            Rectangle candidateNormal = Fit(
                useInitial ? Native.Bounds(next.Window) : normalBody, false, nextDpi);
            Rectangle candidateBody = useInitial || !candidateMax ? (useInitial ? candidateNormal : Body) :
                Fit(Body, true, nextDpi);
            candidateBody = Fit(candidateBody, candidateMax, nextDpi);
            if (candidateNormal.IsEmpty && !candidateMax) candidateNormal = candidateBody;
            if (!placeWindow(next.Window, candidateBody))
            {
                bool recovered = Native.TryRestorePlacement(next.Window, previous, previousBounds);
                ReportFailure(Operation("place-for-select", next), recovered ? "recovered" : "not-recovered",
                    "Windows could not place \"" + ProjectName(next) + "\". " +
                    (recovered ? "The previous project is still active; try selecting this window again." :
                        "The previous project is still active. Restore this window from the taskbar or release it."));
                return;
            }
            ClearFailure(Operation("place-for-select", next));

            if (focus && !Focus(next))
            {
                bool recovered = Native.TryRestorePlacement(next.Window, previous, previousBounds);
                if (recovered)
                    ClearFailure(Operation("rollback-focus-select", next));
                else
                    ReportFailure(Operation("rollback-focus-select", next), "not-recovered",
                        "Windows could not restore the requested project after a failed focus handoff. " +
                        "Use its taskbar window; the previous project remains active.");
                return;
            }

            Active = next;
            Body = candidateBody;
            Maximized = candidateMax;
            if (!Maximized || useInitial) normalBody = candidateNormal;
            if (last != null && last != next && last.Alive && !Native.IsHungAppWindow(last.Window))
                Minimize(last);
            if (focus) SuppressForegroundFollow();
            Changed = true;
        }

        internal bool FocusActive()
        {
            return Active == null ? false : Focus(Active);
        }

        // All group geometry is expressed as the visible VS Code body in physical screen pixels.
        private Rectangle Fit(Rectangle body, bool maximize)
        {
            return Fit(body, maximize, Active == null ? 96u :
                Native.GetDpiForWindow(Active.Window));
        }

        private Rectangle Fit(Rectangle body, bool maximize, uint dpi)
        {
            return Fit(body, maximize, dpi, StripHeightForDpi(dpi));
        }

        private Rectangle Fit(Rectangle body, bool maximize, uint dpi, int stripHeight)
        {
            Rectangle work = maximize
                ? (workingAreaForBody == null ? Screen.FromRectangle(body).WorkingArea : workingAreaForBody(body))
                : DesktopWorkingArea();
            return FitToWorkingArea(body, work, maximize, stripHeight);
        }

        private static Rectangle DesktopWorkingArea()
        {
            return DesktopWorkingArea(Screen.AllScreens.Select(screen => screen.WorkingArea));
        }

        internal static Rectangle DesktopWorkingArea(IEnumerable<Rectangle> workingAreas)
        {
            Rectangle work = Rectangle.Empty;
            foreach (Rectangle area in workingAreas)
                work = work.IsEmpty ? area : Rectangle.Union(work, area);
            return work;
        }

        internal static Rectangle FitToWorkingArea(Rectangle body, Rectangle work,
            bool maximize, int stripHeight)
        {
            if (stripHeight < 0) throw new ArgumentOutOfRangeException("stripHeight");
            if (maximize) return Rectangle.FromLTRB(work.Left, work.Top + stripHeight,
                work.Right, work.Bottom);
            int width = Math.Min(Math.Max(Math.Min(300, work.Width), body.Width), work.Width);
            int availableHeight = Math.Max(0, work.Height - stripHeight);
            int height = Math.Min(Math.Max(Math.Min(180, availableHeight), body.Height),
                availableHeight);
            return new Rectangle(Math.Max(work.Left, Math.Min(body.X, work.Right - width)),
                Math.Max(work.Top + stripHeight,
                    Math.Min(body.Y, work.Bottom - height)), width, height);
        }

        internal void Observe()
        {
            if (Active == null || !Active.Alive || Native.IsIconic(Active.Window) || Native.IsHungAppWindow(Active.Window)) return;
            if (Native.IsZoomed(Active.Window))
            {
                Native.Placement previous;
                if (!Native.TryCapture(Active.Window, out previous))
                {
                    ReportFailure(Operation("native-maximize", Active), "restore-failed",
                        "Windows could not translate a native maximize on \"" + ProjectName(Active) +
                        "\" into group geometry. Restore the window and try again.");
                    return;
                }
                Rectangle previousBounds = Native.Bounds(Active.Window);
                if (!Native.TryRestore(Active.Window))
                {
                    bool recovered = Native.TryRestorePlacement(Active.Window, previous, previousBounds);
                    ReportFailure(Operation("native-maximize", Active), recovered ? "recovered" : "not-recovered",
                        "Windows could not translate a native maximize on \"" + ProjectName(Active) +
                        "\" into group geometry. " + (recovered ? "Its previous state was restored." :
                            "Restore the window and try again."));
                    return;
                }
                if (!Maximized) normalBody = Body;
                var candidate = Fit(Body, true);
                if (placeWindow(Active.Window, candidate))
                {
                    Body = candidate;
                    Maximized = true;
                    ClearFailure(Operation("native-maximize", Active));
                }
                else
                {
                    bool recovered = Native.TryRestorePlacement(Active.Window, previous, previousBounds);
                    ReportFailure(Operation("native-maximize", Active), recovered ? "recovered" : "not-recovered",
                        "Windows could not resize the active project after maximize. " +
                        (recovered ? "Its previous window state was restored." :
                            "Use the taskbar window menu to restore or move it."));
                }
                return;
            }
            var actual = Native.Bounds(Active.Window);
            if (actual.Width < 1 || actual.Height < 1) return;
            if (actual != Body)
            {
                Maximized = false;
                Body = actual;
                normalBody = actual;
            }
            // Native drags and Snap can cross into a differently sized monitor.
            // Fit only after mouse capture ends so the user's gesture remains direct.
            if (Native.GetAsyncKeyState(1) >= 0)
            {
                var candidate = Fit(Body, false);
                if (candidate != Body)
                {
                    Native.Placement previous;
                    if (!Native.TryCapture(Active.Window, out previous))
                    {
                        ReportFailure(Operation("reserve-strip", Active), "state-unavailable",
                            "Windows did not expose the state of \"" + ProjectName(Active) +
                            "\" while reserving the tab row. Move it slightly and try again.");
                        return;
                    }
                    if (placeWindow(Active.Window, candidate))
                    {
                        Body = candidate;
                        if (!Maximized) normalBody = Body;
                        ClearFailure(Operation("reserve-strip", Active));
                    }
                    else
                    {
                        bool recovered = Native.TryRestorePlacement(Active.Window, previous, actual);
                        ReportFailure(Operation("reserve-strip", Active), recovered ? "recovered" : "not-recovered",
                            "Windows did not accept the group position for \"" + ProjectName(Active) + "\". " +
                            (recovered ? "The previous valid position was restored." :
                                "Move the window slightly, or drag the tab strip again."));
                    }
                }
            }
        }

        internal void ToggleMaximize()
        {
            if (Active == null || !Active.Alive) return;
            Native.Placement previous;
            if (!Native.TryCapture(Active.Window, out previous))
            {
                ReportFailure(Operation("toggle-maximize", Active), "state-unavailable",
                    "Windows did not expose the state of \"" + ProjectName(Active) +
                    "\". Restore that window before changing group size.");
                return;
            }
            Rectangle previousBounds = Native.Bounds(Active.Window);
            bool candidateMax = !Maximized;
            var candidateNormal = candidateMax ? Body : normalBody;
            var candidate = Fit(candidateMax ? Body : normalBody, candidateMax);
            if (!placeWindow(Active.Window, candidate))
            {
                bool recovered = Native.TryRestorePlacement(Active.Window, previous, previousBounds);
                ReportFailure(Operation("toggle-maximize", Active), recovered ? "recovered" : "not-recovered",
                    "Windows could not " + (candidateMax ? "maximize" : "restore") + " \"" +
                    ProjectName(Active) + "\". " + (recovered ? "Its prior size was restored." :
                        "Use its taskbar window menu and try again."));
                return;
            }
            if (!Maximized) normalBody = candidateNormal;
            Maximized = candidateMax;
            Body = candidate;
            ClearFailure(Operation("toggle-maximize", Active));
        }

        internal void DragTo(Point point, Point offset)
        {
            DragTo(point, offset, StripHeightForDpi(Native.GetDpiForPoint(point)));
        }

        internal void DragTo(Point point, Point offset, int stripHeight)
        {
            DragTo(point, offset, stripHeight, true);
        }

        internal void PreviewDragTo(Point point, Point offset, int stripHeight)
        {
            DragTo(point, offset, stripHeight, false);
        }

        internal DragState CaptureDragState()
        {
            return new DragState(Body, normalBody, Maximized);
        }

        internal void CancelDrag(DragState state)
        {
            if (Active == null || !Active.Alive) return;
            if (Body != state.Body && !placeWindow(Active.Window, state.Body))
            {
                ReportFailure(Operation("drag-cancel", Active), "not-restored",
                    "Windows could not restore \"" + ProjectName(Active) +
                    "\" after the drag was canceled. Move it slightly and try again.");
                return;
            }
            Body = state.Body;
            normalBody = state.NormalBody;
            Maximized = state.Maximized;
            ClearFailure(Operation("drag-cancel", Active));
        }

        private void DragTo(Point point, Point offset, int stripHeight, bool reportFailures)
        {
            if (Active == null || !Active.Alive) return;
            Native.Placement previous;
            if (!Native.TryCapture(Active.Window, out previous))
            {
                if (reportFailures)
                    ReportFailure(Operation("drag-place", Active), "state-unavailable",
                        "Windows did not expose the state of \"" + ProjectName(Active) +
                        "\". Release the mouse and try dragging again.");
                return;
            }
            Rectangle previousBounds = Native.Bounds(Active.Window);
            Rectangle work = DesktopWorkingArea();
            var baseBody = Maximized ? FitToWorkingArea(normalBody, work, false, stripHeight) : Body;
            var candidate = new Rectangle(point.X - Math.Min(offset.X, baseBody.Width - 24),
                point.Y - offset.Y + stripHeight, baseBody.Width, baseBody.Height);
            candidate = FitToWorkingArea(candidate, work, false, stripHeight);
            if (candidate == Body && Native.Bounds(Active.Window) == candidate) return;
            if (!placeWindow(Active.Window, candidate))
            {
                bool recovered = Native.TryRestorePlacement(Active.Window, previous, previousBounds);
                if (reportFailures)
                    ReportFailure(Operation("drag-place", Active), recovered ? "recovered" : "not-recovered",
                        "Windows could not move \"" + ProjectName(Active) + "\". " +
                        (recovered ? "Its prior position was restored." :
                            "Release the mouse, then drag the tab strip again."));
                return;
            }
            Maximized = false;
            Body = candidate;
            normalBody = Body;
            ClearFailure(Operation("drag-place", Active));
        }

        internal bool Release(Project project)
        {
            if (project == null || !Projects.Contains(project)) return true;
            excluded[project.Window] = project.ProcessId;
            Projects.Remove(project);
            bool wasActive = project == Active;
            if (wasActive) Active = null;
            bool restored = returnWindow(project);
            if (!restored)
                ReportFailure(Operation("release-restore", project), "restore-failed",
                    "The project \"" + ProjectName(project) +
                    "\" was released but Windows could not restore its original position and state. " +
                    "Restore it from the taskbar or use Alt+Space, Move/Restore.");
            else
                ClearFailure(Operation("release-restore", project));
            if (wasActive && Projects.Count > 0)
            {
                Select(Projects[0], false, false);
                FocusActive();
            }
            if (Projects.Count == 0) { Body = Rectangle.Empty; Maximized = false; }
            Changed = true;
            return restored;
        }

        internal void AllowReleased() { excluded.Clear(); }

        internal bool Reorder(Project project, int destination)
        {
            int source = project == null ? -1 : Projects.IndexOf(project);
            if (source < 0 || destination < 0 || destination >= Projects.Count ||
                source == destination) return false;
            Projects.RemoveAt(source);
            Projects.Insert(destination, project);
            Changed = true;
            return true;
        }

        internal List<Project> ReleaseAll()
        {
            var failed = new List<Project>();
            foreach (var p in Projects.ToArray())
                if (!returnWindow(p)) failed.Add(p);
            Projects.Clear();
            Active = null;
            Body = Rectangle.Empty;
            warningStates.Clear();
            return failed;
        }

        private static bool ReturnWindow(Project p)
        {
            if (!p.Alive) return true;
            var placement = p.Original;
            // Ask Windows to queue restoration if the editor's UI thread is busy.
            if (Native.IsHungAppWindow(p.Window)) placement.Flags |= 4;
            return Native.TryRestorePlacement(p.Window, placement, p.OriginalBounds);
        }

        private bool Minimize(Project p)
        {
            if (p == null || !p.Alive) return true;
            string operation = Operation("minimize", p);
            if (Native.TryMinimize(p.Window))
            {
                ClearFailure(operation);
                return true;
            }
            ReportFailure(operation, "not-minimized",
                "Windows could not minimize the inactive project \"" + ProjectName(p) +
                "\". Release it from the group menu if it should stay independent.");
            return false;
        }

        private bool Focus(Project project)
        {
            if (project == null || !project.Alive) return false;
            string operation = Operation("focus", project);
            if (focusWindow(project))
            {
                ClearFailure(operation);
                return true;
            }
            ReportFailure(operation, "not-foreground",
                "Windows did not give keyboard focus to \"" + ProjectName(project) +
                "\". The group kept its valid previous state; activate that VS Code window once, then retry.");
            return false;
        }

        private void ReportFailure(string operation, string state, string message)
        {
            string previous;
            if (warningStates.TryGetValue(operation, out previous) && previous == state) return;
            warningStates[operation] = state;
            if (Warning != null) Warning(message);
        }

        private void ClearFailure(string operation)
        {
            warningStates.Remove(operation);
        }

        private static string Operation(string name, Project project)
        {
            return name + ":" + project.Window.ToString();
        }

        private static string ProjectName(Project project)
        {
            string label = Project.Label(project.Title);
            return label.Length == 0 ? "VS Code window" : label;
        }
    }
}

