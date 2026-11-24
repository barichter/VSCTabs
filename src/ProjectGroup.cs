using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CodeWindowTabs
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
        private const int MinimumPaneWidth = 300;
        private const int MinimumPaneHeight = 180;
        private const string SideBySideSizeOperation = "open-side-by-side-size";
        private const string SideBySideWidthInsufficientState = "width-insufficient";
        private const string SideBySideHeightInsufficientState = "height-insufficient";
        private const string SideBySideWidthAndHeightInsufficientState =
            "width-and-height-insufficient";
        internal readonly List<Project> Projects = new List<Project>();
        private readonly Dictionary<IntPtr, int> excluded = new Dictionary<IntPtr, int>();
        private readonly Dictionary<string, string> warningStates = new Dictionary<string, string>();
        private readonly Func<IntPtr, Rectangle, bool> placeWindow;
        private readonly Func<Project, bool> returnWindow;
        private readonly Func<Project, bool> focusWindow;
        private readonly Func<int> monotonicTickCount;
        private readonly int foregroundSettleMilliseconds;
        private bool foregroundFollowSuppressed;
        private int foregroundFollowSuppressedAt;
        internal Action<string> Warning;
        internal Project Active { get; private set; }
        internal Project SideBySideLeft { get; private set; }
        internal Project SideBySideRight { get; private set; }
        internal Rectangle Body { get; private set; }
        internal bool Maximized { get; private set; }
        private Rectangle normalBody;
        private Rectangle sideBySideNormalBody;
        internal bool Changed { get; set; }
        internal bool IsSideBySide
        {
            get { return SideBySideLeft != null && SideBySideRight != null; }
        }

        internal bool CanOpenSideBySide(Project target)
        {
            return !IsSideBySide && Active != null && target != null && target != Active &&
                Projects.Contains(Active) && Projects.Contains(target) &&
                CanUseWindow(Active) && CanUseWindow(target);
        }

        internal bool IsSplitMember(Project project)
        {
            return IsSideBySide && (project == SideBySideLeft || project == SideBySideRight);
        }

        internal bool IsLayoutWindow(IntPtr window)
        {
            if (Active != null && Active.Window == window) return true;
            return IsSideBySide &&
                (SideBySideLeft.Window == window || SideBySideRight.Window == window);
        }

        internal ProjectGroup() : this(new Func<IntPtr, Rectangle, bool>(Native.Place)) { }

        internal ProjectGroup(Func<IntPtr, Rectangle, bool> place)
            : this(place, ReturnWindow) { }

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
        }

        internal int StripHeight
        {
            get
            {
                uint dpi = Active == null ? 96u : Native.GetDpiForWindow(Active.Window);
                return Math.Max(32, (int)Math.Round(36 * Math.Max(96u, dpi) / 96.0));
            }
        }

        internal void Scan(IEnumerable<IntPtr> handles)
        {
            Scan(handles, Native.GetForegroundWindow());
        }

        internal void Scan(IEnumerable<IntPtr> handles, IntPtr foreground)
        {
            int tickCount = monotonicTickCount();
            if (Projects.RemoveAll(p => !p.Alive) > 0)
            {
                if (IsSideBySide && (!Projects.Contains(SideBySideLeft) ||
                    !Projects.Contains(SideBySideRight)))
                    RepairSideBySide("split-member-closed");
                Changed = true;
            }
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
                bool inactive = IsSideBySide ? !IsSplitMember(p) :
                    Active != null && p != Active && p != preservedForeground;
                if (inactive && !Native.IsIconic(p.Window) && !Native.IsHungAppWindow(p.Window))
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
            if (IsSideBySide)
            {
                Project splitForeground = Projects.FirstOrDefault(w =>
                    w.Window == foreground && CanUseWindow(w) && IsSplitMember(w));
                if (splitForeground != null)
                {
                    if (splitForeground != Active)
                    {
                        Active = splitForeground;
                        Changed = true;
                    }
                    return splitForeground;
                }
                Project otherForeground = Projects.FirstOrDefault(w =>
                    w.Window == foreground && CanUseWindow(w) && !IsSplitMember(w));
                if (otherForeground != null && !Native.IsIconic(otherForeground.Window))
                    Minimize(otherForeground);
                return null;
            }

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
            if (IsSideBySide)
            {
                if (!Projects.Contains(next)) return;
                SelectFromSideBySide(next, focus);
                return;
            }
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
            Rectangle candidateNormal = useInitial ? Fit(Native.Bounds(next.Window), false) : normalBody;
            Rectangle candidateBody = useInitial || !candidateMax ? (useInitial ? candidateNormal : Body) :
                Fit(Body, true);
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

        internal bool OpenSideBySide(Project right)
        {
            if (Active == null || right == null || right == Active ||
                !Projects.Contains(Active) || !Projects.Contains(right) ||
                IsSideBySide || !CanUseWindow(Active) || !CanUseWindow(right))
                return false;
            bool fitsWidth = CanFitSideBySideWidth(Body);
            bool fitsHeight = CanFitSideBySideHeight(Body);
            if (!fitsWidth || !fitsHeight)
            {
                if (!fitsWidth && !fitsHeight)
                    ReportFailure(SideBySideSizeOperation,
                        SideBySideWidthAndHeightInsufficientState,
                        "Open side by side needs a group body at least " +
                        (MinimumPaneWidth * 2) + " pixels wide and " + MinimumPaneHeight +
                        " pixels tall (" + MinimumPaneWidth + " pixels per pane). " +
                        "Increase the VS Code group's width and height, then try again.");
                else if (!fitsWidth)
                    ReportFailure(SideBySideSizeOperation, SideBySideWidthInsufficientState,
                        "Open side by side needs a group body at least " +
                        (MinimumPaneWidth * 2) + " pixels wide so each pane has " +
                        MinimumPaneWidth + " usable pixels. Increase the group's width and try again.");
                else
                    ReportFailure(SideBySideSizeOperation, SideBySideHeightInsufficientState,
                        "Open side by side needs a group body at least " +
                        MinimumPaneHeight + " pixels tall. Increase the group's height and try again.");
                return false;
            }
            ClearFailure(SideBySideSizeOperation);

            Rectangle candidateNormalBody = Maximized ?
                FitSideBySideNormal(normalBody.IsEmpty ? Body : normalBody, Body) : Body;
            if (!CanFitSideBySide(candidateNormalBody))
            {
                ReportFailure("open-side-by-side-normal", "too-narrow",
                    "Windows cannot provide a valid side-by-side restore size on this monitor. " +
                    "Move the group or make the available workspace larger, then try again.");
                return false;
            }

            List<WindowSnapshot> previous;
            if (!TryCapture(Projects.Where(project => project == Active || project == right ||
                !Native.IsIconic(project.Window)), out previous, "open-side-by-side-capture",
                "Windows could not capture every project before opening side by side. " +
                "Restore or release the affected window, then try again."))
                return false;

            Rectangle leftBounds;
            Rectangle rightBounds;
            GetSideBySideBounds(Body, out leftBounds, out rightBounds);
            bool placed = TryPlaceActivePanes(Active, right, leftBounds, rightBounds);
            if (placed)
            {
                foreach (Project project in Projects)
                {
                    if (project == Active || project == right || Native.IsIconic(project.Window))
                        continue;
                    if (!Native.TryMinimize(project.Window))
                    {
                        placed = false;
                        break;
                    }
                }
            }
            if (!placed || !SideBySidePlacementIsValid(Active, right, Body))
            {
                bool recovered = TryRestore(previous);
                ReportFailure("open-side-by-side-place", recovered ? "recovered" : "not-recovered",
                    "Windows could not place both side-by-side panes. " +
                    (recovered ? "Every project was restored to its previous state; try again after " +
                        "moving the group slightly." :
                        "Restore the affected project windows from the taskbar before trying again."));
                return false;
            }

            SideBySideLeft = Active;
            SideBySideRight = right;
            sideBySideNormalBody = candidateNormalBody;
            ClearFailure("open-side-by-side-capture");
            ClearFailure("open-side-by-side-place");
            ClearFailure("open-side-by-side-normal");
            Changed = true;
            return true;
        }

        private void SelectFromSideBySide(Project next, bool focus)
        {
            TryExitSideBySide(next, focus, "exit-side-by-side-capture",
                "exit-side-by-side-place",
                "Windows could not capture the paired windows before returning to one project. " +
                "Activate a paired window and retry.",
                "Windows could not return to a single visible project.", null, null);
        }

        internal bool FocusActive()
        {
            return Active == null ? false : Focus(Active);
        }

        // All group geometry is expressed as the visible VS Code body in physical screen pixels.
        private Rectangle Fit(Rectangle body, bool maximize)
        {
            Rectangle work = Screen.FromRectangle(body).WorkingArea;
            int strip = StripHeight;
            if (maximize) return Rectangle.FromLTRB(work.Left, work.Top + strip, work.Right, work.Bottom);
            int width = Math.Min(Math.Max(MinimumPaneWidth, body.Width), work.Width);
            int height = Math.Min(Math.Max(MinimumPaneHeight, body.Height),
                Math.Max(MinimumPaneHeight, work.Height - strip));
            return new Rectangle(Math.Max(work.Left, Math.Min(body.X, work.Right - width)),
                Math.Max(work.Top + strip, Math.Min(body.Y, work.Bottom - height)), width, height);
        }

        private Rectangle FitSideBySideNormal(Rectangle body, Rectangle screenBody)
        {
            Rectangle work = Screen.FromRectangle(screenBody).WorkingArea;
            int strip = StripHeight;
            int width = Math.Min(Math.Max(MinimumPaneWidth * 2, body.Width), work.Width);
            int availableHeight = work.Height - strip;
            int height = Math.Min(Math.Max(MinimumPaneHeight, body.Height), availableHeight);
            int right = work.Right - width;
            int bottom = work.Bottom - height;
            return new Rectangle(Math.Max(work.Left, Math.Min(body.X, right)),
                Math.Max(work.Top + strip, Math.Min(body.Y, bottom)), width, height);
        }

        internal void Observe()
        {
            if (IsSideBySide)
            {
                if (!Projects.Contains(SideBySideLeft) || !Projects.Contains(SideBySideRight) ||
                    !SideBySidePlacementIsValid(SideBySideLeft, SideBySideRight, Body))
                {
                    RepairSideBySide("split-layout-invalid");
                    return;
                }
                foreach (Project project in Projects)
                {
                    if (IsSplitMember(project) || Native.IsIconic(project.Window)) continue;
                    if (!Minimize(project))
                    {
                        RepairSideBySide("split-nonmember-visible");
                        return;
                    }
                }
                return;
            }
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
            // Native title-bar drags and Snap can put the top edge against the work area.
            // Reserve the tab row once the user's drag finishes.
            if (Native.GetAsyncKeyState(1) >= 0)
            {
                var work = Screen.FromRectangle(Body).WorkingArea;
                if (Body.Top - StripHeight < work.Top)
                {
                    Native.Placement previous;
                    if (!Native.TryCapture(Active.Window, out previous))
                    {
                        ReportFailure(Operation("reserve-strip", Active), "state-unavailable",
                            "Windows did not expose the state of \"" + ProjectName(Active) +
                            "\" while reserving the tab row. Move it slightly and try again.");
                        return;
                    }
                    int bottom = Math.Max(work.Top + StripHeight + 180, Body.Bottom);
                    var candidate = Rectangle.FromLTRB(Body.Left, work.Top + StripHeight, Body.Right, bottom);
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
            if (IsSideBySide)
            {
                Rectangle candidateBody = !Maximized ? Body : sideBySideNormalBody;
                var splitCandidate = Fit(candidateBody, !Maximized);
                if (!CanFitSideBySide(splitCandidate))
                {
                    ReportFailure("split-toggle-maximize", "too-narrow",
                        "Windows cannot provide two usable panes at this monitor size. " +
                        "Restore or move the group, then try again.");
                    return;
                }
                if (!TryCommitSideBySideBody(splitCandidate, "split-toggle-maximize",
                    "Windows could not " + (!Maximized ? "maximize" : "restore") +
                    " the two side-by-side panes."))
                    return;
                if (!Maximized) sideBySideNormalBody = candidateBody;
                Maximized = !Maximized;
                Body = splitCandidate;
                ClearFailure("split-toggle-maximize");
                Changed = true;
                return;
            }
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
            if (Active == null || !Active.Alive) return;
            if (IsSideBySide)
            {
                var splitBaseBody = Maximized ? sideBySideNormalBody : Body;
                var splitCandidate = new Rectangle(
                    point.X - Math.Min(offset.X, splitBaseBody.Width - 24),
                    point.Y - offset.Y + StripHeight, splitBaseBody.Width, splitBaseBody.Height);
                if (!TryCommitSideBySideBody(splitCandidate, "split-drag-place",
                    "Windows could not move both side-by-side panes."))
                    return;
                Maximized = false;
                Body = splitCandidate;
                sideBySideNormalBody = Body;
                ClearFailure("split-drag-place");
                Changed = true;
                return;
            }
            Native.Placement previous;
            if (!Native.TryCapture(Active.Window, out previous))
            {
                ReportFailure(Operation("drag-place", Active), "state-unavailable",
                    "Windows did not expose the state of \"" + ProjectName(Active) +
                    "\". Release the mouse and try dragging again.");
                return;
            }
            Rectangle previousBounds = Native.Bounds(Active.Window);
            var baseBody = Maximized ? Fit(normalBody, false) : Body;
            var candidate = new Rectangle(point.X - Math.Min(offset.X, baseBody.Width - 24),
                point.Y - offset.Y + StripHeight, baseBody.Width, baseBody.Height);
            if (!placeWindow(Active.Window, candidate))
            {
                bool recovered = Native.TryRestorePlacement(Active.Window, previous, previousBounds);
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
            if (IsSplitMember(project))
                return ReleaseSideBySideMember(project);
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

        private bool ReleaseSideBySideMember(Project project)
        {
            Project survivor = project == SideBySideLeft ? SideBySideRight : SideBySideLeft;
            bool restored = false;
            bool exited = TryExitSideBySide(survivor, false, "split-member-release-capture",
                "split-member-release",
                "Windows could not capture the paired windows before releasing one project.",
                "Windows could not place the surviving project after the split release.",
                project, delegate
                {
                    restored = returnWindow(project);
                    if (!restored)
                    {
                        ReportFailure(Operation("release-restore", project), "restore-failed",
                            "The project \"" + ProjectName(project) +
                            "\" was released but Windows could not restore its original position " +
                            "and state. Restore it from the taskbar or use Alt+Space, Move/Restore.");
                    }
                    else
                        ClearFailure(Operation("release-restore", project));
                    excluded[project.Window] = project.ProcessId;
                    Projects.Remove(project);
                    return true;
                });
            return exited && restored;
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
            ClearSideBySide();
            Active = null;
            Body = Rectangle.Empty;
            Maximized = false;
            normalBody = Rectangle.Empty;
            warningStates.Clear();
            return failed;
        }

        private bool TryCommitSideBySideBody(Rectangle candidate, string operation, string failure)
        {
            if (!SideBySidePlacementIsValid(SideBySideLeft, SideBySideRight, Body))
            {
                RepairSideBySide("split-layout-invalid");
                return false;
            }
            List<WindowSnapshot> previous;
            if (!TryCapture(new[] { SideBySideLeft, SideBySideRight }, out previous,
                operation + "-capture",
                "Windows could not capture both side-by-side panes before changing group geometry. " +
                "Release the mouse and try again."))
                return false;
            Rectangle left;
            Rectangle right;
            GetSideBySideBounds(candidate, out left, out right);
            bool placed = TryPlaceActivePanes(SideBySideLeft, SideBySideRight, left, right) &&
                SideBySidePlacementIsValid(SideBySideLeft, SideBySideRight, candidate);
            if (!placed)
            {
                bool recovered = TryRestore(previous);
                ReportFailure(operation, recovered ? "recovered" : "not-recovered",
                    failure + " " + (recovered ?
                        "Both panes returned to their previous placement." :
                        "Restore each pane from the taskbar before trying again."));
            }
            return placed;
        }

        private bool TryPlaceActivePanes(Project left, Project right,
            Rectangle leftBounds, Rectangle rightBounds)
        {
            return left != null && right != null && left != right &&
                TryPrepareNormal(left) && placeWindow(left.Window, leftBounds) &&
                WindowMatches(left, leftBounds) &&
                TryPrepareNormal(right) && placeWindow(right.Window, rightBounds) &&
                WindowMatches(right, rightBounds);
        }

        private bool TryPrepareNormal(Project project)
        {
            if (!CanUseWindow(project)) return false;
            if (Native.IsIconic(project.Window) || Native.IsZoomed(project.Window))
                return Native.TryRestore(project.Window) && !Native.IsIconic(project.Window) &&
                    !Native.IsZoomed(project.Window);
            return true;
        }

        private void RepairSideBySide(string operation)
        {
            Project survivor = null;
            Rectangle leftBounds;
            Rectangle rightBounds;
            GetSideBySideBounds(Body, out leftBounds, out rightBounds);
            if (Active != null && IsSplitMember(Active) && Projects.Contains(Active) &&
                CanUseWindow(Active) &&
                WindowMatches(Active, Active == SideBySideLeft ? leftBounds : rightBounds))
                survivor = Active;
            if (survivor == null)
            {
                Project[] members = { SideBySideLeft, SideBySideRight };
                Rectangle[] bounds = { leftBounds, rightBounds };
                for (int index = 0; index < members.Length; index++)
                {
                    Project project = members[index];
                    if (project != null && Projects.Contains(project) && CanUseWindow(project) &&
                        WindowMatches(project, bounds[index]))
                    {
                        survivor = project;
                        break;
                    }
                }
            }
            if (survivor == null)
            {
                foreach (Project project in new[] { SideBySideLeft, SideBySideRight })
                {
                    if (project != null && Projects.Contains(project) && CanUseWindow(project))
                    {
                        survivor = project;
                        break;
                    }
                }
            }
            PromoteSplitSurvivor(survivor, operation);
        }

        private bool PromoteSplitSurvivor(Project survivor, string operation)
        {
            if (survivor == null || !Projects.Contains(survivor) || !CanUseWindow(survivor))
            {
                survivor = Projects.FirstOrDefault(project => CanUseWindow(project));
                if (survivor == null)
                {
                    if (Projects.Count == 0)
                    {
                        ClearSideBySide();
                        Active = null;
                        Body = Rectangle.Empty;
                        Maximized = false;
                        normalBody = Rectangle.Empty;
                        Changed = true;
                        return true;
                    }
                    ReportFailure(operation, "state-unavailable",
                        "Windows could not place a remaining project after side-by-side mode ended. " +
                        "Restore a managed project from the taskbar, then retry.");
                    return false;
                }
            }

            return TryExitSideBySide(survivor, false, operation + "-capture", operation,
                "Windows could not capture the remaining paired project. Restore it from the " +
                "taskbar if its geometry needs repair.",
                "Side-by-side mode could not be replaced with a valid single-project layout.",
                null, null);
        }

        private bool TryExitSideBySide(Project next, bool focus, string captureOperation,
            string placementOperation, string captureFailure, string placementFailure,
            Project releasedProject, Func<bool> completeTransaction)
        {
            if (next == null || !Projects.Contains(next) || !CanUseWindow(next))
                return false;

            List<WindowSnapshot> previous;
            if (!TryCapture(Projects.Where(project => project == next || IsSplitMember(project) ||
                !Native.IsIconic(project.Window)), out previous, captureOperation, captureFailure))
                return false;

            Rectangle normal = normalBody.IsEmpty ? Body : normalBody;
            Rectangle candidate = Fit(Maximized ? Body : normal, Maximized);
            bool committed = TryPrepareNormal(next) && placeWindow(next.Window, candidate) &&
                WindowMatches(next, candidate);
            if (committed && focus)
            {
                if (focusWindow(next)) ClearFailure(Operation("focus", next));
                else committed = false;
            }
            if (committed)
            {
                foreach (Project project in Projects)
                {
                    if (project == next || project == releasedProject ||
                        Native.IsIconic(project.Window))
                        continue;
                    if (!Native.TryMinimize(project.Window))
                    {
                        committed = false;
                        break;
                    }
                }
            }

            bool completionFailed = false;
            if (committed && completeTransaction != null)
            {
                committed = completeTransaction();
                completionFailed = !committed;
            }
            if (!committed)
            {
                bool recovered = TryRestoreSideBySideTransaction(previous);
                if (!completionFailed)
                    ReportFailure(placementOperation, recovered ? "recovered" : "not-recovered",
                        placementFailure + " " + (recovered ?
                            "The side-by-side panes were restored; try again." :
                            "Restore each pane from the taskbar before trying again."));
                return false;
            }

            ClearSideBySide();
            Active = next;
            Body = candidate;
            if (!Maximized && normalBody.IsEmpty) normalBody = candidate;
            ClearFailure(captureOperation);
            ClearFailure(placementOperation);
            if (focus) SuppressForegroundFollow();
            Changed = true;
            return true;
        }

        private bool TryRestoreSideBySideTransaction(IEnumerable<WindowSnapshot> snapshots)
        {
            bool restored = TryRestore(snapshots);
            if (!IsSideBySide || !Projects.Contains(SideBySideLeft) ||
                !Projects.Contains(SideBySideRight))
                return restored;

            Rectangle left;
            Rectangle right;
            GetSideBySideBounds(Body, out left, out right);
            if (!WindowMatches(SideBySideLeft, left) &&
                (!TryPrepareNormal(SideBySideLeft) ||
                    !placeWindow(SideBySideLeft.Window, left) ||
                    !WindowMatches(SideBySideLeft, left)))
                return false;
            if (!WindowMatches(SideBySideRight, right) &&
                (!TryPrepareNormal(SideBySideRight) ||
                    !placeWindow(SideBySideRight.Window, right) ||
                    !WindowMatches(SideBySideRight, right)))
                return false;

            foreach (Project project in Projects)
                if (!IsSplitMember(project) && !Native.IsIconic(project.Window) &&
                    !Native.TryMinimize(project.Window))
                    return false;
            return SideBySidePlacementIsValid(SideBySideLeft, SideBySideRight, Body);
        }

        private bool TryCapture(IEnumerable<Project> projects, out List<WindowSnapshot> snapshots,
            string operation, string message)
        {
            snapshots = new List<WindowSnapshot>();
            var captured = new HashSet<Project>();
            foreach (Project project in projects)
            {
                if (project == null || captured.Contains(project)) continue;
                captured.Add(project);
                Native.Placement placement;
                if (!CanUseWindow(project) || !Native.TryCapture(project.Window, out placement))
                {
                    ReportFailure(operation, "state-unavailable", message);
                    return false;
                }
                snapshots.Add(new WindowSnapshot(project, placement, Native.Bounds(project.Window)));
            }
            ClearFailure(operation);
            return true;
        }

        private static bool TryRestore(IEnumerable<WindowSnapshot> snapshots)
        {
            bool restored = true;
            foreach (WindowSnapshot snapshot in snapshots)
            {
                if (!snapshot.Project.Alive || !Native.TryRestorePlacement(snapshot.Project.Window,
                    snapshot.Placement, snapshot.Bounds))
                    restored = false;
            }
            return restored;
        }

        private static bool CanFitSideBySide(Rectangle body)
        {
            return !body.IsEmpty && CanFitSideBySideWidth(body) &&
                CanFitSideBySideHeight(body);
        }

        private static bool CanFitSideBySideWidth(Rectangle body)
        {
            return body.Width >= MinimumPaneWidth * 2 &&
                body.Width - body.Width / 2 >= MinimumPaneWidth;
        }

        private static bool CanFitSideBySideHeight(Rectangle body)
        {
            return body.Height >= MinimumPaneHeight;
        }

        private static void GetSideBySideBounds(Rectangle body, out Rectangle left,
            out Rectangle right)
        {
            int leftWidth = body.Width / 2;
            left = new Rectangle(body.Left, body.Top, leftWidth, body.Height);
            right = Rectangle.FromLTRB(body.Left + leftWidth, body.Top,
                body.Right, body.Bottom);
        }

        private static bool SideBySidePlacementIsValid(Project leftProject, Project rightProject,
            Rectangle body)
        {
            if (!CanFitSideBySide(body)) return false;
            Rectangle left;
            Rectangle right;
            GetSideBySideBounds(body, out left, out right);
            return WindowMatches(leftProject, left) && WindowMatches(rightProject, right);
        }

        private static bool WindowMatches(Project project, Rectangle expected)
        {
            if (!CanUseWindow(project) || Native.IsIconic(project.Window) ||
                Native.IsZoomed(project.Window))
                return false;
            Rectangle actual = Native.Bounds(project.Window);
            return Math.Abs(actual.Left - expected.Left) <= 1 &&
                Math.Abs(actual.Top - expected.Top) <= 1 &&
                Math.Abs(actual.Right - expected.Right) <= 1 &&
                Math.Abs(actual.Bottom - expected.Bottom) <= 1;
        }

        private static bool CanUseWindow(Project project)
        {
            return project != null && project.Alive && !Native.IsHungAppWindow(project.Window);
        }

        private void ClearSideBySide()
        {
            SideBySideLeft = null;
            SideBySideRight = null;
            sideBySideNormalBody = Rectangle.Empty;
        }

        private sealed class WindowSnapshot
        {
            internal readonly Project Project;
            internal readonly Native.Placement Placement;
            internal readonly Rectangle Bounds;

            internal WindowSnapshot(Project project, Native.Placement placement, Rectangle bounds)
            {
                Project = project;
                Placement = placement;
                Bounds = bounds;
            }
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

