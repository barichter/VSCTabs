using System;
using System.Drawing;
using System.Windows.Forms;

namespace VSCTabs
{
    internal sealed class HelpDialog : Form
    {
        internal const string UserGuideText =
@"VSCTabs gives your open Visual Studio Code project windows one shared tab strip.

COMMON CONTROLS

Select a project
  Click its tab.

Reorder projects
  Drag a visible tab until the blue insertion line appears. A short click still
  selects the tab.

Move and resize
  Drag the dotted grip or blank strip space to move the group. Resize the visible
  VS Code window to change the shared size.
  The strip stays attached to the active window throughout the drag. The window
  can overlap adjacent monitors and is not snapped to either one. Crossing
  remeasures the strip for the target DPI.
  A tab reorder in progress is canceled on DPI changes; dragging the group itself
  is not canceled.

Maximize or restore
  Double-click the dotted grip, or use the three-dot group menu.

OPEN ANOTHER PROJECT

Click the + button, choose a Visual Studio Code edition, and select:

  - New Window
  - Open Folder...

Use Choose custom VS Code executable... for a portable or nonstandard install.
VSCTabs saves the selected path and a SHA-256 identity. Before each custom
launch, it verifies the file again and asks you to select it again if it changed.
Custom executables on UNC or network paths, reparse-mediated paths, removable
drives, or file and directory locations writable by unprivileged accounts are
blocked. Move a portable build into a protected fixed-local install directory
before selecting it.
Older path-only custom settings are not launched until reselected. Automatically
detected Stable and Insiders installations are not custom identity-checked.

RELEASE A PROJECT

Right-click a project tab and choose Release this window. The window becomes
independent. To bring released projects back, open the three-dot group menu and
choose Include released windows again.

To release every managed project, enable Show tray icon in Settings, then choose
Release all windows from the three-dot menu. The windows become independent and
the strip disappears, but VSCTabs stays in the tray. Released windows remain
excluded until you show the strip and choose Include released windows again.
Release-all is unavailable without tray access so you can always recover the strip.

The three-dot menu contains actions for the whole group. A tab's right-click menu
contains actions for that individual project.

TRAY OPERATION

The notification-area icon is off by default. To opt in, open the three-dot
group menu, choose Settings, and select Show tray icon.

When the icon is enabled, right-click it for Show tab strip, Hide tab strip,
Start with Windows (in tray), Help, and Exit and release all windows.
Show tab strip is on by default for normal launches; the check mark shows the
current visibility choice.
Double-clicking the icon or choosing Show tab strip restores the strip and its
keyboard access.
To quit VSCTabs, right-click the tray icon and choose Exit and release all windows.
The three-dot menu's Release all windows command does not exit the tray app.

Hiding removes the tab strip from the screen when you want an unobstructed view.
It does not exit VSCTabs, release the managed windows, or stop discovery and
group tracking. The tray icon is what lets you bring the strip back, so hiding is
available only while that icon is enabled.
Launching VSCTabs again normally shows the existing strip instead of starting a
second copy. A Windows startup launch with the tray switch leaves an existing
instance unchanged.

Start with Windows (in tray) is off by default. When enabled, VSCTabs
stores one Run command for the current Windows user so Windows starts the quoted
current executable with a tray-start switch. It does not install a service, use
Task Scheduler, request elevation, or change another user's or application's
setting. At that startup, the process runs normally with the strip hidden and the
tray icon visible; this is not concealment from Windows. If the tray preference
is later disabled, Windows startup still honors the executable but opens the
strip normally instead of starting hidden. Tray access and Windows startup are
separate preferences, and the startup check is enabled only for the exact current
executable command with its tray switch.
The three-dot menu also has Start with Windows, available without enabling the
tray icon. It controls the same setting and launches at your next Windows sign-in
after sign-out or reboot. If the executable is unavailable for startup, the menu
explains why; a stale, invalid, or unsafe entry can also be removed there.

Signed copies in protected fixed-local locations can enable startup directly.
For an unsigned or user-writable copy on a fixed local, non-reparse path, choose
Start with Windows and approve that exact copy. VSCTabs verifies its SHA-256 at
sign-in and will not launch it if it changed. Opening VSCTabs normally upgrades
an older approved verifier in place when the executable hash still matches; no
new approval is needed. Reopen VSCTabs to retry if the update is blocked.
An automatic tray launch does not rewrite the entry.
Approve a trusted new copy again after rebuilding or moving it. A matching older
unverified entry is shown as unsafe and can be removed or replaced. The approved
copy uses Windows PowerShell as a local verifier; it does not use the network.

To disable automatic startup, reopen the tray menu and uncheck Start with Windows
(in tray). A moved or edited command is shown as stale, not disabled, and an
unreadable non-text value is shown as invalid. VSCTabs warns in either case and
adds a removal command that deletes the existing entry without replacing it.
Select the main startup setting instead if you want to replace the old command.
Tray errors remain visible, and the check mark is updated only after the startup
setting can be read or changed successfully.

RECOVERY

Close projects with VS Code's normal close button. VS Code continues to handle
its save prompts.

If VSCTabs exits unexpectedly, restore each VS Code window from the
Windows taskbar. The projects and VS Code processes remain independent.

When the utility exits normally, it attempts to restore each managed window to
its original position and state. If Windows cannot confirm restoration, use the
affected window's taskbar menu, or press Alt+Space and choose Move or Restore.

TROUBLESHOOTING

- If no tabs appear, open project folders in separate VS Code windows and wait a
  few seconds. VSCTabs manages windows for the current user and visible
  desktop.
- If a tab behaves independently, use Include released windows again.
- If focus or placement is rejected, activate or move that VS Code window once,
  then retry.
- If a custom launch fails, confirm the executable still exists. If it changed or
  came from an older path-only setting, choose it again to approve its identity.
- If Windows displays an unknown-publisher warning, the executable is currently
  unsigned. Use only a binary whose origin you trust.

VSCTabs does not request administrator access, install hooks, inject
into VS Code, change VS Code settings, collect telemetry, or use the network.";

        internal HelpDialog()
        {
            SuspendLayout();
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Text = "VSCTabs Help";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(620, 520);
            MinimumSize = new Size(380, 320);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(12)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var heading = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 0, 0, 8),
                TabStop = false,
                Text = "Controls, recovery, and troubleshooting"
            };
            var guide = new TextBox
            {
                AccessibleName = "VSCTabs user guide",
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                TabIndex = 0,
                Text = UserGuideText,
                WordWrap = true
            };
            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                Margin = Padding.Empty,
                Padding = new Padding(0, 8, 0, 0),
                TabIndex = 1,
                WrapContents = false
            };
            var close = new Button
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                DialogResult = DialogResult.OK,
                Name = "helpCloseButton",
                Padding = new Padding(12, 4, 12, 4),
                TabIndex = 0,
                Text = "Close"
            };
            close.Click += delegate { Close(); };
            buttons.Controls.Add(close);
            layout.Controls.Add(heading, 0, 0);
            layout.Controls.Add(guide, 0, 1);
            layout.Controls.Add(buttons, 0, 2);
            Controls.Add(layout);
            AcceptButton = close;
            CancelButton = close;
            guide.Select(0, 0);
            ActiveControl = close;
            ResumeLayout(true);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            FitToWorkingArea();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            FitToWorkingArea();
        }

        private void FitToWorkingArea()
        {
            Rectangle available = Screen.FromControl(Owner ?? this).WorkingArea;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, available.Width),
                Math.Min(MinimumSize.Height, available.Height));
            Size = new Size(Math.Min(Width, available.Width),
                Math.Min(Height, available.Height));
            Location = new Point(
                Math.Max(available.Left, Math.Min(Left, available.Right - Width)),
                Math.Max(available.Top, Math.Min(Top, available.Bottom - Height)));
        }
    }
}
