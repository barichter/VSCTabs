using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CodeWindowTabs
{
    internal sealed class TabStrip : Form
    {
        private readonly ProjectGroup group = new ProjectGroup();
        private readonly Func<List<IntPtr>> discover;
        private readonly Timer timer = new Timer();
        private readonly ToolStrip tabs = new ProjectTabs();
        private readonly Label grip = new Label();
        private readonly Button menuButton = new Button();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ToolTip tips = new ToolTip();
        private readonly ToolStripMenuItem maximize = new ToolStripMenuItem();
        private readonly ToolStripMenuItem release = new ToolStripMenuItem("Release selected window");
        private readonly Font tabFont = new Font("Segoe UI", 9F);
        private Point? dragStart, dragOffset;
        private bool dragging, closing;
        private bool stackWarningShown;
        private int ticks;

        internal TabStrip(Func<List<IntPtr>> discoverWindows)
        {
            discover = discoverWindows;
            group.Warning = ShowRuntimeWarning;
            group.Changed = true;
            Text = "Code Window Tabs";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(32, 33, 36);
            ForeColor = Color.WhiteSmoke;
            Font = tabFont;
            var work = Screen.PrimaryScreen.WorkingArea;
            Bounds = new Rectangle(work.Left + (work.Width - 500) / 2, work.Top + 50, 500, 36);

            grip.Dock = DockStyle.Left;
            grip.Text = "\u283f";
            grip.TextAlign = ContentAlignment.MiddleCenter;
            grip.ForeColor = Color.Silver;
            grip.Cursor = Cursors.SizeAll;
            grip.AccessibleName = "Move group";
            tips.SetToolTip(grip, "Drag to move the group. Double-click to maximize or restore.");
            grip.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                if (e.Clicks == 2)
                {
                    EndDrag();
                    group.ToggleMaximize();
                    PositionStrip();
                    FocusProject();
                    return;
                }
                dragStart = Cursor.Position;
                dragOffset = new Point(Cursor.Position.X - Left, Cursor.Position.Y - Top);
                grip.Capture = true;
            };
            grip.MouseMove += delegate
            {
                if (!dragStart.HasValue || !dragOffset.HasValue || !grip.Capture) return;
                var point = Cursor.Position;
                if (!dragging && Math.Abs(point.X - dragStart.Value.X) + Math.Abs(point.Y - dragStart.Value.Y) < 4) return;
                dragging = true;
                if (group.Active == null) Location = new Point(point.X - dragOffset.Value.X, point.Y - dragOffset.Value.Y);
                else { group.DragTo(point, dragOffset.Value); PositionStrip(); }
            };
            grip.MouseUp += delegate { EndDrag(); };
            grip.MouseCaptureChanged += delegate { if (!grip.Capture) EndDrag(); };

            tabs.Dock = DockStyle.Fill;
            tabs.AutoSize = false;
            tabs.GripStyle = ToolStripGripStyle.Hidden;
            tabs.LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow;
            tabs.BackColor = BackColor;
            tabs.Padding = Padding.Empty;
            tabs.Renderer = new TabRenderer();
            tabs.Font = tabFont;
            tabs.TabStop = true;
            menuButton.Text = "\u22ef";
            menuButton.AccessibleName = "Group menu";
            menuButton.Dock = DockStyle.Right;
            menuButton.FlatStyle = FlatStyle.Flat;
            menuButton.FlatAppearance.BorderSize = 0;
            menuButton.ForeColor = ForeColor;
            menuButton.BackColor = BackColor;
            menuButton.Click += delegate { menu.Show(menuButton, new Point(0, menuButton.Height)); };
            tips.SetToolTip(menuButton, "Group menu");
            Controls.Add(tabs);
            Controls.Add(menuButton);
            Controls.Add(grip);

            maximize.Click += delegate { group.ToggleMaximize(); PositionStrip(); FocusProject(); };
            release.Click += delegate
            {
                if (group.Active != null) group.Release(group.Active);
                UpdateGroup(true);
            };
            menu.Items.Add(maximize);
            menu.Items.Add(release);
            menu.Items.Add("Include released windows again", null, delegate { group.AllowReleased(); UpdateGroup(true); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Code Window Tabs " + Application.ProductVersion) { Enabled = false });
            menu.Items.Add("Exit and release all windows", null, delegate { Close(); });
            menu.Opening += delegate
            {
                maximize.Text = group.Maximized ? "Restore group size" : "Maximize group";
                maximize.Enabled = release.Enabled = group.Active != null;
            };

            tray.Icon = SystemIcons.Application;
            tray.Text = Text + " " + Application.ProductVersion;
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { if (group.Active == null) Show(); else group.Select(group.Active, false, true); PositionStrip(); };
            tray.Visible = true;
            timer.Interval = 100;
            timer.Tick += delegate { UpdateGroup(++ticks % 10 == 0); };
            Shown += delegate { BeginInvoke(new Action(delegate { UpdateGroup(true); timer.Start(); })); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        private void EndDrag()
        {
            bool hadPointer = dragStart.HasValue;
            dragStart = dragOffset = null;
            dragging = false;
            if (grip.Capture) grip.Capture = false;
            if (hadPointer && Native.GetForegroundWindow() == Handle) FocusProject();
        }

        private void UpdateGroup(bool scan)
        {
            if (closing || menu.Visible || tabs.OverflowButton.DropDown.Visible || dragging) return;
            if (scan || group.Active != null && !group.Active.Alive) group.Scan(discover());
            else group.FollowForeground();
            group.Observe();
            if (group.Changed) RebuildTabs();
            PositionStrip();
        }

        private void FocusProject()
        {
            group.FocusActive();
        }

        private void ShowRuntimeWarning(string message)
        {
            if (closing || !tray.Visible) return;
            tray.ShowBalloonTip(6000, "Code Window Tabs needs attention", message, ToolTipIcon.Warning);
        }

        private void RebuildTabs()
        {
            tabs.SuspendLayout();
            try
            {
                while (tabs.Items.Count > 0) tabs.Items[0].Dispose();
                if (group.Projects.Count == 0)
                    tabs.Items.Add(new ToolStripLabel("Open a VS Code window to start") { ForeColor = ForeColor });
                foreach (var entry in group.Projects)
                {
                    var project = entry;
                    string label = Project.Label(project.Title);
                    var tab = new ToolStripButton(label.Length > 40 ? label.Substring(0, 37) + "..." : label);
                    tab.AccessibleName = label;
                    tab.AutoToolTip = false;
                    tab.ToolTipText = project.Title;
                    tab.DisplayStyle = ToolStripItemDisplayStyle.Text;
                    tab.ForeColor = Color.WhiteSmoke;
                    tab.Checked = project == group.Active;
                    tab.Margin = new Padding(1, 2, 1, 1);
                    tab.Padding = new Padding(8, 0, 8, 0);
                    tab.Click += delegate
                    {
                        group.Select(project, false, true);
                        // Wait for ToolStrip to finish dispatching this click before replacing its items.
                        BeginInvoke(new Action(delegate
                        {
                            if (group.Active == project && Native.GetForegroundWindow() == Handle)
                                FocusProject();
                            UpdateGroup(false);
                        }));
                    };
                    tabs.Items.Add(tab);
                }
                group.Changed = false;
            }
            finally { tabs.ResumeLayout(); }
        }

        private void PositionStrip()
        {
            var active = group.Active;
            int h = group.StripHeight;
            grip.Width = h;
            menuButton.Width = h + 4;
            if (active == null)
            {
                if (Width != 500) Width = 500;
                if (!Visible) Show();
                return;
            }
            if (!active.Alive || Native.IsIconic(active.Window))
            {
                if (Visible) Hide();
                return;
            }
            var body = group.Body;
            var desired = new Rectangle(body.X, body.Y - h, body.Width, h);
            if (Bounds != desired) Bounds = desired;
            if (!Visible) Show();
            if (!grip.Capture && Native.GetForegroundWindow() != Handle)
            {
                if (Native.StackStrip(Handle, active.Window)) stackWarningShown = false;
                else if (!stackWarningShown)
                {
                    stackWarningShown = true;
                    ShowRuntimeWarning("Windows could not keep the tab strip aligned above \"" +
                        Project.Label(active.Title) + "\". Move that window slightly to retry.");
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            closing = true;
            timer.Stop();
            tray.Visible = false;
            var failures = group.ReleaseAll();
            base.OnFormClosing(e);
            if (!e.Cancel && e.CloseReason == CloseReason.UserClosing && failures.Count > 0)
            {
                string names = string.Join(", ", failures.Take(3).Select(p => Project.Label(p.Title)).ToArray());
                if (failures.Count > 3) names += ", and others";
                MessageBox.Show(this,
                    "Code Window Tabs could not confirm restoration of " + failures.Count +
                    (failures.Count == 1 ? " surviving window" : " surviving windows") +
                    " (" + names + "). The utility is exiting. Restore each window from the taskbar; " +
                    "use Alt+Space, Move or Restore if its geometry is wrong.",
                    "Some VS Code windows need attention", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                tray.Dispose();
                menu.Dispose();
                tips.Dispose();
            }
            base.Dispose(disposing);
            if (disposing) tabFont.Dispose();
        }

        private sealed class ProjectTabs : ToolStrip
        {
            protected override void WndProc(ref Message message)
            {
                // Activate the strip and deliver the first click even while the editor has focus.
                if (message.Msg == 0x21) // WM_MOUSEACTIVATE
                {
                    message.Result = (IntPtr)1; // MA_ACTIVATE
                    return;
                }
                base.WndProc(ref message);
            }
        }

        private sealed class TabRenderer : ToolStripSystemRenderer
        {
            protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
            {
                var button = (ToolStripButton)e.Item;
                Color color = button.Checked ? Color.FromArgb(52, 58, 70) :
                    button.Selected ? Color.FromArgb(67, 69, 76) : Color.FromArgb(40, 41, 45);
                var area = new Rectangle(Point.Empty, button.Size);
                using (var brush = new SolidBrush(color)) e.Graphics.FillRectangle(brush, area);
                if (button.Checked)
                    using (var accent = new SolidBrush(Color.FromArgb(95, 179, 255)))
                        e.Graphics.FillRectangle(accent, 0, area.Height - 3, area.Width, 3);
            }
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        }
    }
}

