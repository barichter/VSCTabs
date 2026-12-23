using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security;
using System.Windows.Forms;

namespace VSCTabs
{
    internal struct TabStripLayout
    {
        internal readonly uint Dpi;
        internal readonly int StripWidth;
        internal readonly int StripHeight;
        internal readonly int MenuButtonExtraWidth;
        internal readonly int ProjectHorizontalPadding;
        internal readonly int NewWindowHorizontalPadding;
        internal readonly int DragThreshold;

        private TabStripLayout(uint dpi)
        {
            Dpi = Math.Max(96u, dpi);
            StripWidth = Scale(500, Dpi);
            StripHeight = ProjectGroup.StripHeightForDpi(Dpi);
            MenuButtonExtraWidth = Scale(4, Dpi);
            ProjectHorizontalPadding = Scale(8, Dpi);
            NewWindowHorizontalPadding = Scale(9, Dpi);
            DragThreshold = Scale(4, Dpi);
        }

        internal static TabStripLayout ForDpi(uint dpi)
        {
            return new TabStripLayout(dpi);
        }

        internal Padding ProjectMargin
        {
            get
            {
                return new Padding(Scale(1, Dpi), Scale(2, Dpi),
                    Scale(1, Dpi), Scale(1, Dpi));
            }
        }

        internal Padding NewWindowMargin
        {
            get { return ProjectMargin; }
        }

        private static int Scale(int value, uint dpi)
        {
            return (int)Math.Round(value * dpi / 96.0);
        }
    }

    internal sealed class TabStrip : Form
    {
        private readonly ProjectGroup group;
        private readonly Func<List<IntPtr>> discover;
        private readonly VsCodeLauncher launcher;
        private readonly StartupRegistration startupRegistration;
        private readonly ITraySettingsStore traySettingsStore;
        private readonly Action<Form> showHelp;
        private readonly Action<string> warningObserver;
        private readonly Func<string, string, bool> confirmStartup;
        private readonly System.Threading.SynchronizationContext commandSynchronizationContext;
        private readonly int commandThreadId;
        private readonly Timer timer = new Timer();
        private readonly ToolStrip tabs = new ProjectTabs();
        private readonly Label grip = new Label();
        private readonly Button menuButton = new Button();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly ContextMenuStrip trayMenu = new ContextMenuStrip();
        private readonly ContextMenuStrip tabMenu = new ContextMenuStrip();
        private readonly ContextMenuStrip launchMenu = new ContextMenuStrip();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ToolTip tips = new ToolTip();
        private readonly ToolStripMenuItem maximize = new ToolStripMenuItem();
        private readonly ToolStripMenuItem release = new ToolStripMenuItem("Release selected window");
        private readonly ToolStripMenuItem releaseTab = new ToolStripMenuItem("Release this window");
        private readonly ToolStripMenuItem releaseAll =
            new ToolStripMenuItem("Release all windows");
        private readonly ToolStripMenuItem trayShow =
            new ToolStripMenuItem("Show tab strip");
        private readonly ToolStripMenuItem trayHide =
            new ToolStripMenuItem("Hide tab strip");
        private readonly ToolStripMenuItem trayStart =
            new ToolStripMenuItem("Start with Windows (in tray)");
        private readonly ToolStripMenuItem trayRemoveStartup =
            new ToolStripMenuItem("Remove stale Windows startup entry");
        private readonly ToolStripMenuItem groupStart =
            new ToolStripMenuItem("Start with Windows");
        private readonly ToolStripMenuItem groupRemoveStartup =
            new ToolStripMenuItem("Remove stale Windows startup entry");
        private readonly ToolStripMenuItem trayHelp =
            new ToolStripMenuItem("Help");
        private readonly ToolStripMenuItem trayExit =
            new ToolStripMenuItem("Exit and release all windows");
        private readonly ToolStripMenuItem settingsMenu =
            new ToolStripMenuItem("Settings");
        private readonly ToolStripMenuItem trayIconSetting =
            new ToolStripMenuItem("Show tray icon");
        private Font tabFont = new Font("Segoe UI", 9F);
        private readonly DragGesture groupDrag = new DragGesture(4);
        private readonly DragGesture tabDrag = new DragGesture(4);
        private Icon trayIcon;
        private Control dragCapture;
        private HelpDialog helpDialog;
        private Native.WindowLocationMonitor locationMonitor;
        private Project tabDragProject;
        private int tabDragFinalIndex = -1;
        private int tabDropMarkerX = -1;
        private bool locationUpdatePending;
        private bool launchMenuActionInProgress;
        private bool launchMenuClosePending;
        private bool launchHandoffStarted;
        private bool stripHiddenByUser;
        private bool suppressGroupMenuFocusRestore;
        private bool suppressNextTabClick;
        private bool closing;
        private bool resourcesDisposed;
        private bool stackWarningShown;
        private bool trayIconEnabled;
        private bool dpiRefreshPending;
        private bool groupDragFinalizing;
        private string pendingWarning;
        private StartupRegistrationState startupState = StartupRegistrationState.Missing;
        private StartupRegistrationState? reportedStartupState;
        private string reportedStartupPolicyError;
        private Point groupDragPoint;
        private ProjectGroup.DragState? groupDragState;
        private uint appliedDpi;
        private int groupDragGeneration;
        private int locationUpdateVersion;
        private int ticks;

        internal TabStrip(Func<List<IntPtr>> discoverWindows, VsCodeLauncher vsCodeLauncher)
            : this(discoverWindows, vsCodeLauncher, null,
                new StartupRegistration(new CurrentUserStartupRegistrationStore(),
                    Application.ExecutablePath), new CurrentUserTraySettingsStore(), null, false) { }

        internal TabStrip(Func<List<IntPtr>> discoverWindows, VsCodeLauncher vsCodeLauncher,
            ProjectGroup projectGroup)
            : this(discoverWindows, vsCodeLauncher, null,
                new StartupRegistration(new CurrentUserStartupRegistrationStore(),
                    Application.ExecutablePath), new CurrentUserTraySettingsStore(), null,
                false, projectGroup) { }

        internal TabStrip(Func<List<IntPtr>> discoverWindows, VsCodeLauncher vsCodeLauncher,
            Action<Form> helpDialog)
            : this(discoverWindows, vsCodeLauncher, helpDialog,
                new StartupRegistration(new CurrentUserStartupRegistrationStore(),
                    Application.ExecutablePath), new CurrentUserTraySettingsStore(), null, false) { }

        internal TabStrip(Func<List<IntPtr>> discoverWindows, VsCodeLauncher vsCodeLauncher,
            Action<Form> helpDialog, StartupRegistration startup, ITraySettingsStore traySettings,
            Action<string> reportWarning, bool startInTray)
            : this(discoverWindows, vsCodeLauncher, helpDialog, startup, traySettings,
                reportWarning, startInTray, new ProjectGroup()) { }

        internal TabStrip(Func<List<IntPtr>> discoverWindows, VsCodeLauncher vsCodeLauncher,
            Action<Form> helpDialog, StartupRegistration startup, ITraySettingsStore traySettings,
            Action<string> reportWarning, bool startInTray, Func<string, string, bool> confirm)
            : this(discoverWindows, vsCodeLauncher, helpDialog, startup, traySettings,
                reportWarning, startInTray, new ProjectGroup(), confirm) { }

        private TabStrip(Func<List<IntPtr>> discoverWindows, VsCodeLauncher vsCodeLauncher,
            Action<Form> helpDialog, StartupRegistration startup, ITraySettingsStore traySettings,
            Action<string> reportWarning, bool startInTray, ProjectGroup projectGroup)
            : this(discoverWindows, vsCodeLauncher, helpDialog, startup, traySettings,
                reportWarning, startInTray, projectGroup, null) { }

        private TabStrip(Func<List<IntPtr>> discoverWindows, VsCodeLauncher vsCodeLauncher,
            Action<Form> helpDialog, StartupRegistration startup, ITraySettingsStore traySettings,
            Action<string> reportWarning, bool startInTray, ProjectGroup projectGroup,
            Func<string, string, bool> confirm)
        {
            if (vsCodeLauncher == null) throw new ArgumentNullException("vsCodeLauncher");
            if (startup == null) throw new ArgumentNullException("startup");
            if (traySettings == null) throw new ArgumentNullException("traySettings");
            if (projectGroup == null) throw new ArgumentNullException("projectGroup");
            System.Threading.SynchronizationContext synchronizationContext =
                System.Threading.SynchronizationContext.Current;
            if (synchronizationContext == null)
            {
                synchronizationContext = new WindowsFormsSynchronizationContext();
                System.Threading.SynchronizationContext
                    .SetSynchronizationContext(synchronizationContext);
            }
            commandSynchronizationContext = synchronizationContext;
            commandThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId;
            discover = discoverWindows;
            launcher = vsCodeLauncher;
            group = projectGroup;
            showHelp = helpDialog;
            startupRegistration = startup;
            traySettingsStore = traySettings;
            warningObserver = reportWarning;
            confirmStartup = confirm ?? delegate(string message, string title)
            {
                return MessageBox.Show(this, message, title, MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning) == DialogResult.Yes;
            };
            string traySettingError;
            if (!traySettingsStore.TryRead(out trayIconEnabled, out traySettingError))
            {
                trayIconEnabled = false;
                pendingWarning = traySettingError;
            }
            stripHiddenByUser = TrayStartupState.StartsHidden(startInTray, trayIconEnabled);
            launcher.Warning = ShowRuntimeWarning;
            group.Warning = ShowRuntimeWarning;
            group.Changed = true;
            Text = "VSCTabs";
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
                if (e.Button == MouseButtons.Left && e.Clicks == 2)
                {
                    EndGroupDrag(false);
                    group.ToggleMaximize();
                    PositionStrip();
                    FocusProject();
                    return;
                }
                BeginGroupDrag(grip, e, true);
            };
            grip.MouseMove += delegate { MoveGroupDrag(); };
            grip.MouseUp += delegate { EndGroupDrag(true); };
            grip.MouseCaptureChanged += delegate { CancelLostCapture(grip); };

            tabs.Dock = DockStyle.Fill;
            tabs.AutoSize = false;
            tabs.GripStyle = ToolStripGripStyle.Hidden;
            tabs.LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow;
            tabs.BackColor = BackColor;
            tabs.Padding = Padding.Empty;
            tabs.Renderer = new TabRenderer();
            tabs.Font = tabFont;
            tabs.TabStop = true;
            var projectTabs = (ProjectTabs)tabs;
            projectTabs.RawMouseMove = RouteStripMouseMove;
            projectTabs.RawLeftButtonUp = RouteStripLeftButtonUp;
            projectTabs.RawLeftButtonUpCompleted = CompleteStripLeftButtonUp;
            tabs.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                BeginGroupDrag(tabs, e, IsBlankStrip(e.Location));
            };
            tabs.MouseCaptureChanged += delegate
            {
                CancelLostCapture(tabs);
                if (!tabs.Capture) CancelTabDrag();
            };
            tabs.Paint += delegate(object sender, PaintEventArgs e)
            {
                if (tabDropMarkerX < 0) return;
                using (var pen = new Pen(Color.FromArgb(95, 179, 255), 2))
                    e.Graphics.DrawLine(pen, tabDropMarkerX, 3,
                        tabDropMarkerX, tabs.ClientSize.Height - 3);
            };
            menuButton.Text = "\u22ef";
            menuButton.AccessibleName = "Group menu";
            menuButton.Dock = DockStyle.Right;
            menuButton.FlatStyle = FlatStyle.Flat;
            menuButton.FlatAppearance.BorderSize = 0;
            menuButton.Margin = Padding.Empty;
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
            settingsMenu.AccessibleName = settingsMenu.Text;
            trayIconSetting.AccessibleName = trayIconSetting.Text;
            trayIconSetting.ToolTipText =
                "Keep VSCTabs available in the Windows notification area.";
            trayIconSetting.Click += delegate { ToggleTrayIconPreference(); };
            settingsMenu.DropDownItems.Add(trayIconSetting);
            menu.Items.Add(settingsMenu);
            groupStart.Name = "startWithWindows";
            groupStart.AccessibleName = groupStart.Text;
            groupStart.ToolTipText = "Launch VSCTabs at your next Windows sign-in, after sign-out or reboot.";
            groupStart.Click += delegate { ToggleStartupRegistration(); };
            groupRemoveStartup.Name = "removeWindowsStartup";
            groupRemoveStartup.AccessibleName = groupRemoveStartup.Text;
            groupRemoveStartup.Available = false;
            groupRemoveStartup.Click += delegate { RemoveStartupRegistration(); };
            menu.Items.Add(groupStart);
            menu.Items.Add(groupRemoveStartup);
            menu.Items.Add(new ToolStripSeparator());
            menu.ShowItemToolTips = true;
            var help = new ToolStripMenuItem("Help - user guide and troubleshooting");
            help.ToolTipText = "Open the built-in VSCTabs end-user guide.";
            help.Click += delegate
            {
                suppressGroupMenuFocusRestore = true;
                OpenHelp();
            };
            menu.Items.Add(help);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("VSCTabs " + Application.ProductVersion) { Enabled = false });
            releaseAll.AccessibleName = releaseAll.Text;
            releaseAll.Click += delegate { ReleaseAllWindows(); };
            menu.Items.Add(releaseAll);
            menu.Opening += delegate
            {
                maximize.Text = group.Maximized ? "Restore group size" : "Maximize group";
                maximize.Enabled = release.Enabled = group.Active != null;
                RefreshTrayIconPreference();
                UpdateTrayVisibilityCommands();
                RefreshStartupStateWithWarnings(false);
            };
            menu.Closed += delegate
            {
                if (suppressGroupMenuFocusRestore)
                    suppressGroupMenuFocusRestore = false;
                else
                    RestoreProjectFocusIfOwned();
            };
            launchMenu.Closed += delegate
            {
                launchMenuClosePending = true;
                DeferLaunchMenuCompletion();
            };
            tabs.OverflowButton.DropDown.Closed += delegate { RestoreProjectFocusIfOwned(); };
            releaseTab.Click += delegate
            {
                Project project = releaseTab.Tag as Project;
                if (project != null && group.Projects.Contains(project)) group.Release(project);
                releaseTab.Tag = null;
                tabMenu.Close();
            };
            tabMenu.Items.Add(releaseTab);
            tabMenu.Closed += delegate
            {
                if (tabs.OverflowButton.DropDown.Visible)
                    tabs.OverflowButton.DropDown.Close();
                BeginInvoke(new Action(delegate { UpdateGroup(false); }));
                RestoreProjectFocusIfOwned();
            };

            trayMenu.AccessibleName = "VSCTabs tray menu";
            trayShow.AccessibleName = trayShow.Text;
            trayShow.ToolTipText = "Show the tab strip and restore keyboard access.";
            trayShow.Click += delegate { ShowTabStrip(); };
            trayHide.AccessibleName = trayHide.Text;
            trayHide.ToolTipText = "Keep the strip hidden without releasing managed windows.";
            trayHide.Click += delegate { HideTabStrip(); };
            trayStart.AccessibleName = trayStart.Text;
            trayStart.ToolTipText = "Start VSCTabs for the current Windows user.";
            trayStart.Click += delegate { ToggleStartupRegistration(); };
            trayRemoveStartup.AccessibleName = trayRemoveStartup.Text;
            trayRemoveStartup.ToolTipText =
                "Delete the existing VSCTabs Run entry without replacing it.";
            trayRemoveStartup.Available = false;
            trayRemoveStartup.Click += delegate { RemoveStartupRegistration(); };
            trayHelp.AccessibleName = trayHelp.Text;
            trayHelp.ToolTipText = "Open the built-in VSCTabs end-user guide.";
            trayHelp.Click += delegate { OpenHelp(); };
            trayExit.AccessibleName = trayExit.Text;
            trayExit.ToolTipText = "Exit VSCTabs and restore managed windows.";
            trayExit.Click += delegate { Close(); };
            trayMenu.Items.Add(trayShow);
            trayMenu.Items.Add(trayHide);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(trayStart);
            trayMenu.Items.Add(trayRemoveStartup);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(trayHelp);
            trayMenu.Items.Add(new ToolStripSeparator());
            var trayVersion =
                new ToolStripMenuItem("VSCTabs " + Application.ProductVersion) { Enabled = false };
            trayVersion.AccessibleName = trayVersion.Text;
            trayMenu.Items.Add(trayVersion);
            trayMenu.Items.Add(trayExit);
            trayMenu.Opening += delegate { UpdateTrayMenuState(); };
            UpdateTrayVisibilityCommands();

            trayIcon = LoadApplicationIcon();
            tray.Icon = trayIcon ?? SystemIcons.Application;
            tray.Text = Text + " " + Application.ProductVersion;
            tray.ContextMenuStrip = trayMenu;
            tray.DoubleClick += delegate { ShowTabStrip(); };
            ApplyTrayIconState(trayIconEnabled);
            timer.Interval = 100;
            timer.Tick += delegate { UpdateGroup(++ticks % 10 == 0); };
            timer.Start();
            Shown += delegate
            {
                BeginInvoke(new Action(delegate
                {
                    UpdateGroup(true);
                    ShowPendingWarning();
                }));
            };
            locationMonitor = new Native.WindowLocationMonitor(WindowLocationChanged);
            UpgradeLegacyStartupVerifier(!startInTray);
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        internal bool StartsInTray { get { return stripHiddenByUser && trayIconEnabled; } }

        internal void ReceiveSingleInstanceCommand(SingleInstanceCommand command)
        {
            if (System.Threading.Thread.CurrentThread.ManagedThreadId != commandThreadId)
            {
                try
                {
                    commandSynchronizationContext.Post(delegate(object state)
                    {
                        ReceiveSingleInstanceCommand(command);
                    }, null);
                }
                catch (InvalidOperationException)
                {
                }
                return;
            }
            if (closing || IsDisposed) return;
            SingleInstanceCommandPath.Dispatch(command, ShowTabStrip);
        }

        protected override void WndProc(ref Message message)
        {
            const int wmDpiChanged = 0x02e0;
            const int wmDpiChangedAfterParent = 0x02e3;
            base.WndProc(ref message);
            if (message.Msg != wmDpiChanged && message.Msg != wmDpiChangedAfterParent) return;
            if (closing || !IsHandleCreated || dpiRefreshPending) return;
            dpiRefreshPending = true;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    dpiRefreshPending = false;
                    if (!closing)
                    {
                        ApplyStripLayout(GetLayoutDpi(), true);
                        PositionStrip();
                    }
                }));
            }
            catch (InvalidOperationException)
            {
                dpiRefreshPending = false;
            }
        }

        private Icon LoadApplicationIcon()
        {
            try
            {
                return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch (ArgumentException)
            {
            }
            catch (IOException)
            {
            }
            catch (SecurityException)
            {
            }
            return null;
        }

        private void ShowTabStrip()
        {
            UpgradeLegacyStartupVerifier(true);
            stripHiddenByUser = false;
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show();
            Project active = group.Active;
            if (active != null) group.Select(active, false, true);
            PositionStrip();
            if (IsHandleCreated)
            {
                Activate();
                BringToFront();
                menuButton.Focus();
            }
            UpdateTrayVisibilityCommands();
        }

        private void HideTabStrip()
        {
            if (!trayIconEnabled) return;
            stripHiddenByUser = true;
            Hide();
            UpdateTrayVisibilityCommands();
        }

        private void ReleaseAllWindows()
        {
            Project active = group.Active;
            foreach (Project project in group.Projects.ToArray())
                if (project != active) group.Release(project);
            if (active != null) group.Release(active);
            RebuildTabs();
            HideTabStrip();
        }

        private void UpdateTrayVisibilityCommands()
        {
            bool stripVisible = !stripHiddenByUser;
            trayShow.Checked = stripVisible;
            trayHide.Checked = !stripVisible;
            trayShow.Enabled = trayIconEnabled && !stripVisible;
            trayHide.Enabled = trayIconEnabled && stripVisible;
            releaseAll.Enabled = tray.Visible;
            releaseAll.ToolTipText = tray.Visible
                ? "Restore all managed windows and hide the strip without exiting."
                : "Enable Show tray icon in Settings before releasing all windows.";
        }

        private void RefreshTrayIconPreference()
        {
            bool enabled;
            string error;
            if (!traySettingsStore.TryRead(out enabled, out error))
            {
                trayIconSetting.Enabled = false;
                trayIconSetting.ToolTipText = error;
                ShowRuntimeWarning(error);
                return;
            }
            ApplyTrayIconState(enabled);
        }

        private void ToggleTrayIconPreference()
        {
            bool desired = !trayIconSetting.Checked;
            string error;
            if (!traySettingsStore.TryWrite(desired, out error))
            {
                RefreshTrayIconPreference();
                ShowRuntimeWarning(String.IsNullOrEmpty(error)
                    ? "VSCTabs could not save the tray setting."
                    : error);
                return;
            }
            ApplyTrayIconState(desired);
            if (!desired && stripHiddenByUser) ShowTabStrip();
        }

        private void ApplyTrayIconState(bool enabled)
        {
            trayIconEnabled = enabled;
            trayIconSetting.Checked = enabled;
            trayIconSetting.Enabled = true;
            trayIconSetting.ToolTipText = enabled
                ? "VSCTabs appears in the notification area and can hide the tab strip."
                : "VSCTabs stays on the tab strip and does not reserve a tray icon.";
            tray.Visible = enabled;
            if (!enabled && stripHiddenByUser) stripHiddenByUser = false;
            UpdateTrayVisibilityCommands();
        }

        private void UpdateTrayMenuState()
        {
            UpdateTrayVisibilityCommands();
            RefreshStartupState();
        }

        private void RefreshStartupState()
        {
            RefreshStartupStateWithWarnings(true);
        }

        private void UpgradeLegacyStartupVerifier(bool manualOpen)
        {
            bool upgraded;
            string error;
            if (!startupRegistration.TryUpgradeLegacyVerifiedCommand(manualOpen,
                out upgraded, out error))
            {
                if (!String.IsNullOrEmpty(error)) ShowRuntimeWarning(error);
                return;
            }
            if (upgraded)
            {
                startupState = StartupRegistrationState.Current;
                trayStart.Checked = groupStart.Checked = true;
            }
        }

        private void RefreshStartupStateWithWarnings(bool warn)
        {
            StartupRegistrationState state;
            string error;
            if (!startupRegistration.TryGetState(out state, out error))
            {
                if (state == StartupRegistrationState.Unverified)
                    ApplyStartupStateWithWarnings(state, false);
                else
                    MarkStartupStateUnavailable();
                if (warn) ShowRuntimeWarning(error);
                return;
            }
            ApplyStartupStateWithWarnings(state, warn);
        }

        private void ToggleStartupRegistration()
        {
            bool desired = startupState != StartupRegistrationState.Current;
            StartupRegistrationState state;
            string error;
            bool success;
            if (desired && startupRegistration.GetExecutableTrustError() != null)
            {
                string hash;
                if (!startupRegistration.TryGetStartupIdentity(out hash, out error))
                {
                    ShowStartupUpdateFailure("Start with Windows is unavailable. " +
                        startupRegistration.GetExecutableTrustError() + " " + error);
                    return;
                }
                if (!confirmStartup("This VSCTabs copy is unsigned or is in a writable location. " +
                    "VSCTabs can verify this exact executable every time Windows starts. " +
                    "If it changes, VSCTabs will not launch it. Enable startup for this copy?",
                    "Approve VSCTabs startup"))
                    return;
                success = startupRegistration.TrySetVerifiedState(true, hash, out state, out error);
            }
            else
                success = startupRegistration.TrySetState(desired, out state, out error);
            if (success)
            {
                ApplyStartupState(state);
                return;
            }
            ShowStartupUpdateFailure(error);
        }

        private void RemoveStartupRegistration()
        {
            StartupRegistrationState state;
            string error;
            if (startupRegistration.TryRemove(out state, out error))
            {
                ApplyStartupState(state);
                return;
            }
            ShowStartupUpdateFailure(error);
        }

        private void ShowStartupUpdateFailure(string error)
        {
            StartupRegistrationState actual;
            string readError;
            if (startupRegistration.TryGetState(out actual, out readError))
            {
                ApplyStartupStateWithWarnings(actual, false);
            }
            else
            {
                if (actual == StartupRegistrationState.Unverified)
                    ApplyStartupStateWithWarnings(actual, false);
                else
                    MarkStartupStateUnavailable();
                if (!String.IsNullOrEmpty(readError))
                    error = (String.IsNullOrEmpty(error) ? String.Empty : error + " ") +
                        readError;
            }
            ShowRuntimeWarning(String.IsNullOrEmpty(error)
                ? "VSCTabs could not update the startup setting."
                : error);
        }

        private void ApplyStartupState(StartupRegistrationState state)
        {
            ApplyStartupStateWithWarnings(state, true);
        }

        private void ApplyStartupStateWithWarnings(StartupRegistrationState state, bool warn)
        {
            startupState = state;
            trayStart.Checked = state == StartupRegistrationState.Current;
            trayStart.Enabled = true;
            trayStart.Text = state == StartupRegistrationState.Stale
                ? "Start with Windows (in tray) — stale entry"
                : state == StartupRegistrationState.Invalid
                    ? "Start with Windows (in tray) — invalid entry"
                    : state == StartupRegistrationState.Unsafe
                        ? "Start with Windows (in tray) — unsafe entry"
                        : state == StartupRegistrationState.Unverified
                            ? "Start with Windows (in tray) — verification unavailable"
                            : "Start with Windows (in tray)";
            trayStart.AccessibleName = trayStart.Text;
            trayRemoveStartup.Available = state == StartupRegistrationState.Stale ||
                state == StartupRegistrationState.Invalid ||
                state == StartupRegistrationState.Unsafe ||
                state == StartupRegistrationState.Unverified;
            trayRemoveStartup.Text = state == StartupRegistrationState.Invalid
                ? "Remove invalid Windows startup entry"
                : state == StartupRegistrationState.Unsafe
                    ? "Remove unsafe Windows startup entry"
                    : state == StartupRegistrationState.Unverified
                        ? "Remove unverified Windows startup entry"
                        : "Remove stale Windows startup entry";
            trayRemoveStartup.AccessibleName = trayRemoveStartup.Text;
            trayRemoveStartup.Enabled = true;
            groupStart.Checked = trayStart.Checked;
            groupStart.Enabled = true;
            groupStart.Text = state == StartupRegistrationState.Stale
                ? "Start with Windows — stale entry"
                : state == StartupRegistrationState.Invalid
                    ? "Start with Windows — invalid entry"
                    : state == StartupRegistrationState.Unsafe
                        ? "Start with Windows — unsafe entry"
                        : state == StartupRegistrationState.Unverified
                            ? "Start with Windows — verification unavailable"
                            : "Start with Windows";
            groupStart.AccessibleName = groupStart.Text;
            groupRemoveStartup.Available = trayRemoveStartup.Available;
            groupRemoveStartup.Text = trayRemoveStartup.Text;
            groupRemoveStartup.AccessibleName = groupRemoveStartup.Text;
            groupRemoveStartup.ToolTipText = trayRemoveStartup.ToolTipText;
            groupRemoveStartup.Enabled = true;

            if (state == StartupRegistrationState.Current)
            {
                trayStart.ToolTipText =
                    "VSCTabs starts with Windows for the current user and opens in the tray.";
                groupStart.ToolTipText =
                    "VSCTabs launches at your next Windows sign-in, after sign-out or reboot.";
            }
            else if (state == StartupRegistrationState.Stale)
            {
                trayStart.ToolTipText =
                    "An existing VSCTabs Run entry is stale. Select this item to replace " +
                    "it, or use Remove stale Windows startup entry.";
                groupStart.ToolTipText = trayStart.ToolTipText;
            }
            else if (state == StartupRegistrationState.Invalid)
            {
                trayStart.ToolTipText =
                    "An existing VSCTabs Run entry is not a readable command. Select this " +
                    "item to replace it, or remove the invalid entry.";
                groupStart.ToolTipText = trayStart.ToolTipText;
            }
            else if (state == StartupRegistrationState.Unsafe)
            {
                trayStart.ToolTipText =
                    "The existing command matches VSCTabs, but this executable is not " +
                    "trusted for automatic startup. Remove the entry.";
                groupStart.ToolTipText = trayStart.ToolTipText;
            }
            else if (state == StartupRegistrationState.Unverified)
            {
                trayStart.ToolTipText =
                    "VSCTabs could not verify the existing startup command. Reopen this menu " +
                    "to retry, or remove the entry.";
                groupStart.ToolTipText = trayStart.ToolTipText;
            }
            else
            {
                trayStart.ToolTipText =
                    "VSCTabs does not start automatically for the current Windows user.";
                groupStart.ToolTipText =
                    "Launch VSCTabs at your next Windows sign-in, after sign-out or reboot.";
            }

            if (state == StartupRegistrationState.Stale ||
                state == StartupRegistrationState.Invalid ||
                state == StartupRegistrationState.Unsafe)
            {
                if (warn && reportedStartupState != state)
                {
                    reportedStartupState = state;
                    ShowRuntimeWarning(state == StartupRegistrationState.Stale
                        ? "Windows has a stale VSCTabs startup command. Windows may still " +
                            "run that command. Choose Remove stale Windows startup entry to " +
                            "delete it safely, or enable Start with Windows to replace it."
                        : state == StartupRegistrationState.Invalid
                            ? "The VSCTabs Windows startup entry is not a valid text command. " +
                            "Choose Remove invalid Windows startup entry to delete it safely, " +
                            "or enable Start with Windows to replace it."
                            : "The VSCTabs startup command matches this executable, but it is " +
                            "not safe for automatic startup. Remove the unsafe entry.");
                }
            }
            else
            {
                reportedStartupState = null;
            }

            if (state == StartupRegistrationState.Unverified) return;
            string policyError = startupRegistration.GetExecutableTrustError();
            if (policyError != null)
            {
                string hash, identityError;
                bool canApprove = startupRegistration.TryGetStartupIdentity(out hash, out identityError);
                trayStart.Enabled = canApprove;
                trayStart.ToolTipText = canApprove
                    ? state == StartupRegistrationState.Current
                        ? "VSCTabs verifies this approved copy before launching at Windows sign-in."
                        : "Approve this exact copy for startup. VSCTabs verifies it before launching."
                    : "Automatic startup is unavailable. " + policyError +
                        " Use a signed VSCTabs build in a protected local installation.";
                groupStart.ToolTipText = trayStart.ToolTipText;
                if (state == StartupRegistrationState.Missing && !canApprove)
                {
                    groupStart.Text = "Start with Windows — unavailable";
                    groupStart.AccessibleName = groupStart.Text;
                }
                if (warn && !canApprove && !String.Equals(reportedStartupPolicyError, policyError,
                    StringComparison.Ordinal))
                {
                    reportedStartupPolicyError = policyError;
                    ShowRuntimeWarning("Start with Windows is unavailable for this " +
                        "VSCTabs executable. " + policyError);
                }
            }
            else
            {
                reportedStartupPolicyError = null;
            }
        }

        private void MarkStartupStateUnavailable()
        {
            trayStart.Enabled = false;
            trayRemoveStartup.Enabled = false;
            trayRemoveStartup.Available = false;
            trayStart.ToolTipText =
                "The startup setting could not be read. Reopen this menu to retry.";
            groupStart.Enabled = false;
            groupStart.ToolTipText = trayStart.ToolTipText;
            groupRemoveStartup.Enabled = false;
            groupRemoveStartup.Available = false;
        }

        private void OpenHelp()
        {
            if (showHelp == null) ShowHelpDialog();
            else showHelp(this);
        }

        private void WindowLocationChanged(IntPtr window)
        {
            if (closing || !IsHandleCreated || group.Active == null ||
                IsGroupDragInProgress() ||
                window != group.Active.Window && window != Native.GetForegroundWindow()) return;
            int dragGeneration = groupDragGeneration;
            locationUpdateVersion++;
            if (locationUpdatePending) return;
            locationUpdatePending = true;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    int version;
                    do
                    {
                        version = locationUpdateVersion;
                        if (!closing && dragGeneration == groupDragGeneration)
                            UpdateGroup(false);
                    } while (!closing && dragGeneration == groupDragGeneration &&
                        version != locationUpdateVersion);
                    locationUpdatePending = false;
                }));
            }
            catch (InvalidOperationException)
            {
                locationUpdatePending = false;
            }
        }

        private void ShowHelpDialog()
        {
            if (helpDialog != null && !helpDialog.IsDisposed)
            {
                helpDialog.Activate();
                return;
            }

            HelpDialog opened = new HelpDialog();
            helpDialog = opened;
            opened.FormClosed += delegate
            {
                if (helpDialog == opened) helpDialog = null;
                RestoreProjectFocusIfOwned();
            };
            opened.Show(this);
        }

        private void BeginGroupDrag(Control source, MouseEventArgs e, bool eligibleSurface)
        {
            Point point = Cursor.Position;
            if (!BeginGroupDragAt(source, e.Button == MouseButtons.Left, eligibleSurface, point))
                return;
            source.Capture = true;
        }

        private bool BeginGroupDragAt(Control source, bool primaryButton, bool eligibleSurface,
            Point point)
        {
            if (!groupDrag.Begin(primaryButton, eligibleSurface, point,
                new Point(point.X - Left, point.Y - Top))) return false;
            groupDragPoint = point;
            groupDragState = group.Active == null ? (ProjectGroup.DragState?)null : group.CaptureDragState();
            groupDragGeneration++;
            dragCapture = source;
            return true;
        }

        private void MoveGroupDrag()
        {
            if (dragCapture == null || !dragCapture.Capture) return;
            MoveGroupDragAt(Cursor.Position);
        }

        private void MoveGroupDragAt(Point point)
        {
            if (!groupDrag.PointerPending) return;
            groupDragPoint = point;
            if (!groupDrag.Move(point)) return;
            uint dpi = Native.GetDpiForPoint(point);
            if (group.Active != null)
            {
                int height = ProjectGroup.StripHeightForDpi(dpi);
                group.PreviewDragTo(point, groupDrag.Offset, height);
                Location = new Point(group.Body.X, group.Body.Y - height);
            }
            else
                Location = new Point(point.X - groupDrag.Offset.X, point.Y - groupDrag.Offset.Y);
            if (dpi != appliedDpi) PositionStripAtDpi(dpi);
        }

        private void EndGroupDrag(bool restoreFocus)
        {
            EndGroupDrag(restoreFocus, true);
        }

        private void EndGroupDrag(bool restoreFocus, bool releaseCapture)
        {
            EndGroupDragAt(Cursor.Position, restoreFocus, releaseCapture);
        }

        private void EndGroupDragAt(Point point, bool restoreFocus, bool releaseCapture)
        {
            bool hadPointer = groupDrag.PointerPending;
            bool moved = groupDrag.Dragging;
            Point offset = groupDrag.Offset;
            if (hadPointer) groupDragPoint = point;
            groupDragFinalizing = moved;
            groupDragGeneration++;
            groupDrag.End();
            groupDragState = null;
            Control source = dragCapture;
            dragCapture = null;
            try
            {
                if (releaseCapture && source != null && source.Capture) source.Capture = false;
                if (moved)
                {
                    if (group.Active == null)
                        Location = new Point(point.X - offset.X, point.Y - offset.Y);
                    else
                        group.DragTo(point, offset, Height);
                }
            }
            finally
            {
                groupDragFinalizing = false;
                groupDragGeneration++;
            }
            if (moved && group.Active != null) PositionStrip();
            else if (moved)
                PositionStripAtDpiAndWork(Native.GetDpiForPoint(point), Screen.FromPoint(point).WorkingArea);
            if (restoreFocus && hadPointer) RestoreProjectFocusIfOwned();
        }

        private void CancelLostCapture(Control source)
        {
            if (source.Capture || dragCapture != source) return;
            CancelGroupDrag();
        }

        private void CancelGroupDrag()
        {
            bool hadPointer = groupDrag.PointerPending;
            Control source = dragCapture;
            dragCapture = null;
            groupDrag.Cancel();
            groupDragGeneration++;
            if (source != null && source.Capture) source.Capture = false;
            if (groupDragState.HasValue)
                group.CancelDrag(groupDragState.Value);
            groupDragState = null;
            if (hadPointer) PositionStrip();
        }

        private bool IsGroupDragInProgress()
        {
            return groupDrag.PointerPending || dragCapture != null || groupDragFinalizing;
        }

        private bool IsBlankStrip(Point location)
        {
            if (tabs.GetItemAt(location) != null) return false;
            return !tabs.OverflowButton.Visible || !tabs.OverflowButton.Bounds.Contains(location);
        }

        private void RouteStripMouseMove(Point location)
        {
            if (tabDrag.PointerPending) MoveTabDrag(location);
            else MoveGroupDrag();
        }

        private void RouteStripLeftButtonUp(Point location)
        {
            if (tabDrag.PointerPending) EndTabDrag();
            EndGroupDrag(true, false);
        }

        private void CompleteStripLeftButtonUp()
        {
            if (tabs.Capture) tabs.Capture = false;
        }

        private void BeginTabDrag(ToolStripButton tab, Project project, MouseEventArgs e)
        {
            ResetTabDrag();
            if (tab.Placement != ToolStripItemPlacement.Main ||
                !tabDrag.Begin(e.Button == MouseButtons.Left, project != null &&
                    group.Projects.Contains(project), Cursor.Position, Point.Empty)) return;
            tabDragProject = project;
        }

        private void MoveTabDrag(Point location)
        {
            bool wasDragging = tabDrag.Dragging;
            if (!tabDrag.Move(tabs.PointToScreen(location))) return;
            if (!wasDragging)
            {
                suppressNextTabClick = true;
                tabs.Capture = true;
            }
            int finalIndex;
            int marker;
            if (!TryTabDrop(location, out finalIndex, out marker))
            {
                tabDragFinalIndex = -1;
                SetTabDropMarker(-1);
                return;
            }
            tabDragFinalIndex = finalIndex;
            SetTabDropMarker(marker);
        }

        private void EndTabDrag()
        {
            bool moved = tabDrag.Dragging;
            Project project = tabDragProject;
            int finalIndex = tabDragFinalIndex;
            tabDrag.End();
            SetTabDropMarker(-1);
            tabDragProject = null;
            tabDragFinalIndex = -1;
            if (!moved) return;
            suppressNextTabClick = true;
            if (project != null && finalIndex >= 0) group.Reorder(project, finalIndex);
            BeginInvoke(new Action(delegate
            {
                suppressNextTabClick = false;
                UpdateGroup(false);
                RestoreProjectFocusIfOwned();
            }));
        }

        private void CancelTabDrag()
        {
            if (!tabDrag.PointerPending) return;
            bool moved = tabDrag.Dragging;
            tabDrag.Cancel();
            tabDragProject = null;
            tabDragFinalIndex = -1;
            SetTabDropMarker(-1);
            if (tabs.Capture) tabs.Capture = false;
            if (moved)
            {
                suppressNextTabClick = true;
                BeginInvoke(new Action(delegate { suppressNextTabClick = false; }));
            }
        }

        private void ResetTabDrag()
        {
            tabDrag.Cancel();
            tabDragProject = null;
            tabDragFinalIndex = -1;
            SetTabDropMarker(-1);
        }

        private bool TryTabDrop(Point location, out int finalIndex, out int marker)
        {
            finalIndex = -1;
            marker = -1;
            if (!tabs.ClientRectangle.Contains(location) || tabs.OverflowButton.Visible &&
                tabs.OverflowButton.Bounds.Contains(location) || tabDragProject == null)
                return false;
            int sourceIndex = group.Projects.IndexOf(tabDragProject);
            if (sourceIndex < 0) return false;

            int insertionIndex = group.Projects.Count;
            marker = tabs.ClientSize.Width - 2;
            foreach (ToolStripButton button in tabs.Items.OfType<ToolStripButton>()
                .Where(item => item.Placement == ToolStripItemPlacement.Main))
            {
                var project = button.Tag as Project;
                int projectIndex = project == null ? -1 : group.Projects.IndexOf(project);
                if (projectIndex < 0) continue;
                if (location.X < button.Bounds.Left + button.Bounds.Width / 2)
                {
                    insertionIndex = projectIndex;
                    marker = button.Bounds.Left;
                    break;
                }
                insertionIndex = projectIndex + 1;
                marker = button.Bounds.Right;
            }
            marker = Math.Max(1, Math.Min(tabs.ClientSize.Width - 2, marker));
            return TabReorder.TryFinalIndex(group.Projects.Count, sourceIndex, insertionIndex,
                out finalIndex);
        }

        private void SetTabDropMarker(int x)
        {
            if (tabDropMarkerX == x) return;
            tabDropMarkerX = x;
            tabs.Invalidate();
        }

        private void ShowLaunchMenu(Control owner, Point location)
        {
            launchMenuActionInProgress = false;
            launchMenuClosePending = false;
            launchHandoffStarted = false;
            ClearMenuItems(launchMenu);
            List<VsCodeEdition> editions = launcher.Discover();
            if (editions.Count == 0)
                launchMenu.Items.Add(new ToolStripMenuItem("No VS Code installation detected")
                {
                    Enabled = false
                });
            foreach (VsCodeEdition edition in editions)
            {
                VsCodeEdition selected = edition;
                var item = new ToolStripMenuItem(selected.DisplayName)
                {
                    ToolTipText = selected.ExecutablePath
                };
                item.DropDownItems.Add("New Window", null,
                    delegate { LaunchNewWindow(selected); });
                item.DropDownItems.Add("Open Folder...", null,
                    delegate { OpenFolder(selected); });
                launchMenu.Items.Add(item);
            }
            launchMenu.Items.Add(new ToolStripSeparator());
            launchMenu.Items.Add("Choose custom VS Code executable...", null,
                delegate { ChooseCustomExecutable(); });
            launchMenu.Show(owner, location);
        }

        private void LaunchNewWindow(VsCodeEdition edition)
        {
            DispatchLaunchMenuAction(delegate
            {
                string error;
                if (launcher.TryLaunchNewWindow(edition, out error))
                    launchHandoffStarted = true;
                else
                    ShowRuntimeWarning(error);
            });
        }

        private void OpenFolder(VsCodeEdition edition)
        {
            DispatchLaunchMenuAction(delegate
            {
                using (var dialog = new FolderBrowserDialog())
                {
                    dialog.Description = "Choose a folder to open in " + edition.DisplayName;
                    dialog.ShowNewFolderButton = true;
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        string error;
                        if (launcher.TryLaunchFolder(edition, dialog.SelectedPath, out error))
                            launchHandoffStarted = true;
                        else
                            ShowRuntimeWarning(error);
                    }
                }
            });
        }

        private void ChooseCustomExecutable()
        {
            DispatchLaunchMenuAction(delegate
            {
                using (var dialog = new OpenFileDialog())
                {
                    dialog.Title = "Choose a custom or portable VS Code executable";
                    dialog.Filter = "Windows executables (*.exe)|*.exe";
                    dialog.CheckFileExists = true;
                    dialog.Multiselect = false;
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        VsCodeEdition edition;
                        string error;
                        if (!launcher.TryAddCustom(dialog.FileName, out edition, out error))
                            ShowRuntimeWarning(error);
                    }
                }
            });
        }

        private void DispatchLaunchMenuAction(Action action)
        {
            launchMenuActionInProgress = true;
            try
            {
                action();
            }
            finally
            {
                launchMenuActionInProgress = false;
                DeferLaunchMenuCompletion();
            }
        }

        private void DeferLaunchMenuCompletion()
        {
            if (closing || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(CompleteLaunchMenuInteraction));
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void CompleteLaunchMenuInteraction()
        {
            if (!launchMenuClosePending || launchMenuActionInProgress) return;
            bool restoreFocus = !launchHandoffStarted;
            launchMenuClosePending = false;
            launchHandoffStarted = false;
            if (restoreFocus) RestoreProjectFocusIfOwned();
        }

        private void RestoreProjectFocusIfOwned()
        {
            if (closing || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (!closing && IsHandleCreated && StripOwnsForeground()) FocusProject();
                }));
            }
            catch (InvalidOperationException)
            {
            }
        }

        private bool StripOwnsForeground()
        {
            IntPtr foreground = Native.GetForegroundWindow();
            return foreground == Handle ||
                IsForegroundMenu(menu, foreground) ||
                IsForegroundMenu(trayMenu, foreground) ||
                IsForegroundMenu(tabMenu, foreground) ||
                IsForegroundMenu(launchMenu, foreground) ||
                IsForegroundMenu(tabs.OverflowButton.DropDown, foreground);
        }

        private static bool IsForegroundMenu(ToolStripDropDown menu, IntPtr foreground)
        {
            if (menu == null) return false;
            if (menu.IsHandleCreated && menu.Handle == foreground) return true;
            foreach (ToolStripItem item in menu.Items)
            {
                var menuItem = item as ToolStripMenuItem;
                if (menuItem != null && IsForegroundMenu(menuItem.DropDown, foreground))
                    return true;
            }
            return false;
        }

        private static void ClearMenuItems(ContextMenuStrip strip)
        {
            while (strip.Items.Count > 0)
            {
                ToolStripItem item = strip.Items[0];
                strip.Items.RemoveAt(0);
                item.Dispose();
            }
        }

        private void UpdateGroup(bool scan)
        {
            if (closing || menu.Visible || trayMenu.Visible || tabMenu.Visible || launchMenu.Visible ||
                tabs.OverflowButton.DropDown.Visible || IsGroupDragInProgress() ||
                tabDrag.PointerPending) return;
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
            if (closing) return;
            if (warningObserver != null)
            {
                warningObserver(message);
                return;
            }
            if (tray.Visible)
            {
                tray.ShowBalloonTip(6000, "VSCTabs needs attention", message, ToolTipIcon.Warning);
                return;
            }
            if (IsHandleCreated && Visible)
            {
                MessageBox.Show(this, message, "VSCTabs needs attention",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (String.IsNullOrEmpty(pendingWarning)) pendingWarning = message;
            else if (pendingWarning.IndexOf(message, StringComparison.Ordinal) < 0)
                pendingWarning += Environment.NewLine + Environment.NewLine + message;
        }

        private void ShowPendingWarning()
        {
            if (String.IsNullOrEmpty(pendingWarning)) return;
            string message = pendingWarning;
            pendingWarning = null;
            ShowRuntimeWarning(message);
        }

        private void RebuildTabs()
        {
            tabs.SuspendLayout();
            try
            {
                ResetTabDrag();
                var desired = new List<ToolStripItem>();
                if (group.Projects.Count == 0)
                {
                    ToolStripLabel empty = tabs.Items.OfType<ToolStripLabel>().FirstOrDefault();
                    if (empty == null)
                        empty = new ToolStripLabel("Open a VS Code window to start");
                    empty.Text = "Open a VS Code window to start";
                    empty.ForeColor = ForeColor;
                    empty.Font = tabFont;
                    desired.Add(empty);
                }
                foreach (var entry in group.Projects)
                {
                    var project = entry;
                    ToolStripButton tab = tabs.Items.OfType<ToolStripButton>()
                        .FirstOrDefault(item => Object.ReferenceEquals(item.Tag, project));
                    if (tab == null) tab = CreateProjectTab(project);
                    string label = Project.Label(project.Title);
                    tab.Text = label.Length > 40 ? label.Substring(0, 37) + "..." : label;
                    tab.AccessibleName = label;
                    tab.ToolTipText = project.Title;
                    tab.Checked = project == group.Active;
                    ApplyTabLayout(tab, TabStripLayout.ForDpi(appliedDpi));
                    desired.Add(tab);
                }

                ToolStripButton newWindow = tabs.Items.OfType<ToolStripButton>()
                    .FirstOrDefault(item => item.Name == "newWindowTab");
                if (newWindow == null)
                {
                    var created = new ToolStripButton("+");
                    created.Name = "newWindowTab";
                    created.AccessibleName = "New VS Code window";
                    created.AutoToolTip = false;
                    created.ToolTipText = "Open a new VS Code window";
                    created.DisplayStyle = ToolStripItemDisplayStyle.Text;
                    created.ForeColor = Color.WhiteSmoke;
                    created.Overflow = ToolStripItemOverflow.Never;
                    created.Click += delegate
                    {
                        ShowLaunchMenu(tabs, new Point(created.Bounds.Left,
                            created.Bounds.Bottom));
                    };
                    newWindow = created;
                }
                ApplyTabLayout(newWindow, TabStripLayout.ForDpi(appliedDpi));
                desired.Add(newWindow);

                foreach (ToolStripItem existing in tabs.Items.Cast<ToolStripItem>().ToArray())
                    if (!desired.Any(item => Object.ReferenceEquals(item, existing)))
                    {
                        tabs.Items.Remove(existing);
                        existing.Dispose();
                    }
                for (int index = 0; index < desired.Count; index++)
                {
                    ToolStripItem item = desired[index];
                    int existingIndex = tabs.Items.IndexOf(item);
                    if (existingIndex == index) continue;
                    if (existingIndex >= 0) tabs.Items.RemoveAt(existingIndex);
                    if (index < tabs.Items.Count) tabs.Items.Insert(index, item);
                    else tabs.Items.Add(item);
                }
                group.Changed = false;
            }
            finally { tabs.ResumeLayout(); }
        }

        private ToolStripButton CreateProjectTab(Project project)
        {
            var tab = new ToolStripButton();
            tab.AutoToolTip = false;
            tab.DisplayStyle = ToolStripItemDisplayStyle.Text;
            tab.ForeColor = Color.WhiteSmoke;
            tab.Tag = project;
            tab.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                BeginTabDrag(tab, project, e);
            };
            tab.Click += delegate
            {
                if (suppressNextTabClick)
                {
                    suppressNextTabClick = false;
                    return;
                }
                group.Select(project, false, true);
                BeginInvoke(new Action(delegate
                {
                    UpdateGroup(false);
                    if (group.Active == project) RestoreProjectFocusIfOwned();
                }));
            };
            tab.MouseUp += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Right) return;
                releaseTab.Tag = project;
                releaseTab.Enabled = project.Alive && group.Projects.Contains(project);
                tabMenu.Show(Cursor.Position);
            };
            return tab;
        }

        private uint GetLayoutDpi()
        {
            uint dpi = 0;
            if (groupDrag.Dragging || groupDragFinalizing) dpi = Native.GetDpiForPoint(groupDragPoint);
            else if (group.Active != null) dpi = Native.GetDpiForWindow(group.Active.Window);
            else if (IsHandleCreated) dpi = Native.GetDpiForWindow(Handle);
            return Math.Max(96u, dpi);
        }

        private TabStripLayout ApplyStripLayout(uint dpi, bool forceFontRefresh)
        {
            TabStripLayout layout = TabStripLayout.ForDpi(dpi);
            bool changed = appliedDpi != layout.Dpi;
            if ((changed || forceFontRefresh) && appliedDpi != 0)
            {
                if (tabDrag.PointerPending) CancelTabDrag();
            }
            if (!groupDrag.PointerPending) groupDrag.SetThreshold(layout.DragThreshold);
            tabDrag.SetThreshold(layout.DragThreshold);
            if (forceFontRefresh || changed)
            {
                Font previous = tabFont;
                var replacement = new Font(previous.FontFamily, previous.SizeInPoints,
                    previous.Style);
                tabFont = replacement;
                Font = replacement;
                tabs.Font = replacement;
                grip.Font = replacement;
                menuButton.Font = replacement;
                menu.Font = replacement;
                trayMenu.Font = replacement;
                tabMenu.Font = replacement;
                launchMenu.Font = replacement;
                tabs.OverflowButton.DropDown.Font = replacement;
                previous.Dispose();
            }
            appliedDpi = layout.Dpi;
            foreach (ToolStripButton button in tabs.Items.OfType<ToolStripButton>())
                ApplyTabLayout(button, layout);
            foreach (ToolStripLabel label in tabs.Items.OfType<ToolStripLabel>())
                label.Font = tabFont;
            tabs.PerformLayout();
            return layout;
        }

        private static void ApplyTabLayout(ToolStripButton button, TabStripLayout layout)
        {
            bool newWindow = button.Name == "newWindowTab";
            button.Margin = newWindow ? layout.NewWindowMargin : layout.ProjectMargin;
            int horizontal = newWindow ? layout.NewWindowHorizontalPadding :
                layout.ProjectHorizontalPadding;
            button.Padding = new Padding(horizontal, 0, horizontal, 0);
        }

        private void PositionStrip()
        {
            PositionStripAtDpi(GetLayoutDpi());
        }

        private void PositionStripAtDpi(uint dpi)
        {
            PositionStripAtDpiAndWork(dpi, null);
        }

        private void PositionStripAtDpiAndWork(uint dpi, Rectangle? idleWorkingArea)
        {
            TabStripLayout layout = ApplyStripLayout(dpi, false);
            if (stripHiddenByUser)
            {
                if (Visible) Hide();
                return;
            }
            var active = group.Active;
            int h = layout.StripHeight;
            grip.Width = h;
            menuButton.Width = h + layout.MenuButtonExtraWidth;
            menuButton.Height = h;
            if (IsGroupDragInProgress())
            {
                Point location = Location;
                if (groupDrag.Dragging)
                    location = active == null || group.Body.Width < 1
                        ? new Point(groupDragPoint.X - groupDrag.Offset.X,
                            groupDragPoint.Y - groupDrag.Offset.Y)
                        : new Point(group.Body.X, group.Body.Y - h);
                int width = active == null || group.Body.Width < 1 ? Width : group.Body.Width;
                var draggedDesired = new Rectangle(location.X, location.Y, width, h);
                if (Bounds != draggedDesired) Bounds = draggedDesired;
                if (grip.Height != h) grip.Height = h;
                if (tabs.Height != h) tabs.Height = h;
                if (!Visible) Show();
                return;
            }
            if (active == null)
            {
                Rectangle work = idleWorkingArea ?? Screen.FromControl(this).WorkingArea;
                int width = Math.Min(layout.StripWidth, work.Width);
                var idleDesired = new Rectangle(
                    Math.Max(work.Left, Math.Min(Left, work.Right - width)),
                    Math.Max(work.Top, Math.Min(Top, work.Bottom - h)), width, h);
                if (Bounds != idleDesired) Bounds = idleDesired;
                if (grip.Height != h) grip.Height = h;
                if (tabs.Height != h) tabs.Height = h;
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
            if (dragCapture == null && Native.GetForegroundWindow() != Handle)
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
                    "VSCTabs could not confirm restoration of " + failures.Count +
                    (failures.Count == 1 ? " surviving window" : " surviving windows") +
                    " (" + names + "). The utility is exiting. Restore each window from the taskbar; " +
                    "use Alt+Space, Move or Restore if its geometry is wrong.",
                    "Some VS Code windows need attention", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void Dispose(bool disposing)
        {
            bool disposeOwned = disposing && !resourcesDisposed;
            if (disposeOwned)
            {
                resourcesDisposed = true;
                closing = true;
                timer.Stop();
                tray.Visible = false;
                if (helpDialog != null && !helpDialog.IsDisposed) helpDialog.Close();
                if (locationMonitor != null)
                {
                    locationMonitor.Dispose();
                    locationMonitor = null;
                }
                timer.Dispose();
                tray.ContextMenuStrip = null;
                tray.Dispose();
                trayMenu.Dispose();
                menu.Dispose();
                tabMenu.Dispose();
                ClearMenuItems(launchMenu);
                launchMenu.Dispose();
                tips.Dispose();
            }
            base.Dispose(disposing);
            if (disposeOwned)
            {
                tabFont.Dispose();
                if (trayIcon != null)
                {
                    trayIcon.Dispose();
                    trayIcon = null;
                }
            }
        }

        private sealed class ProjectTabs : ToolStrip
        {
            internal Action<Point> RawMouseMove;
            internal Action<Point> RawLeftButtonUp;
            internal Action RawLeftButtonUpCompleted;

            protected override void WndProc(ref Message message)
            {
                bool completingLeftButtonUp = false;
                if (message.Msg == 0x200) // WM_MOUSEMOVE
                {
                    if (RawMouseMove != null)
                        RawMouseMove(MessageLocation(message));
                }
                else if (message.Msg == 0x202) // WM_LBUTTONUP
                {
                    if (RawLeftButtonUp != null)
                        RawLeftButtonUp(MessageLocation(message));
                    completingLeftButtonUp = true;
                }
                // Activate the strip and deliver the first click even while the editor has focus.
                if (message.Msg == 0x21) // WM_MOUSEACTIVATE
                {
                    int mouseMessage = (int)((message.LParam.ToInt64() >> 16) & 0xffff);
                    // A tab context menu must not foreground the strip and obscure editor focus.
                    message.Result = (IntPtr)(mouseMessage == 0x204 || mouseMessage == 0x206 ? 3 : 1);
                    return;
                }
                base.WndProc(ref message);
                if (completingLeftButtonUp && RawLeftButtonUpCompleted != null)
                    RawLeftButtonUpCompleted();
            }

            private static Point MessageLocation(Message message)
            {
                long value = message.LParam.ToInt64();
                return new Point((short)(value & 0xffff), (short)((value >> 16) & 0xffff));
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

